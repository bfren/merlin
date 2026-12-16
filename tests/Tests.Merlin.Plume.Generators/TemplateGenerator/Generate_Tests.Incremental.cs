// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Merlin.Plume.Generators.TemplateGenerator_Tests;

public partial class Generate_Tests
{
	public class Incremental
	{
		private static readonly string Code =
			Views("""
				[Template("index")] public static partial Html A();
				[Template("other")] public static partial Html B();
				""");

		private static readonly Template Other =
			new("/app/Views/other.plume", "<b></b>");

		/// <summary>
		/// The template of each view that was generated again in the last run.
		/// </summary>
		private static string[] Changed(GeneratorDriver driver) =>
			[.. driver.GetRunResult().Results.Single().TrackedSteps["Views"]
				.SelectMany(x => x.Outputs)
				.Where(x => x.Reason is not (IncrementalStepRunReason.Cached or IncrementalStepRunReason.Unchanged))
				.Select(x => Path.GetFileName(((ValueTuple<AdditionalText, TemplateMethod>)x.Value).Item1.Path))];

		[Fact]
		public void First_Run_Generates_Every_View()
		{
			// Arrange

			// Act
			var result = Driver(Index(), Other).RunGenerators(Compile(Code), TestContext.Current.CancellationToken);

			// Assert
			Assert.Equal(["index.plume", "other.plume"], Changed(result).Order());
		}

		[Fact]
		public void Saving_A_Template_Generates_Only_Its_View()
		{
			// Arrange
			var index = Index();
			var compilation = Compile(Code);
			var driver = Driver(index, Other).RunGenerators(compilation, TestContext.Current.CancellationToken);

			// Act
			var result = driver.ReplaceAdditionalText(index, Index("<i></i>")).RunGenerators(compilation, TestContext.Current.CancellationToken);

			// Assert
			Assert.Equal(["index.plume"], Changed(result));
			Assert.Contains("<i></i>", string.Concat(result.GetRunResult().GeneratedTrees), StringComparison.Ordinal);
		}

		[Fact]
		public void Moving_A_Method_Down_Generates_Nothing()
		{
			// Arrange
			var compilation = Compile(Code);
			var driver = Driver(Index(), Other).RunGenerators(compilation, TestContext.Current.CancellationToken);
			var tree = compilation.SyntaxTrees.Single();
			var moved = CSharpSyntaxTree.ParseText($"// new line\n{Code}", path: ViewsPath, cancellationToken: TestContext.Current.CancellationToken);

			// Act
			var result = driver.RunGenerators(compilation.ReplaceSyntaxTree(tree, moved), TestContext.Current.CancellationToken);

			// Assert
			Assert.Empty(Changed(result));
		}
	}
}
