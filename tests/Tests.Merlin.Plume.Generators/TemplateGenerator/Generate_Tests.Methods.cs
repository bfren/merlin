// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Plume.Generators.TemplateGenerator_Tests;

public partial class Generate_Tests
{
	public class Methods
	{
		[Theory]
		[InlineData("[Template(\"index\")] public static partial Html Index();")]
		[InlineData("[Template(\"index.plume\")] internal static partial Html Index();")]
		[InlineData("[Template(\"index\")] private static partial Html Index();")]
		[InlineData("[Template(\"../Views/index\")] public static partial Html Index();")]
		[InlineData("[Template(\"INDEX\")] public static partial Html Index();")]
		[InlineData("[Template(\"index\")] public static partial Merlin.Plume.Html Index();")]
		[InlineData("[Template(\"index\")] public static partial Html Index(string? a, int b = 2, params int[] c);")]
		[InlineData("[Template(\"index\")] public static partial Html Index(this string a);")]
		[InlineData("[Template(\"index\")] public static partial Html Index(string @class);")]
		[InlineData("[Template(\"index\")] public static partial Html Index([System.Diagnostics.CodeAnalysis.AllowNull] string a);")]
		public void Compile_With_Their_Template(string method)
		{
			// Arrange

			// Act
			var result = Run(Views(method), Index());

			// Assert
			Assert.Empty(result);
		}

		[Fact]
		public void Overloads_And_One_Template_For_Two_Methods()
		{
			// Arrange
			var code = Views("""
				[Template("index")] public static partial Html A(int a);
				[Template("index")] public static partial Html A(string a);
				[Template("index")] public static partial Html B();
				""");

			// Act
			var result = Run(code, Index());

			// Assert
			Assert.Empty(result);
		}

		[Theory]
		[InlineData("int", "int?")]
		[InlineData("string", "string[]")]
		[InlineData("string[]", "string[][]")]
		[InlineData("(int, int)", "(int, int)?")]
		[InlineData("System.Collections.Generic.List<int>", "System.Collections.Generic.List<int?>")]
		public void Overloads_Can_Differ_Only_By_Symbols(string first, string second)
		{
			// Arrange
			var code = Views($"""
				[Template] public static partial Html A({first} a);
				[Template] public static partial Html A({second} a);
				""");

			// Act
			var result = Run(code, Index());

			// Assert
			Assert.Empty(result);
		}

		[Theory]
		[InlineData("Failure x")]
		[InlineData("this Failure x, params Failure[] y")]
		[InlineData("Failure? x, (int A, Failure? B)[] y, System.Collections.Generic.List<string?> z, dynamic w")]
		public void Parameter_Can_Be_An_App_Type_With_The_Name_Of_A_Wrap_Type(string parameters)
		{
			// Arrange
			var code = $$"""
				using Merlin.Plume;
				using Shop;
				namespace App { static partial class Views { [Template] public static partial Html Index({{parameters}}); } }
				namespace Shop { public record class Failure(string Name); }
				""";

			// Act
			var result = Run(code, Index("{~ x?.Name ~}"));

			// Assert
			Assert.Empty(result);
		}

		[Fact]
		public void Templates_Can_Call_Each_Other()
		{
			// Arrange
			var code = Views("""
				[Template("index")] public static partial Html Index(string[] names);
				[Template("item")] private static partial Html Item(string name);
				""");

			// Act
			var result = Run(code, Index("{~@ each x in names ~}{~ Item(x) ~}{~@ /each ~}"), new Template("/app/Views/item.plume", "<li>{~ name ~}</li>"));

			// Assert
			Assert.Empty(result);
		}

		[Theory]
		[InlineData("static partial class A", "partial record class B")]
		[InlineData("partial record A", "static partial class B")]
		[InlineData("partial struct A", "partial record struct B<T>")]
		[InlineData("partial interface A", "partial class B")]
		public void Can_Be_In_Nested_Types(string outer, string inner)
		{
			// Arrange
			var code = $$"""
				using Merlin.Plume;
				{{outer}} { {{inner}} { [Template("index")] public static partial Html Index(); } }
				""";

			// Act
			var result = Run(code, Index());

			// Assert
			Assert.Empty(result);
		}

		[Theory]
		[InlineData("[Template(\"index\")] public partial Html Index();")]
		[InlineData("[Template(\"index\")] public static Html Index() => default;")]
		[InlineData("[Template(\"index\")] public static partial string Index();")]
		[InlineData("[Template(\"index\")] public static partial Html Index<T>();")]
		[InlineData("[Template(\"index\")] public static partial Html Index(ref int a);")]
		[InlineData("[Template(\"index\")] public static partial Html Index(in int a);")]
		public void Invalid_Method_Is_Reported(string method)
		{
			// Arrange

			// Act
			var result = Run(Views(method), Index());

			// Assert
			Assert.Contains("PLUME008 Views.cs", result);
		}
	}
}
