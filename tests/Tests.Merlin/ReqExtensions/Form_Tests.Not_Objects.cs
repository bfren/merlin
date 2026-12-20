// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using System.Text.Json.Nodes;
using Merlin.Domain;
using Wrap.Testing;

namespace Merlin.ReqExtensions_Tests;

public partial class Form_Tests
{
	/// <summary>
	/// Fields are matched to the type's properties, so a type with none can't hold a form. Dictionaries (#184) and JSON
	/// nodes (#188) were empty whatever was sent, and lists and numbers blamed the sender with a 400. They are refused
	/// instead, as a mistake in the app: <c>Form()</c> reads every field.
	/// </summary>
	public class Not_Objects
	{
		[Fact]
		public Task Dictionary_Is_Refused() =>
			AssertRefused<Dictionary<string, string>>();

		[Fact]
		public Task Dictionary_Of_Arrays_Is_Refused() =>
			AssertRefused<Dictionary<string, string[]>>();

		[Fact]
		public Task JsonObject_Is_Refused() =>
			AssertRefused<JsonObject>();

		[Fact]
		public Task JsonElement_Is_Refused() =>
			AssertRefused<JsonElement>();

		[Fact]
		public Task List_Is_Refused() =>
			AssertRefused<List<string>>();

		[Fact]
		public Task Number_Is_Refused() =>
			AssertRefused<int>();

		// its properties are hidden by its converter, which would only ever be given an empty object
		[Fact]
		public Task Type_With_Its_Own_Converter_Is_Refused() =>
			AssertRefused<NullDto>();

		private static async Task AssertRefused<T>()
		{
			// Arrange
			// registered, or this would pass because the type isn't
			Assert.NotNull(Helpers.AppJson.GetTypeInfo<T>());

			// Act
			var result = await Bind<T>("a=1&b=2");

			// Assert
			Assert.Equal(HttpKind.InternalServerError, result.AssertFailure().Kind);
		}
	}
}
