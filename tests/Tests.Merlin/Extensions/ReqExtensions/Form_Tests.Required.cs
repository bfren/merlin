// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Wrap.Testing;

namespace Merlin.Extensions.ReqExtensions_Tests;

public partial class Form_Tests
{
	public class Required
	{
		private const string MissingFields = "Form fields {Names} are missing.";

		[Fact]
		public async Task Absent_Required_Field_Is_Missing()
		{
			// Arrange

			// Act
			var result = await Bind<RequiredDto>("title=x");

			// Assert
			AssertFailure(result, Wrap.FailureKind.Invalid, MissingFields, "views");
		}

		[Fact]
		public async Task Empty_Required_Field_Is_Missing()
		{
			// Arrange

			// Act
			var result = await Bind<RequiredDto>("views=&title=x");

			// Assert
			// a blank box is not 0
			AssertFailure(result, Wrap.FailureKind.Invalid, MissingFields, "views");
		}

		[Fact]
		public async Task Every_Missing_Field_Is_Named()
		{
			// Arrange

			// Act
			var result = await Bind<RequiredDto>("views=");

			// Assert
			// in property order, in one failure
			AssertFailure(result, Wrap.FailureKind.Invalid, MissingFields, "views, title");
		}

		[Fact]
		public async Task Explicit_Zero_Is_Bound()
		{
			// Arrange

			// Act
			var result = await Bind<RequiredDto>("views=0&title=x");

			// Assert
			Assert.Equal(0, result.AssertOk().Views);
		}

		[Fact]
		public async Task Absent_JsonRequired_Field_Is_Missing()
		{
			// Arrange

			// Act
			var result = await Bind<RequiredDto>("views=1");

			// Assert
			AssertFailure(result, Wrap.FailureKind.Invalid, MissingFields, "title");
		}

		[Fact]
		public async Task Binds_When_Required_Fields_Have_Values()
		{
			// Arrange
			var views = Rnd.Int;
			var title = Rnd.Str;

			// Act
			var result = await Bind<RequiredDto>($"views={views}&title={title}");

			// Assert
			var value = result.AssertOk();
			Assert.Equal(views, value.Views);
			Assert.Equal(title, value.Title);
			value.Page.AssertNone();
		}

		[Fact]
		public async Task Absent_Required_Nested_Object_Is_Missing()
		{
			// Arrange

			// Act
			var result = await Bind<RequiredOrderDto>("");

			// Assert
			AssertFailure(result, Wrap.FailureKind.Invalid, MissingFields, "geo");
		}

		[Fact]
		public async Task Empty_Required_Nested_Field_Is_Missing_With_Dotted_Name()
		{
			// Arrange

			// Act
			var result = await Bind<RequiredOrderDto>("geo.lat=");

			// Assert
			AssertFailure(result, Wrap.FailureKind.Invalid, MissingFields, "geo.lat");
		}

		[Fact(Skip = "Waits for bfren/wrap#294: MaybeJsonConverter reports the path $")]
		public async Task Invalid_Maybe_Field_Is_Named()
		{
			// Arrange

			// Act
			var result = await Bind<RequiredDto>("views=1&title=x&page=abc");

			// Assert
			AssertFailure(result, Wrap.FailureKind.Invalid, InvalidField, "page");
		}
	}
}
