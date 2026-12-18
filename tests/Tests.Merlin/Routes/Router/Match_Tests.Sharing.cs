// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Routes.Matching;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin.Routes.Router_Tests;

public partial class Match_Tests
{
	/// <summary>
	/// A route that captures nothing has one match, built when the router is locked, so matching it allocates nothing (issue #48).
	/// </summary>
	public class Sharing
	{
		[Fact]
		public void Route_Without_Values_Returns_The_Same_Match()
		{
			// Arrange
			var router = new Router();
			router.Map("/posts").Get(NewHandler());
			router.Lock(Sp, new ServiceCollection());

			// Act
			var first = router.Match(Method.Get, "/posts");
			var second = router.Match(Method.Get, "/POSTS/");

			// Assert
			Assert.IsType<Matched>(first);
			Assert.Same(first, second);
		}

		[Fact]
		public void Route_With_Values_Returns_Its_Own_Match()
		{
			// Arrange
			var router = new Router();
			router.Map("/posts/{id:int}").Get(NewHandler());
			router.Map("/files/{path:*}").Get(NewHandler());
			router.Lock(Sp, new ServiceCollection());

			// Act
			var one = router.Match(Method.Get, "/posts/1");
			var two = router.Match(Method.Get, "/posts/2");
			var a = router.Match(Method.Get, "/files/a");
			var b = router.Match(Method.Get, "/files/b");

			// Assert
			Assert.Equal(1, Assert.IsType<Matched>(one).Values["id"]);
			Assert.Equal(2, Assert.IsType<Matched>(two).Values["id"]);
			Assert.Equal("a", Assert.IsType<Matched>(a).Values["path"]);
			Assert.Equal("b", Assert.IsType<Matched>(b).Values["path"]);
		}
	}
}
