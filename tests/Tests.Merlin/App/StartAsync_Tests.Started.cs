// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Replies;

namespace Merlin.App_Tests;

public partial class StartAsync_Tests
{
	public class Started
	{
		[Fact]
		public async Task Starting_Twice_Throws()
		{
			// Arrange
			await using var host = await TestHost.StartAsync(r => r.Map("/").Get(_ => Reply.Text(Rnd.Str)));

			// Act
			// StartAsync isn't async, so the guard throws before a Task is returned
			var result = Record.Exception(() => { _ = host.App.StartAsync(); });

			// Assert
			var ex = Assert.IsType<InvalidOperationException>(result);
			Assert.Equal("You can only start the application once.", ex.Message);
		}
	}
}
