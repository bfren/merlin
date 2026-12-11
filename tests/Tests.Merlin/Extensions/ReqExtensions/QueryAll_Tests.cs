// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using static Merlin.Extensions.ReqExtensions_Tests.Helpers;

namespace Merlin.Extensions.ReqExtensions_Tests;

public class QueryAll_Tests
{
	public class Present
	{
		[Fact]
		public void Returns_Single_Parsed_Value()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReq(query: $"?id={value}");

			// Act
			var result = req.QueryAll<int>("id");

			// Assert
			Assert.Equal([value], result);
		}

		[Fact]
		public void Returns_Every_Parsed_Value_In_Order()
		{
			// Arrange
			var (v0, v1, v2) = (Rnd.Int, Rnd.Int, Rnd.Int);
			var req = NewReq(query: $"?id={v0}&id={v1}&id={v2}");

			// Act
			var result = req.QueryAll<int>("id");

			// Assert
			Assert.Equal([v0, v1, v2], result);
		}

		[Fact]
		public void Returns_Every_String_In_Order()
		{
			// Arrange
			var (v0, v1) = (Rnd.Str, Rnd.Str);
			var req = NewReq(query: $"?q={v0}&q={v1}");

			// Act
			var result = req.QueryAll<string>("q");

			// Assert
			Assert.Equal([v0, v1], result);
		}

		[Fact]
		public void Keeps_Duplicate_Values()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReq(query: $"?id={value}&id={value}");

			// Act
			var result = req.QueryAll<int>("id");

			// Assert
			Assert.Equal([value, value], result);
		}

		[Fact]
		public void Ignores_Key_Case()
		{
			// Arrange
			var (v0, v1) = (Rnd.Int, Rnd.Int);
			var req = NewReq(query: $"?ID={v0}&id={v1}");

			// Act
			var result = req.QueryAll<int>("Id");

			// Assert
			Assert.Equal([v0, v1], result);
		}

		[Fact]
		public void Ignores_Other_Keys()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReq(query: $"?id={value}&other={Rnd.Int}");

			// Act
			var result = req.QueryAll<int>("id");

			// Assert
			Assert.Equal([value], result);
		}

		[Fact]
		public void Parses_With_Invariant_Culture()
		{
			// Arrange
			var req = NewReq(query: "?d=1.5&d=2.25");

			// Act
			var result = req.QueryAll<decimal>("d");

			// Assert
			Assert.Equal([1.5m, 2.25m], result);
		}
	}

	public class Missing
	{
		[Fact]
		public void Returns_Empty_List()
		{
			// Arrange
			var req = NewReq(query: $"?other={Rnd.Int}");

			// Act
			var result = req.QueryAll<int>("id");

			// Assert
			Assert.Empty(result);
		}

		[Fact]
		public void No_Query_String_Returns_Empty_List()
		{
			// Arrange
			var req = NewReq();

			// Act
			var result = req.QueryAll<string>("q");

			// Assert
			Assert.Empty(result);
		}
	}

	public class Empty
	{
		[Theory]
		[InlineData("?id=")]
		[InlineData("?id")]
		[InlineData("?id=&id")]
		public void Only_Empty_Values_Returns_Empty_List(string query)
		{
			// Arrange
			var req = NewReq(query: query);

			// Act
			var result = req.QueryAll<int>("id");

			// Assert
			Assert.Empty(result);
		}

		[Fact]
		public void Skips_Empty_Values()
		{
			// Arrange
			var (v0, v1) = (Rnd.Int, Rnd.Int);
			var req = NewReq(query: $"?id={v0}&id=&id&id={v1}");

			// Act
			var result = req.QueryAll<int>("id");

			// Assert
			Assert.Equal([v0, v1], result);
		}

		[Theory]
		[InlineData("?q=")]
		[InlineData("?q")]
		[InlineData("?q=&q")]
		public void Only_Empty_Strings_Returns_Empty_List(string query)
		{
			// Arrange
			// string's TryParse accepts "", so an empty value must be skipped before parsing
			var req = NewReq(query: query);

			// Act
			var result = req.QueryAll<string>("q");

			// Assert
			Assert.Empty(result);
		}

		[Fact]
		public void Skips_Empty_Strings()
		{
			// Arrange
			var (v0, v1) = (Rnd.Str, Rnd.Str);
			var req = NewReq(query: $"?q={v0}&q=&q&q={v1}");

			// Act
			var result = req.QueryAll<string>("q");

			// Assert
			Assert.Equal([v0, v1], result);
		}
	}

	public class Invalid
	{
		[Fact]
		public void Skips_Unparseable_Values()
		{
			// Arrange
			var (v0, v1) = (Rnd.Int, Rnd.Int);
			var req = NewReq(query: $"?id={v0}&id=abc&id={v1}");

			// Act
			var result = req.QueryAll<int>("id");

			// Assert
			Assert.Equal([v0, v1], result);
		}

		[Theory]
		[InlineData("?id=abc")]
		[InlineData("?id=abc&id=1.5&id=")]
		public void Only_Unparseable_Values_Returns_Empty_List(string query)
		{
			// Arrange
			var req = NewReq(query: query);

			// Act
			var result = req.QueryAll<int>("id");

			// Assert
			Assert.Empty(result);
		}
	}
}
