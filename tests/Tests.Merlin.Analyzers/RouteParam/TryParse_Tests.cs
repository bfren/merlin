// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Routes.Templates;

namespace Merlin.Analyzers.RouteParam_Tests;

// the analyzer can't load Merlin, so it has a copy of the template rules: these run the same templates through both
public class TryParse_Tests
{
	[Theory]
	[InlineData("/")]
	[InlineData("/about")]
	[InlineData("posts//{id:int}/")]
	[InlineData("/ posts / {id:int} ")]
	[InlineData("/{name}")]
	[InlineData("/{id:int}/{slug}/{when:dateonly}")]
	[InlineData("/{id:INT}")]
	[InlineData("/{ id }")]
	[InlineData("/{id:int?}")]
	[InlineData("/{slug:string?}")]
	[InlineData("/{a?:int}")]
	[InlineData("/files/{path:*}")]
	public void Valid_Template_Has_The_Same_Parameters_As_Merlin(string template)
	{
		// Arrange
		var expected = Template.Parse(template, new()).Segments
			.SelectMany<Segment, RouteParam>(x => x switch
			{
				Param p => [new(p.Name, p.Type.Name, false)],
				OptionalParam p => [new(p.Name, p.Type.Name, true)],
				CatchAll p => [new(p.Name, "*", false)],
				_ => []
			});

		// Act
		var result = RouteParam.TryParse(template, out var parameters);

		// Assert
		Assert.True(result);
		Assert.Equal(expected, parameters.Select(x => x with { Type = x.Type.ToLowerInvariant() }));
	}

	[Theory]
	[InlineData("/{id")]
	[InlineData("/id}")]
	[InlineData("/{")]
	[InlineData("/a{id}")]
	[InlineData("/{}")]
	[InlineData("/{:int}")]
	[InlineData("/{:*}")]
	[InlineData("/{id?}")]
	[InlineData("/{id:int:long}")]
	[InlineData("/{id:int?}/edit")]
	[InlineData("/{path:*}/edit")]
	[InlineData("/{path:*?}")]
	[InlineData("/{id:int}/{ID:int}")]
	public void Invalid_Template_Is_Invalid_In_Merlin_Too(string template)
	{
		// Arrange
		var exception = Record.Exception(() => Template.Parse(template, new()));

		// Act
		var result = RouteParam.TryParse(template, out var parameters);

		// Assert
		Assert.IsType<InvalidOperationException>(exception);
		Assert.False(result);
		Assert.Empty(parameters);
	}

	[Fact]
	public void Keeps_The_Name_Of_An_Apps_Own_Type()
	{
		// Act
		var result = RouteParam.TryParse("/posts/{id:postid}", out var parameters);

		// Assert
		Assert.True(result);
		Assert.Equal([new("id", "postid", false)], parameters);
	}
}
