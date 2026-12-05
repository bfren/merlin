// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Routes.Templates.Template_Tests;

public partial class Parse_Tests
{
	public class Optional_Params
	{
		[Fact]
		public void Last_Optional_Param_Is_Parsed()
		{
			// Arrange
			var types = new ParamTypes();

			// Act
			var result = Template.Parse("/posts/{id:int?}", types);

			// Assert
			Assert.Equal([new Literal("posts"), new OptionalParam("id", types.Get("int"))], result.Segments);
		}

		[Fact]
		public void Optional_String_Param_Is_Parsed()
		{
			// Arrange
			var types = new ParamTypes();

			// Act
			var result = Template.Parse("/{slug:string?}", types);

			// Assert
			Assert.Equal(new OptionalParam("slug", types.Get("string")), Assert.Single(result.Segments));
		}

		[Fact]
		public void Optional_Param_Uses_Custom_Param_Type()
		{
			// Arrange
			var types = new ParamTypes();
			types.Add<decimal>("money");

			// Act
			var result = Template.Parse("/{price:money?}", types);

			// Assert
			var param = Assert.IsType<OptionalParam>(Assert.Single(result.Segments));
			Assert.Equal(typeof(decimal), param.Type.Type);
		}

		[Fact]
		public void Keeps_Optional_Marker_In_Source()
		{
			// Arrange

			// Act
			var result = Template.Parse("posts//{id:int?}/", new());

			// Assert
			Assert.Equal("/posts/{id:int?}", result.Source);
		}

		[Fact]
		public void Optional_Param_Not_Last_Throws()
		{
			// Arrange

			// Act
			var result = Record.Exception(() => Template.Parse("/{id:int?}/comments", new()));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains("an optional parameter must be the last segment", ex.Message);
		}

		[Fact]
		public void Untyped_Optional_Param_Throws()
		{
			// Arrange

			// Act
			var result = Record.Exception(() => Template.Parse("/{slug?}", new()));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains("an optional parameter must have a type", ex.Message);
		}

		[Theory]
		[InlineData("/{path:*?}")]
		[InlineData("/{path:*?}/x")]
		public void Optional_Catch_All_Throws(string source)
		{
			// Arrange

			// Act
			var result = Record.Exception(() => Template.Parse(source, new()));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains("a catch-all must not be optional", ex.Message);
		}

		[Fact]
		public void Only_One_Optional_Marker_Is_Removed()
		{
			// Arrange

			// Act
			var result = Record.Exception(() => Template.Parse("/{id:int??}", new()));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains("Unknown route param type 'int?'", ex.Message);
		}

		[Fact]
		public void Optional_Param_Without_Name_Throws()
		{
			// Arrange

			// Act
			var result = Record.Exception(() => Template.Parse("/{:int?}", new()));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains("invalid parameter", ex.Message);
		}

		[Theory]
		[InlineData("/{id}/{id:int?}")]
		[InlineData("/{ID}/{id:int?}")]
		public void Repeated_Optional_Param_Name_Throws(string source)
		{
			// Arrange

			// Act
			var result = Record.Exception(() => Template.Parse(source, new()));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Contains("repeats a parameter name", ex.Message);
		}

		[Fact]
		public void Error_Shows_Rebuilt_Source()
		{
			// Arrange

			// Act
			var result = Record.Exception(() => Template.Parse("//{id:int?}//b", new()));

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.StartsWith("'/{id:int?}/b': an optional parameter must be the last segment.", ex.Message);
		}
	}
}
