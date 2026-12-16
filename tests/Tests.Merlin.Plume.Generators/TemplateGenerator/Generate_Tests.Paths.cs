// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Microsoft.CodeAnalysis.CSharp;

namespace Merlin.Plume.Generators.TemplateGenerator_Tests;

public partial class Generate_Tests
{
	public class Paths
	{
		private static readonly Template Page =
			new("/app/Pages/index.plume", "<p></p>");

		[Fact]
		public void Can_Use_A_Constant()
		{
			// Arrange
			var code = Views("""
				private const string Pages = "../Pages/";
				[Template(Pages + "index")] public static partial Html A();
				[Template($"{Pages}index")] public static partial Html B();
				""");

			// Act
			var result = Run(code, Page);

			// Assert
			Assert.Empty(result);
		}

		[Theory]
		[InlineData("", "Template")]
		[InlineData("", "Template()")]
		[InlineData("[TemplateBase(\"../Views\")]", "Template")]
		public void Default_To_Index(string templateBase, string template)
		{
			// Arrange
			var code = $$"""
				using Merlin.Plume;
				{{templateBase}} static partial class Views { [{{template}}] public static partial Html Home(); }
				""";

			// Act
			var found = Run(code, Index());
			var missing = Run(code);

			// Assert
			Assert.Empty(found);
			Assert.Contains("PLUME001 Views.cs", missing);
		}

		[Theory]
		[InlineData("../Pages")]
		[InlineData("../Pages/")]
		[InlineData("..\\\\Pages")]
		public void Start_From_Template_Base(string folder)
		{
			// Arrange
			var code = $$"""
				using Merlin.Plume;
				[TemplateBase("{{folder}}")] static partial class Views { [Template("index")] public static partial Html Index(); }
				""";

			// Act
			var result = Run(code, Page);

			// Assert
			Assert.Empty(result);
		}

		[Theory]
		[InlineData("TemplateBase")]
		[InlineData("TemplateBase()")]
		public void Template_Base_Defaults_To_Views(string templateBase)
		{
			// Arrange
			var code = $$"""
				using Merlin.Plume;
				[{{templateBase}}] static partial class Pages { [Template] public static partial Html Index(); }
				""";

			// Act
			var inViews = Run(code, new Template("/app/Views/Views/index.plume", "<p></p>"));
			var besideFile = Run(code, Index());

			// Assert
			Assert.Empty(inViews);
			Assert.Contains("PLUME001 Views.cs", besideFile);
		}

		[Theory]
		[InlineData("")]
		[InlineData(".")]
		public void Empty_Template_Base_Is_The_Folder_Of_The_File(string folder)
		{
			// Arrange
			var code = $$"""
				using Merlin.Plume;
				[TemplateBase("{{folder}}")] static partial class Views { [Template("index")] public static partial Html Index(); }
				""";

			// Act
			var result = Run(code, Index());

			// Assert
			Assert.Empty(result);
		}

		[Fact]
		public void Can_Leave_Template_Base()
		{
			// Arrange
			var code = """
				using Merlin.Plume;
				[TemplateBase("../Pages/Blog")] static partial class Views { [Template("../index")] public static partial Html Index(); }
				""";

			// Act
			var result = Run(code, Page);

			// Assert
			Assert.Empty(result);
		}

		[Fact]
		public void Nested_Type_Uses_The_Nearest_Template_Base()
		{
			// Arrange
			var code = """
				using Merlin.Plume;
				[TemplateBase("../Pages")]
				static partial class Outer
				{
					static partial class A { [Template("index")] public static partial Html Index(); }
					[TemplateBase("../Other")] static partial class B { [Template("index")] public static partial Html Index(); }
				}
				""";

			// Act
			var result = Run(code, Page, new Template("/app/Other/index.plume", ""));

			// Assert
			Assert.Empty(result);
		}

		[Fact]
		public void Missing_Template_Is_Reported_With_Template_Base()
		{
			// Arrange
			var code = """
				using Merlin.Plume;
				[TemplateBase("../Pages")] static partial class Views { [Template("index")] public static partial Html Index(); }
				""";

			// Act
			var result = Run(code, Index());

			// Assert
			Assert.Equal(["PLUME001 Views.cs"], result);
		}

		[Fact]
		public void Template_Base_In_Another_Part_Counts_From_That_File_And_Can_Change()
		{
			// Arrange
			static CSharpSyntaxTree Part(string folder) =>
				(CSharpSyntaxTree)CSharpSyntaxTree.ParseText($"[Merlin.Plume.TemplateBase(\"{folder}\")] static partial class Views;", path: "/app/Site/Base.cs", cancellationToken: TestContext.Current.CancellationToken);
			var wrong = Part("Wrong");
			var compilation = Compile("static partial class Views { [Merlin.Plume.Template(\"index\")] public static partial Merlin.Plume.Html Index(); }").AddSyntaxTrees(wrong);
			var driver = Driver(new Template("/app/Site/Right/index.plume", "")).RunGenerators(compilation, TestContext.Current.CancellationToken);

			// Act
			var result = driver.RunGenerators(compilation.ReplaceSyntaxTree(wrong, Part("Right")), TestContext.Current.CancellationToken);

			// Assert
			Assert.Equal("PLUME001", Assert.Single(driver.GetRunResult().Diagnostics).Id);
			Assert.Empty(result.GetRunResult().Diagnostics);
		}
	}
}
