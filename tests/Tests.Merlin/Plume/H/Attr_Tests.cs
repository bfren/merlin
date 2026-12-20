// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Wrap;

namespace Merlin.Plume.H_Tests;

public class Attr_Tests
{
	public class Flag
	{
		[Fact]
		public void On_Writes_A_Space_And_The_Name()
		{
			// Arrange
			var name = Rnd.Str;

			// Act
			var result = H.Attr(name, true);

			// Assert
			Assert.Equal($" {name}", result.Value);
		}

		[Fact]
		public void Off_Writes_Nothing()
		{
			// Arrange

			// Act
			var result = H.Attr(Rnd.Str, false);

			// Assert
			// the space belongs to the attribute, so a tag with no attribute has no space left in it
			Assert.Equal(Html.Empty, result);
		}
	}

	public class Value
	{
		[Fact]
		public void Some_Writes_A_Space_The_Name_And_The_Quoted_Value()
		{
			// Arrange
			var (name, value) = (Rnd.Str, Rnd.Str);

			// Act
			var result = H.Attr(name, M.Wrap(value));

			// Assert
			Assert.Equal($" {name}=\"{value}\"", result.Value);
		}

		[Fact]
		public void None_Writes_Nothing()
		{
			// Arrange

			// Act
			var result = H.Attr(Rnd.Str, M.None);

			// Assert
			Assert.Equal(Html.Empty, result);
		}

		[Fact]
		public void Plain_String_Is_Written()
		{
			// Arrange
			var (name, value) = (Rnd.Str, Rnd.Str);

			// Act
			var result = H.Attr(name, value);

			// Assert
			Assert.Equal($" {name}=\"{value}\"", result.Value);
		}

		[Fact]
		public void Empty_String_Still_Writes_The_Attribute()
		{
			// Arrange
			var name = Rnd.Str;

			// Act
			var result = H.Attr(name, string.Empty);

			// Assert
			// only None leaves the attribute out: value="" and alt="" mean something different from no attribute
			Assert.Equal($" {name}=\"\"", result.Value);
		}

		[Theory]
		[InlineData("a & b", "a &amp; b")]
		[InlineData("\" onclick=\"x", "&quot; onclick=&quot;x")]
		public void Is_Encoded(string value, string expected)
		{
			// Arrange
			var name = Rnd.Str;

			// Act
			var result = H.Attr(name, value);

			// Assert
			Assert.Equal($" {name}=\"{expected}\"", result.Value);
		}
	}
}
