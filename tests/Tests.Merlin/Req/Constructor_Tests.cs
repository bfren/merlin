// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json;
using Merlin.Domain;
using Merlin.Routes;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Merlin.Req_Tests;

public class Constructor_Tests
{
	[Fact]
	public void Sets_Properties()
	{
		// Arrange
		var logger = Substitute.For<ILogger>();
		var router = new Router();
		var values = RouteValuesDictionary.Empty.Add("id", Rnd.Int);
		var json = new JsonSerializerOptions();

		// Act
		var result = new Req(new DefaultHttpContext(), logger, router, values, json);

		// Assert
		Assert.Same(logger, result.Logger);
		Assert.Same(router, result.Router);
		Assert.Same(values, result.RouteValues);
		Assert.Same(json, result.JsonOptions);
	}
}
