// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using System.Text.Json.Serialization;
using Merlin.Replies;

namespace Merlin.App_Tests;

public partial class Json_Tests
{
	[Fact]
	public void Resolves_Merlin_Types()
	{
		// Arrange
		var app = new App([]);

		// Act
		var result = Record.Exception(app.Json.GetTypeInfo<Problem>);

		// Assert
		Assert.Null(result);
	}

	[Fact]
	public void Writes_Problem_With_RFC_9457_Names()
	{
		// Arrange
		var app = new App([]);
		var info = app.Json.GetTypeInfo<Problem>();

		// Act
		var result = JsonSerializer.Serialize(new Problem { Title = "Not Found", Status = 404 }, info);

		// Assert
		Assert.Equal(/*lang=json,strict*/ """{"title":"Not Found","status":404}""", result);
	}

	// handlers share these options: .NET locks them only when they are first used, so until then one handler could change
	// how every request is read and written (#261)
	[Fact]
	public void Cannot_Be_Changed()
	{
		// Arrange
		var app = new App([]);

		// Act
		var result = Record.Exception(() => app.Json.MaxDepth = 100);

		// Assert
		_ = Assert.IsType<InvalidOperationException>(result);
	}

	// Form<T> adds its converters to a copy
	[Fact]
	public void Copy_Can_Be_Changed()
	{
		// Arrange
		var app = new App([]);

		// Act
		var result = new JsonSerializerOptions(app.Json) { MaxDepth = 100 };

		// Assert
		Assert.Equal(100, result.MaxDepth);
	}

	public sealed record class OptionsDto(string? FirstName, int Count);

	// lists the type only: the options under test are App.Json's
	[JsonSerializable(typeof(OptionsDto))]
	public partial class OptionsJson : JsonSerializerContext;

	public class Options
	{
		private static JsonSerializerOptions Json =>
			new App([], OptionsJson.Default).Json;

		[Fact]
		public void Writes_CamelCase_Names_And_Nulls()
		{
			// Arrange
			var count = Rnd.Int;

			// Act
			var result = JsonSerializer.Serialize(new OptionsDto(null, count), Json.GetTypeInfo<OptionsDto>());

			// Assert
			Assert.Equal($$"""{"firstName":null,"count":{{count}}}""", result);
		}

		[Fact]
		public void Reads_Names_Ignoring_Case()
		{
			// Arrange
			var name = Rnd.Str;

			// Act
			var result = JsonSerializer.Deserialize($$"""{"FIRSTNAME":"{{name}}"}""", Json.GetTypeInfo<OptionsDto>());

			// Assert
			Assert.Equal(name, result?.FirstName);
		}

		[Fact]
		public void Reads_Numbers_From_Strings()
		{
			// Arrange
			var count = Rnd.Int;

			// Act
			var result = JsonSerializer.Deserialize($$"""{"count":"{{count}}"}""", Json.GetTypeInfo<OptionsDto>());

			// Assert
			Assert.Equal(count, result?.Count);
		}
	}
}
