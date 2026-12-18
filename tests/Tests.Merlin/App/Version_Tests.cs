// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.App_Tests;

public class Version_Tests
{
	[Fact]
	public void Returns_Version_File_Without_Commit()
	{
		// Arrange
		var expected = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Version")).Trim();

		// Act
		var result = App.Version;

		// Assert
		Assert.Equal(expected, result);
	}
}
