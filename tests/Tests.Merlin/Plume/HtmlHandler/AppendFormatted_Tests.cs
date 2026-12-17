// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Globalization;
using Wrap;

namespace Merlin.Plume.HtmlHandler_Tests;

public class AppendFormatted_Tests
{
	public class Text
	{
		[Theory]
		[InlineData("<script>", "&lt;script&gt;")]
		[InlineData("a & b", "a &amp; b")]
		[InlineData("\" onclick=\"x", "&quot; onclick=&quot;x")]
		[InlineData("' onclick='x", "&#x27; onclick=&#x27;x")]
		public void Is_Encoded(string value, string expected)
		{
			// Arrange

			// Act
			var result = H.Of($"<p>{value}</p>");

			// Assert
			Assert.Equal($"<p>{expected}</p>", result.Value);
		}

		[Fact]
		public void Null_Writes_Nothing()
		{
			// Arrange
			string? value = null;

			// Act
			var result = H.Of($"<p>{value}</p>");

			// Assert
			Assert.Equal("<p></p>", result.Value);
		}
	}

	public class Encoded_Html
	{
		[Fact]
		public void Is_Not_Encoded_Again()
		{
			// Arrange
			var inner = H.Of($"<b>{"<"}</b>");

			// Act
			var result = H.Of($"<p>{inner}</p>");

			// Assert
			Assert.Equal("<p><b>&lt;</b></p>", result.Value);
		}

		[Fact]
		public void Default_Writes_Nothing()
		{
			// Arrange
			Html value = default;

			// Act
			var result = H.Of($"<p>{value}</p>");

			// Assert
			Assert.Equal("<p></p>", result.Value);
		}
	}

	public class Formattable_Value
	{
		[Fact]
		public void Uses_Format()
		{
			// Arrange
			var value = new DateOnly(2026, 12, 16);

			// Act
			var result = H.Of($"{value:yyyy-MM-dd}");

			// Assert
			Assert.Equal("2026-12-16", result.Value);
		}

		[Fact]
		public void Is_Encoded_After_Formatting()
		{
			// Arrange
			var value = 5;

			// Act
			var result = H.Of($"{value:'<b>'0}");

			// Assert
			Assert.Equal("&lt;b&gt;5", result.Value);
		}

		[Fact]
		public void Uses_Display_Culture_Not_Current_Culture()
		{
			// Arrange
			var value = 1234.5m;
			var current = (CultureInfo)CultureInfo.InvariantCulture.Clone();
			current.NumberFormat.NumberDecimalSeparator = "_";
			CultureInfo.CurrentCulture = current;

			// Act
			var result = H.Of($"{value}");

			// Assert
			Assert.Equal(value.ToString(F.DisplayCulture), result.Value);
		}
	}
}
