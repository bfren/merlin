// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.Plume.Generators.TemplatePath_Tests;

public class Resolve_Tests
{
	[Theory]
	[InlineData("/app/Views/Views.cs", "index.plume", "/app/Views/index.plume")]
	[InlineData("/app/Views/Views.cs", "index", "/app/Views/index.plume")]
	[InlineData("/app/Views/Views.cs", "index.PLUME", "/app/Views/index.PLUME")]
	[InlineData("/app/Views/Views.cs", "blog.post", "/app/Views/blog.post.plume")]
	[InlineData("/app/Views/Views.cs", "Blog/post", "/app/Views/Blog/post.plume")]
	[InlineData("/app/Views/Views.cs", "./post", "/app/Views/post.plume")]
	[InlineData("/app/Views/Views.cs", "../Shared/layout", "/app/Shared/layout.plume")]
	[InlineData("Q:\\app\\Views\\Views.cs", "Blog\\post", "Q:/app/Views/Blog/post.plume")]
	[InlineData("Views.cs", "index", "index.plume")]
	public void Is_Relative_To_The_Folder_Of_The_Method(string declaredIn, string file, string expected)
	{
		// Arrange

		// Act
		var result = TemplatePath.Resolve(declaredIn, file);

		// Assert
		Assert.Equal(expected, result);
	}
}
