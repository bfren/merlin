// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Wrap.Testing;

namespace Merlin.Extensions.ReqExtensions_Tests;

public partial class Form_Tests
{
	/// <summary>
	/// An empty field is missing, as an empty query value is (#109). Reading it as <c>""</c> made a blank optional
	/// number a 400 in a POSTed form but <c>None</c> in a GET form.
	/// </summary>
	public class Empty
	{
		[Fact]
		public async Task Absent_Maybe_Is_None()
		{
			// Arrange

			// Act
			var result = await Bind<SearchDto>("");

			// Assert
			var value = result.AssertOk();
			value.Page.AssertNone();
			value.Q.AssertNone();
		}

		[Fact]
		public async Task Empty_Maybe_Number_Is_None()
		{
			// Arrange

			// Act
			var result = await Bind<SearchDto>("page=");

			// Assert
			result.AssertOk().Page.AssertNone();
		}

		[Fact]
		public async Task Empty_Maybe_String_Is_None()
		{
			// Arrange

			// Act
			var result = await Bind<SearchDto>("q=");

			// Assert
			result.AssertOk().Q.AssertNone();
		}

		[Fact]
		public async Task Empty_Fields_Are_None_Together()
		{
			// Arrange

			// Act
			var result = await Bind<SearchDto>("page=&q=");

			// Assert
			var value = result.AssertOk();
			value.Page.AssertNone();
			value.Q.AssertNone();
		}

		[Fact]
		public async Task Empty_Field_Leaves_Others_Bound()
		{
			// Arrange
			var q = Rnd.Str;

			// Act
			var result = await Bind<SearchDto>($"page=&q={q}");

			// Assert
			var value = result.AssertOk();
			value.Page.AssertNone();
			Assert.Equal(q, value.Q.AssertSome());
		}

		[Fact]
		public async Task Empty_Value_In_Repeated_Field_Is_Left_Out()
		{
			// Arrange
			var id = Rnd.Int;

			// Act
			var result = await Bind<SearchDto>($"ids=&ids={id}&ids=");

			// Assert
			// as QueryAll<T> skips it
			Assert.Equal([id], result.AssertOk().Ids ?? []);
		}

		[Fact]
		public async Task Empty_Values_In_Repeated_Field_Are_Empty_Array()
		{
			// Arrange

			// Act
			var result = await Bind<SearchDto>("ids=&ids=");

			// Assert
			Assert.Equal([], result.AssertOk().Ids ?? [-1]);
		}

		[Fact]
		public async Task Empty_Single_Value_For_Array_Is_Null()
		{
			// Arrange

			// Act
			var result = await Bind<SearchDto>("ids=");

			// Assert
			// left out, as if not sent
			Assert.Null(result.AssertOk().Ids);
		}

		[Fact]
		public async Task Empty_Nullable_String_Is_Null()
		{
			// Arrange

			// Act
			var result = await Bind("title=");

			// Assert
			// as if the field had not been sent, so not ""
			Assert.Null(result.AssertOk().Title);
		}
	}
}
