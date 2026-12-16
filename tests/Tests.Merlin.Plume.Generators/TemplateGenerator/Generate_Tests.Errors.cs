// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Microsoft.CodeAnalysis;

namespace Merlin.Plume.Generators.TemplateGenerator_Tests;

public partial class Generate_Tests
{
	public class Errors
	{
		[Fact]
		public void Missing_Template_Is_Reported_Once_At_The_Method()
		{
			// Arrange
			var code = Views("[Template(\"missing\")] public static partial Html Index();");

			// Act
			var result = Run(code, Index());

			// Assert
			Assert.Equal(["PLUME001 Views.cs"], result);
		}

		[Fact]
		public void Template_Mistake_Is_Reported_Once_In_The_Template()
		{
			// Arrange
			var code = Views("[Template(\"index\")] public static partial Html Index();");

			// Act
			var result = Run(code, Index("{~@ if true ~}"));

			// Assert
			Assert.Equal(["PLUME003 index.plume"], result);
		}

		[Fact]
		public void Compiler_Error_Is_Reported_In_The_Template()
		{
			// Arrange
			var code = Views("[Template(\"index\")] public static partial Html Index(string name);");

			// Act
			var result = Run(code, Index("{~ name.Wibble ~}"));

			// Assert
			Assert.Equal(["CS1061 index.plume"], result);
		}

		[Theory]
		[InlineData("title", new string[0])]
		[InlineData("titel", new[] { "CS0103 index.plume" })]
		public void Tag_Can_Be_Far_Along_A_Line(string code, string[] expected)
		{
			// Arrange
			var template = Index($"{new string('x', 70_000)}{{~ {code} ~}}");

			// Act
			var result = Run(Views("[Template] public static partial Html Index(string title);"), template);

			// Assert
			Assert.Equal(expected, result);
		}

		[Fact]
		public void Possible_Null_Is_Reported_In_The_Template()
		{
			// Arrange
			var code = Views("[Template(\"index\")] public static partial Html Index(string? name);");

			// Act
			var result = Run(code, Index("{~ name.Length ~}"));

			// Assert
			Assert.Equal(["CS8602 index.plume"], result);
		}

		[Fact]
		public void Project_Without_Nullable_Has_No_Nullable_Warnings()
		{
			// Arrange
			var code = Views("[Template(\"index\")] public static partial Html Index(string name);");

			// Act
			_ = Driver(Index("{~ name.Length ~}")).RunGeneratorsAndUpdateCompilation(
				Compile(code, NullableContextOptions.Disable), out var output, out _, TestContext.Current.CancellationToken);

			// Assert
			Assert.Empty(output.GetDiagnostics(TestContext.Current.CancellationToken).Where(x => x.Severity >= DiagnosticSeverity.Warning));
		}

		[Fact]
		public void File_Listed_Twice_Is_Used_Once()
		{
			// Arrange
			var code = Views("[Template(\"index\")] public static partial Html Index();");

			// Act
			var result = Run(code, Index(), Index());

			// Assert
			Assert.Empty(result);
		}
	}
}
