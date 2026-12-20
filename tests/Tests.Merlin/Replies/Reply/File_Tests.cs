// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text;
using Merlin.Domain;
using Microsoft.Net.Http.Headers;
using Wrap.Testing;
using static Merlin.Replies.Helpers;

namespace Merlin.Replies.Reply_Tests;

public class File_Tests
{
	/// <summary>
	/// A fresh root folder for each test, deleted afterwards.
	/// </summary>
	public abstract class WithRoot : IDisposable
	{
		protected string Root { get; } =
			Directory.CreateTempSubdirectory("merlin-file-").FullName;

		protected string Write(string path, string content)
		{
			var full = Path.Combine(Root, path);
			Directory.CreateDirectory(Path.GetDirectoryName(full)!);
			File.WriteAllText(full, content); // UTF-8 without a byte-order mark
			return full;
		}

		public void Dispose()
		{
			Directory.Delete(Root, recursive: true);
			GC.SuppressFinalize(this);
		}
	}

	public class From_Path : WithRoot
	{
		[Fact]
		public async Task Writes_File_Content()
		{
			// Arrange
			var content = Rnd.Str;
			_ = Write("a.txt", content);

			// Act
			var (result, _, body) = await WriteAsync(Reply.File(Root, "a.txt").AssertOk());

			// Assert
			result.AssertOk();
			Assert.Equal(content, body);
		}

		[Fact]
		public async Task Writes_File_In_Sub_Folder()
		{
			// Arrange
			var content = Rnd.Str;
			_ = Write("x/y/a.txt", content);

			// Act
			var (result, _, body) = await WriteAsync(Reply.File(Root, "x/y/a.txt").AssertOk());

			// Assert
			result.AssertOk();
			Assert.Equal(content, body);
		}

		[Fact]
		public async Task Sets_Content_Length()
		{
			// Arrange
			var full = Write("a.txt", Rnd.Str);

			// Act
			var (_, response, _) = await WriteAsync(Reply.File(Root, "a.txt").AssertOk());

			// Assert
			Assert.Equal(new FileInfo(full).Length, response.ContentLength);
		}

		[Fact]
		public async Task Keeps_Default_Headers()
		{
			// Arrange
			_ = Write("a.txt", Rnd.Str);

			// Act
			var (_, response, _) = await WriteAsync(Reply.File(Root, "a.txt").AssertOk());

			// Assert
			Assert.Equal("Merlin", response.Headers.Server.ToString());
		}
	}

	public class Content_Type : WithRoot
	{
		[Theory]
		[InlineData("a.pdf", "application/pdf")]
		[InlineData("a.json", "application/json")]
		[InlineData("a.PNG", "image/png")]
		public async Task Comes_From_Extension(string path, string expected)
		{
			// Arrange
			_ = Write(path, Rnd.Str);

			// Act
			var (_, response, _) = await WriteAsync(Reply.File(Root, path).AssertOk());

			// Assert
			Assert.Equal(expected, response.ContentType);
		}

		[Theory]
		[InlineData("a.unknown-extension")]
		[InlineData("no-extension")]
		public async Task Unknown_Extension_Is_Octet_Stream(string path)
		{
			// Arrange
			_ = Write(path, Rnd.Str);

			// Act
			var (_, response, _) = await WriteAsync(Reply.File(Root, path).AssertOk());

			// Assert
			Assert.Equal("application/octet-stream", response.ContentType);
		}

		[Fact]
		public async Task Given_Content_Type_Wins()
		{
			// Arrange
			_ = Write("a.pdf", Rnd.Str);
			var contentType = $"application/x-{Rnd.Str}";

			// Act
			var (_, response, _) = await WriteAsync(Reply.File(Root, "a.pdf", contentType: contentType).AssertOk());

			// Assert
			Assert.Equal(contentType, response.ContentType);
		}
	}

	public class Not_Found : WithRoot
	{
		[Fact]
		public void Missing_File_Returns_NotFound_Failure()
		{
			// Arrange

			// Act
			var result = Reply.File(Root, $"{Rnd.Str}.txt");

			// Assert
			var failure = result.AssertFailure();
			Assert.Equal(HttpKind.NotFound, failure.Kind);
		}

		[Theory]
		[InlineData("")]
		[InlineData(".")]
		[InlineData("sub")]
		public void Folder_Returns_NotFound_Failure(string path)
		{
			// Arrange
			_ = Write("sub/a.txt", Rnd.Str);

			// Act
			var result = Reply.File(Root, path);

			// Assert
			var failure = result.AssertFailure();
			Assert.Equal(HttpKind.NotFound, failure.Kind);
		}

		[Theory]
		[InlineData("../outside.txt")]
		[InlineData("sub/../../outside.txt")]
		public void Path_Outside_Root_Returns_NotFound_Failure(string path)
		{
			// Arrange
			var root = Path.Combine(Root, "root");
			_ = Write("root/sub/a.txt", Rnd.Str);
			_ = Write("outside.txt", Rnd.Str);

			// Act
			var result = Reply.File(root, path);

			// Assert
			var failure = result.AssertFailure();
			Assert.Equal(HttpKind.NotFound, failure.Kind);
		}

		[Fact]
		public void Absolute_Path_Outside_Root_Returns_NotFound_Failure()
		{
			// Arrange
			var root = Path.Combine(Root, "root");
			_ = Write("root/a.txt", Rnd.Str);
			var outside = Write("outside.txt", Rnd.Str);

			// Act
			var result = Reply.File(root, outside);

			// Assert
			var failure = result.AssertFailure();
			Assert.Equal(HttpKind.NotFound, failure.Kind);
		}

		[Fact]
		public void Sibling_Folder_Starting_With_Root_Name_Returns_NotFound_Failure()
		{
			// Arrange
			var root = Path.Combine(Root, "files");
			_ = Write("files/a.txt", Rnd.Str);
			_ = Write("files-secret/a.txt", Rnd.Str);

			// Act
			var result = Reply.File(root, "../files-secret/a.txt");

			// Assert
			var failure = result.AssertFailure();
			Assert.Equal(HttpKind.NotFound, failure.Kind);
		}

		[Fact]
		public async Task Path_That_Leaves_And_Returns_To_Root_Is_Allowed()
		{
			// Arrange
			var root = Path.Combine(Root, "root");
			var content = Rnd.Str;
			_ = Write("root/a.txt", content);

			// Act
			var (result, _, body) = await WriteAsync(Reply.File(root, "../root/a.txt").AssertOk());

			// Assert
			result.AssertOk();
			Assert.Equal(content, body);
		}
	}

	public class From_Stream
	{
		[Fact]
		public async Task Writes_Stream_Content_With_Content_Type_Given()
		{
			// Arrange
			var content = Rnd.Str;
			var contentType = $"application/x-{Rnd.Str}";
			var stream = new MemoryStream(Encoding.UTF8.GetBytes(content));

			// Act
			var (result, response, body) = await WriteAsync(Reply.File(stream, contentType).AssertOk());

			// Assert
			result.AssertOk();
			Assert.Equal(content, body);
			Assert.Equal(contentType, response.ContentType);
		}

		[Fact]
		public async Task Disposes_Stream_After_Writing()
		{
			// Arrange
			var stream = new MemoryStream(Encoding.UTF8.GetBytes(Rnd.Str));

			// Act
			_ = await WriteAsync(Reply.File(stream, "application/octet-stream").AssertOk());

			// Assert
			Assert.False(stream.CanRead);
		}

		[Fact]
		public async Task Keeps_Default_Headers()
		{
			// Arrange
			var stream = new MemoryStream(Encoding.UTF8.GetBytes(Rnd.Str));

			// Act
			var (_, response, _) = await WriteAsync(Reply.File(stream, "application/octet-stream").AssertOk());

			// Assert
			Assert.Equal("Merlin", response.Headers.Server.ToString());
		}
	}

	public class Download_Name : WithRoot
	{
		[Theory]
		[InlineData("report.pdf")]
		[InlineData("résumé ✓.pdf")]
		[InlineData("with \"quotes\"; and semicolon.txt")]
		public async Task From_Path_Sets_Attachment_With_File_Name(string name)
		{
			// Arrange
			_ = Write("a.pdf", Rnd.Str);

			// Act
			var (_, response, _) = await WriteAsync(Reply.File(Root, "a.pdf", downloadName: name).AssertOk());

			// Assert
			AssertAttachment(name, response.Headers.ContentDisposition.ToString());
		}

		[Theory]
		[InlineData("report.pdf")]
		[InlineData("résumé ✓.pdf")]
		public async Task From_Stream_Sets_Attachment_With_File_Name(string name)
		{
			// Arrange
			var stream = new MemoryStream(Encoding.UTF8.GetBytes(Rnd.Str));

			// Act
			var (_, response, _) = await WriteAsync(Reply.File(stream, "application/pdf", downloadName: name).AssertOk());

			// Assert
			AssertAttachment(name, response.Headers.ContentDisposition.ToString());
		}

		[Fact]
		public async Task No_Download_Name_Sets_No_Content_Disposition()
		{
			// Arrange
			_ = Write("a.pdf", Rnd.Str);
			var stream = new MemoryStream(Encoding.UTF8.GetBytes(Rnd.Str));

			// Act
			var (_, fromPath, _) = await WriteAsync(Reply.File(Root, "a.pdf").AssertOk());
			var (_, fromStream, _) = await WriteAsync(Reply.File(stream, "application/pdf").AssertOk());

			// Assert
			Assert.Equal(0, fromPath.Headers.ContentDisposition.Count);
			Assert.Equal(0, fromStream.Headers.ContentDisposition.Count);
		}

		[Fact]
		public async Task Empty_Download_Name_Sets_No_Content_Disposition()
		{
			// Arrange
			var stream = new MemoryStream(Encoding.UTF8.GetBytes(Rnd.Str));

			// Act
			var (_, response, _) = await WriteAsync(Reply.File(stream, "application/pdf", downloadName: "").AssertOk());

			// Assert
			Assert.Equal(0, response.Headers.ContentDisposition.Count);
		}

		/// <summary>
		/// Parsed rather than compared as text, so any RFC 6266 form that gives the same name passes.
		/// </summary>
		private static void AssertAttachment(string name, string header)
		{
			var value = ContentDispositionHeaderValue.Parse(header);
			Assert.Equal("attachment", value.DispositionType.Value);

			var parsed = value.FileNameStar.HasValue
				? value.FileNameStar.Value
				: HeaderUtilities.RemoveQuotes(value.FileName).Value;
			Assert.Equal(name, parsed);
		}
	}
}
