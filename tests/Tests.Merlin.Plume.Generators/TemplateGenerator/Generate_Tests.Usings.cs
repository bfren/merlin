// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Plume.Generators.TemplateGenerator_Tests;

public partial class Generate_Tests
{
	public class Usings
	{
		private const string Models =
			"""
			namespace App.Models { public record Post(string Title); public static class Text { public static string Up(string x) => x; } }
			""";

		[Theory]
		[InlineData("using Merlin.Plume; using App.Models;")]
		[InlineData("using Merlin.Plume; using Post = App.Models.Post; using App.Models;")]
		[InlineData("global using Merlin.Plume; using App.Models;")]
		public void From_The_File_Apply_In_The_Template(string usings)
		{
			// Arrange
			var code = $$"""
				{{usings}}
				namespace App.Pages { static partial class Views { [Template("index")] public static partial Html Index(Post post); } }
				{{Models}}
				""";

			// Act
			var result = Run(code, Index("{~ Text.Up(new Post(post.Title).Title) ~}"));

			// Assert
			Assert.Empty(result);
		}

		[Theory]
		[InlineData("")]
		[InlineData("using Wrap;")]
		[InlineData("using Wrap.Extensions;")]
		[InlineData("using Wrap; using Wrap.Extensions;")]
		[InlineData("using global::Wrap;")]
		[InlineData("global using Wrap; global using Wrap.Extensions;")]
		[InlineData("using W = Wrap;")]
		[InlineData("using static Wrap.R;")]
		public void Wrap_And_Its_Extensions_Are_Always_There(string usings)
		{
			// Arrange
			var code = $$"""
				{{usings}}
				static partial class Views { [Merlin.Plume.Template("index")] public static partial Merlin.Plume.Html Index(Wrap.Maybe<string> text); }
				""";

			// Act
			var result = Run(code, Index("{~@ if text is None ~}none{~@ else if text is Some<string>(var x) ~}{~ x ~}{~@ /if ~}{~ text.Map(x => x.Length).UnwrapOr(0) ~}"));

			// Assert
			Assert.Empty(result);
		}

		[Fact]
		public void Static_Using_Applies_In_The_Template()
		{
			// Arrange
			var code = $$"""
				using Merlin.Plume; using static App.Models.Text;
				static partial class Views { [Template("index")] public static partial Html Index(); }
				{{Models}}
				""";

			// Act
			var result = Run(code, Index("{~ Up(\"a\") ~}"));

			// Assert
			Assert.Empty(result);
		}

		[Fact]
		public void In_A_Namespace_Are_Relative_To_It()
		{
			// Arrange
			var code = $$"""
				namespace App { using Merlin.Plume; using Models; static partial class Views { [Template("index")] public static partial Html Index(Post post); } }
				{{Models}}
				""";

			// Act
			var result = Run(code, Index("{~ post.Title ~}"));

			// Assert
			Assert.Empty(result);
		}
	}
}
