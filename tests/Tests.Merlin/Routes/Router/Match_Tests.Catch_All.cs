// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Routes.Matching;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin.Routes.Router_Tests;

public partial class Match_Tests
{
	public class Catch_All
	{
		[Fact]
		public void Captures_Rest_Of_Path()
		{
			// Arrange
			var router = new Router();
			var handler = NewHandler();
			router.Map("/files/{path:*}").Get(handler);

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, "/files/docs/2026/report.pdf");

			// Assert
			var matched = Assert.IsType<Matched>(result);
			Assert.Same(handler, matched.Handler.Value);
			Assert.Equal("docs/2026/report.pdf", matched.Values["path"]);
		}

		[Fact]
		public void Captures_Single_Segment()
		{
			// Arrange
			var router = new Router();
			router.Map("/files/{path:*}").Get(NewHandler());

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, "/files/readme.txt");

			// Assert
			var matched = Assert.IsType<Matched>(result);
			Assert.Equal("readme.txt", matched.Values["path"]);
		}

		[Theory]
		[InlineData("/files/docs//2026/report.pdf")]
		[InlineData("/files//docs/2026//report.pdf")]
		[InlineData("//files/docs/2026/report.pdf//")]
		[InlineData("/files/docs///2026/report.pdf/")]
		public void Drops_Empty_Segments_From_Value(string path)
		{
			// Arrange
			var router = new Router();
			router.Map("/files/{path:*}").Get(NewHandler());

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, path);

			// Assert
			var matched = Assert.IsType<Matched>(result);
			Assert.Equal("docs/2026/report.pdf", matched.Values["path"]);
		}

		[Theory]
		[InlineData("/files/")]
		[InlineData("/files//")]
		public void Empty_Segments_Are_Not_A_Segment(string path)
		{
			// Arrange
			var router = new Router();
			router.Map("/files/{path:*}").Get(NewHandler());

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, path);

			// Assert
			Assert.IsType<NotFound>(result);
		}

		// decoding it would turn ..%2F..%2Fsecret into ../../secret, which gets past Kestrel's own handling of ..
		[Fact]
		public void Keeps_Encoded_Slash()
		{
			// Arrange
			var router = new Router();
			router.Map("/files/{path:*}").Get(NewHandler());

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, "/files/..%2F..%2Fsecret");

			// Assert
			var matched = Assert.IsType<Matched>(result);
			Assert.Equal("..%2F..%2Fsecret", matched.Values["path"]);
		}

		[Fact]
		public void Requires_At_Least_One_Segment()
		{
			// Arrange
			var router = new Router();
			router.Map("/files/{path:*}").Get(NewHandler());

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, "/files");

			// Assert
			Assert.IsType<NotFound>(result);
		}

		// a site that wants both maps / itself, as in Root_Route_Can_Sit_Beside_Root_Catch_All
		[Theory]
		[InlineData("/")]
		[InlineData("")]
		public void Root_Catch_All_Does_Not_Match_Root(string path)
		{
			// Arrange
			var router = new Router();
			router.Map("/{path:*}").Get(NewHandler());

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, path);

			// Assert
			Assert.IsType<NotFound>(result);
		}

		[Fact]
		public void Root_Catch_All_Matches_Any_Other_Path()
		{
			// Arrange
			var router = new Router();
			var handler = NewHandler();
			var (first, second) = (Rnd.Str, Rnd.Str);
			router.Map("/{path:*}").Get(handler);

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, $"/{first}/{second}");

			// Assert
			var matched = Assert.IsType<Matched>(result);
			Assert.Same(handler, matched.Handler.Value);
			Assert.Equal($"{first}/{second}", matched.Values["path"]);
		}

		[Fact]
		public void Root_Route_Can_Sit_Beside_Root_Catch_All()
		{
			// Arrange
			var router = new Router();
			var root = NewHandler();
			router.Map("/").Get(root);
			router.Map("/{path:*}").Get(NewHandler());

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, "/");

			// Assert
			var matched = Assert.IsType<Matched>(result);
			Assert.Same(root, matched.Handler.Value);
		}
	}
}
