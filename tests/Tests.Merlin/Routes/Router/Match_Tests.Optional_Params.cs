// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Routes.Matching;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin.Routes.Router_Tests;

public partial class Match_Tests
{
	public class Optional_Params
	{
		[Theory]
		[InlineData("/posts")]
		[InlineData("/posts/")]
		[InlineData("/POSTS")]
		public void Matches_Without_Segment_And_Captures_Nothing(string path)
		{
			// Arrange
			var router = new Router();
			var handler = NewHandler();
			router.Map("/posts/{id:int?}").Get(handler);

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, path);

			// Assert
			var matched = Assert.IsType<Matched>(result);
			Assert.Same(handler, matched.Handler.Value);
			Assert.Empty(matched.Values);
		}

		[Fact]
		public void Matches_With_Segment_And_Captures_Typed_Value()
		{
			// Arrange
			var router = new Router();
			var handler = NewHandler();
			var id = Rnd.Int;
			router.Map("/posts/{id:int?}").Get(handler);

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, $"/posts/{id}");

			// Assert
			var matched = Assert.IsType<Matched>(result);
			Assert.Same(handler, matched.Handler.Value);
			Assert.Equal(id, Assert.IsType<int>(matched.Values["id"]));
		}

		[Fact]
		public void Value_That_Does_Not_Parse_Is_Not_Found()
		{
			// Arrange
			var router = new Router();
			router.Map("/posts/{id:int?}").Get(NewHandler());

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, "/posts/abc");

			// Assert
			Assert.IsType<NotFound>(result);
		}

		[Fact]
		public void Extra_Segment_Is_Not_Found()
		{
			// Arrange
			var router = new Router();
			router.Map("/posts/{id:int?}").Get(NewHandler());

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, "/posts/42/comments");

			// Assert
			Assert.IsType<NotFound>(result);
		}

		[Fact]
		public void Optional_String_Param_Matches_With_And_Without_Segment()
		{
			// Arrange
			var router = new Router();
			var name = Rnd.Str;
			router.Map("/hello/{name:string?}").Get(NewHandler());

			router.Lock(Sp, new ServiceCollection());

			// Act
			var without = router.Match(Method.Get, "/hello");
			var with = router.Match(Method.Get, $"/hello/{name}");

			// Assert
			Assert.Empty(Assert.IsType<Matched>(without).Values);
			Assert.Equal(name, Assert.IsType<Matched>(with).Values["name"]);
		}

		[Fact]
		public void Root_Optional_Param_Matches_Root()
		{
			// Arrange
			var router = new Router();
			var handler = NewHandler();
			router.Map("/{page:int?}").Get(handler);

			router.Lock(Sp, new ServiceCollection());

			// Act
			var root = router.Match(Method.Get, "/");
			var page = router.Match(Method.Get, "/2");

			// Assert
			var rootMatched = Assert.IsType<Matched>(root);
			Assert.Same(handler, rootMatched.Handler.Value);
			Assert.Empty(rootMatched.Values);
			var pageMatched = Assert.IsType<Matched>(page);
			Assert.Same(handler, pageMatched.Handler.Value);
			Assert.Equal(2, pageMatched.Values["page"]);
		}

		[Fact]
		public void Literal_Beats_Optional_Param()
		{
			// Arrange
			var router = new Router();
			var latest = NewHandler();
			var post = NewHandler();
			router.Map("/posts/latest").Get(latest);
			router.Map("/posts/{id:int?}").Get(post);

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, "/posts/latest");

			// Assert
			Assert.Same(latest, Assert.IsType<Matched>(result).Handler.Value);
		}

		[Fact]
		public void Optional_Typed_Param_Beats_String_Sibling()
		{
			// Arrange
			var router = new Router();
			var slug = NewHandler();
			var post = NewHandler();
			router.Map("/posts/{slug}").Get(slug);
			router.Map("/posts/{id:int?}").Get(post);

			router.Lock(Sp, new ServiceCollection());

			// Act
			var number = router.Match(Method.Get, "/posts/42");
			var text = router.Match(Method.Get, "/posts/hello");
			var none = router.Match(Method.Get, "/posts");

			// Assert
			Assert.Same(post, Assert.IsType<Matched>(number).Handler.Value);
			Assert.Same(slug, Assert.IsType<Matched>(text).Handler.Value);
			Assert.Same(post, Assert.IsType<Matched>(none).Handler.Value);
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public void Optional_Param_Shares_Node_With_Required_Param(bool optionalFirst)
		{
			// Arrange
			var router = new Router();
			var post = NewHandler();
			var edit = NewHandler();
			if (optionalFirst)
			{
				router.Map("/posts/{id:int?}").Get(post);
				router.Map("/posts/{id:int}/edit").Get(edit);
			}
			else
			{
				router.Map("/posts/{id:int}/edit").Get(edit);
				router.Map("/posts/{id:int?}").Get(post);
			}

			router.Lock(Sp, new ServiceCollection());

			// Act
			var none = router.Match(Method.Get, "/posts");
			var number = router.Match(Method.Get, "/posts/42");
			var edited = router.Match(Method.Get, "/posts/42/edit");

			// Assert
			Assert.Same(post, Assert.IsType<Matched>(none).Handler.Value);
			Assert.Same(post, Assert.IsType<Matched>(number).Handler.Value);
			Assert.Same(edit, Assert.IsType<Matched>(edited).Handler.Value);
		}

		[Fact]
		public void Optional_Param_After_Another_Param_Matches_Without_Segment()
		{
			// Arrange
			var router = new Router();
			var id = Rnd.Int;
			router.Map("/posts/{id:int}/{page:int?}").Get(NewHandler());

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, $"/posts/{id}");

			// Assert
			var matched = Assert.IsType<Matched>(result);
			Assert.Equal(id, matched.Values["id"]);
			Assert.False(matched.Values.ContainsKey("page"));
		}

		[Fact]
		public void Optional_Param_Sits_Beside_Catch_All()
		{
			// Arrange
			var router = new Router();
			var file = NewHandler();
			var path = NewHandler();
			router.Map("/files/{id:int?}").Get(file);
			router.Map("/files/{path:*}").Get(path);

			router.Lock(Sp, new ServiceCollection());

			// Act
			var none = router.Match(Method.Get, "/files");
			var number = router.Match(Method.Get, "/files/42");
			var text = router.Match(Method.Get, "/files/docs/a.txt");

			// Assert
			Assert.Same(file, Assert.IsType<Matched>(none).Handler.Value);
			Assert.Same(file, Assert.IsType<Matched>(number).Handler.Value);
			Assert.Same(path, Assert.IsType<Matched>(text).Handler.Value);
		}

		[Theory]
		[InlineData("/posts")]
		[InlineData("/posts/42")]
		public void Head_Falls_Back_To_Get(string path)
		{
			// Arrange
			var router = new Router();
			var handler = NewHandler();
			router.Map("/posts/{id:int?}").Get(handler);

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Head, path);

			// Assert
			Assert.Same(handler, Assert.IsType<Matched>(result).Handler.Value);
		}

		[Theory]
		[InlineData("/posts")]
		[InlineData("/posts/42")]
		public void Other_Method_Is_Not_Allowed(string path)
		{
			// Arrange
			var router = new Router();
			router.Map("/posts/{id:int?}").Get(NewHandler());

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Post, path);

			// Assert
			var notAllowed = Assert.IsType<MethodNotAllowed>(result);
			Assert.Equal([Method.Get, Method.Head], notAllowed.Allowed.Order());
		}
	}
}
