// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Microsoft.AspNetCore.Http;
using Wrap;

namespace Merlin.Domain;

/// <summary>
/// An HTTP request method, e.g. <c>GET</c>.
/// </summary>
/// <remarks>
/// Methods are case-sensitive (RFC 9110), so <c>get</c> is not <see cref="Get"/>.
/// Not called <c>HttpMethod</c>, which would clash with <see cref="System.Net.Http.HttpMethod"/> under implicit usings.
/// </remarks>
public sealed partial record class Method : Monad<Method, string>, IComparable<Method>
{
	/// <summary>
	/// <c>CONNECT</c> method.
	/// </summary>
	public static readonly Method Connect =
		Wrap(HttpMethods.Connect);

	/// <summary>
	/// <c>DELETE</c> method.
	/// </summary>
	public static readonly Method Delete =
		Wrap(HttpMethods.Delete);

	/// <summary>
	/// <c>GET</c> method.
	/// </summary>
	public static readonly Method Get =
		Wrap(HttpMethods.Get);

	/// <summary>
	/// <c>HEAD</c> method.
	/// </summary>
	public static readonly Method Head =
		Wrap(HttpMethods.Head);

	/// <summary>
	/// <c>OPTIONS</c> method.
	/// </summary>
	public static readonly Method Options =
		Wrap(HttpMethods.Options);

	/// <summary>
	/// <c>PATCH</c> method.
	/// </summary>
	public static readonly Method Patch =
		Wrap(HttpMethods.Patch);

	/// <summary>
	/// <c>POST</c> method.
	/// </summary>
	public static readonly Method Post =
		Wrap(HttpMethods.Post);

	/// <summary>
	/// <c>PUT</c> method.
	/// </summary>
	public static readonly Method Put =
		Wrap(HttpMethods.Put);

	/// <summary>
	/// <c>TRACE</c> method.
	/// </summary>
	public static readonly Method Trace =
		Wrap(HttpMethods.Trace);
}
