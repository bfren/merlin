// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

namespace Merlin.App_Tests.Running_Tests;

public class Address_Tests
{
	[Fact]
	public async Task Port_Is_Zero_Returns_The_Port_In_Use()
	{
		// Arrange
		var app = TestApp.Create("http://127.0.0.1:0");

		// Act
		await using var running = await app.StartAsync();

		// Assert
		Assert.Equal("127.0.0.1", running.Address.Host);
		Assert.NotEqual(0, running.Address.Port);
	}

	[Fact]
	public async Task Several_Addresses_Returns_The_First()
	{
		// Arrange
		var app = TestApp.Create("http://127.0.0.1:0;http://[::1]:0");

		// Act
		await using var running = await app.StartAsync();

		// Assert
		Assert.Equal("127.0.0.1", running.Address.Host);
	}
}
