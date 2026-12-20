// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using Merlin.Domain;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Net.Http.Headers;
using Wrap;

namespace Merlin.Replies;

public abstract partial record class Reply
{
	/// <summary>
	/// Create a reply that sends a file from under <paramref name="root"/>.
	/// </summary>
	/// <remarks>
	/// <paramref name="path"/> is resolved against <paramref name="root"/>, so it can be relative (e.g. a catch-all route value)
	/// or absolute. Symbolic links are not resolved, so a link under the root to a file outside it is sent.
	/// The root is compared case-sensitively, so on a case-insensitive file system a path that leaves the root and comes back
	/// in another case (<c>../Files/a.txt</c> under <c>files</c>) is not found.
	/// The file's length is read now and sent as Content-Length, so the file shouldn't change before the reply is written.
	/// </remarks>
	/// <param name="root">Folder the file must be in.</param>
	/// <param name="path">Path of the file, relative to <paramref name="root"/>.</param>
	/// <param name="contentType">Value of the Content-Type header - leave it out to choose it from the file's
	/// extension (<c>application/octet-stream</c> if the extension is unknown).</param>
	/// <param name="downloadName">File name the browser should save the file as - leave it out to send no
	/// Content-Disposition header.</param>
	/// <returns>A file reply, or a <see cref="HttpKind.NotFound"/> failure if the path is not a file under
	/// <paramref name="root"/>: it is outside the root, a folder, missing or not a valid path.</returns>
	public static Result<Reply> File(
		string root,
		string path,
		Maybe<string> contentType = default,
		Maybe<string> downloadName = default
	)
	{
		string full;
		long length;
		try
		{
			var fullRoot = Path.GetFullPath(root);
			if (!Path.EndsInDirectorySeparator(fullRoot))
			{
				// without a trailing separator, /srv/files would match /srv/files-secret
				fullRoot += Path.DirectorySeparatorChar;
			}

			full = Path.GetFullPath(path, fullRoot);
			var info = new FileInfo(full);
			// the same failure for both, so a client can't find out which files exist outside the root (#40)
			if (!full.StartsWith(fullRoot, StringComparison.Ordinal) || !info.Exists)
			{
				return FileNotFound();
			}

			length = info.Length;
		}
		catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException)
		{
			return FileNotFound();
		}

		var reply = new FileReply(full, contentType.UnwrapOrElse(() => ContentTypeFor(full)));
		var headers = reply.Headers.SetItem("Content-Length", length.ToString(CultureInfo.InvariantCulture));
		return reply with { Headers = WithDownloadName(headers, downloadName) };
	}

	/// <summary>
	/// Create a reply that writes a stream, for content that isn't a file on disk. The reply disposes the stream once it has
	/// been written.
	/// </summary>
	/// <remarks>
	/// A reply that is never written (e.g. the client has gone) leaves the stream open, and a copy made with
	/// <see langword="with"/> shares it, so write only one of them.
	/// </remarks>
	/// <param name="content">Stream to write, from its current position.</param>
	/// <param name="contentType">Value of the Content-Type header.</param>
	/// <param name="downloadName">File name the browser should save the content as - leave it out to send no
	/// Content-Disposition header.</param>
	/// <returns>A stream reply.</returns>
	public static Result<Reply> File(Stream content, string contentType, Maybe<string> downloadName = default)
	{
		var reply = new StreamReply(content, contentType);
		return reply with { Headers = WithDownloadName(reply.Headers, downloadName) };
	}

	[Failure("File not found.", Kind = HttpKind.NotFoundName)]
	private static partial Failure FileNotFound();

	/// <summary>
	/// Content types for file extensions, ignoring case.
	/// </summary>
	private static readonly FileExtensionContentTypeProvider ContentTypes =
		new();

	/// <summary>
	/// Choose a content type from a file's extension.
	/// </summary>
	/// <param name="path">File path.</param>
	/// <returns>The extension's content type, or <c>application/octet-stream</c> if it is unknown.</returns>
	private static string ContentTypeFor(string path) =>
		ContentTypes.TryGetContentType(path, out var contentType) ? contentType : "application/octet-stream";

	/// <summary>
	/// Add an attachment Content-Disposition header with a file name, encoded per RFC 6266.
	/// </summary>
	/// <param name="headers">Reply headers.</param>
	/// <param name="downloadName">File name - nothing is added if it is missing or empty.</param>
	/// <returns>The headers, with Content-Disposition set if there is a name.</returns>
	private static ImmutableDictionary<string, string> WithDownloadName(
		ImmutableDictionary<string, string> headers,
		Maybe<string> downloadName
	)
	{
		if (downloadName is not Some<string>({ Length: > 0 } name))
		{
			return headers;
		}

		var disposition = new ContentDispositionHeaderValue("attachment");
		disposition.SetHttpFileName(name);
		return headers.SetItem("Content-Disposition", disposition.ToString());
	}
}
