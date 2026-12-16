// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Wrap.Testing;

namespace Merlin.Extensions.ReqExtensions_Tests;

public partial class Form_Tests
{
	public class Checkboxes
	{
		[Theory]
		[InlineData("on")]
		[InlineData("true")]
		[InlineData("1")]
		[InlineData("ON")]
		[InlineData("True")]
		public async Task Checked_Is_True(string value)
		{
			// Arrange

			// Act
			var result = await Bind($"draft={value}");

			// Assert
			Assert.True(result.AssertOk().Draft);
		}

		[Fact]
		public async Task Absent_Is_False()
		{
			// Arrange

			// Act
			var result = await Bind("title=x");

			// Assert
			Assert.False(result.AssertOk().Draft);
		}

		[Theory]
		[InlineData("off")]
		[InlineData("false")]
		[InlineData("0")]
		[InlineData("OFF")]
		[InlineData("False")]
		public async Task Unchecked_Is_False(string value)
		{
			// Arrange

			// Act
			var result = await Bind($"draft={value}");

			// Assert
			Assert.False(result.AssertOk().Draft);
		}

		[Fact]
		public async Task Empty_Is_False()
		{
			// Arrange

			// Act
			var result = await Bind("draft=");

			// Assert
			// an empty field is left out (#109), as an unchecked box is
			Assert.False(result.AssertOk().Draft);
		}

		[Theory]
		[InlineData("yes")]
		[InlineData("2")]
		public async Task Other_Value_Is_Invalid_Field(string value)
		{
			// Arrange

			// Act
			var result = await Bind($"draft={value}");

			// Assert
			// anything else fails rather than quietly becoming false
			AssertFailure(result, HttpKind.BadRequest, InvalidField, "draft");
		}

		[Theory]
		[InlineData("on", true)]
		[InlineData("1", true)]
		[InlineData("off", false)]
		[InlineData("yes", true)]   // only the property's own converter reads this
		public async Task Property_With_Its_Own_Converter_Gets_A_Boolean(string value, bool expected)
		{
			// Arrange

			// Act
			var result = await Bind<AttributesDto>($"agree={value}");

			// Assert
			Assert.Equal(expected, result.AssertOk().Agree);
		}
	}
}
