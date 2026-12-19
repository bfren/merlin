// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Routes.Matching;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin.Routes.Router_Tests;

public partial class Match_Tests
{
	public class Precedence
	{
		[Fact]
		public void Literal_Beats_Param()
		{
			// Arrange
			var router = new Router();
			var literal = NewHandler();
			var param = NewHandler();
			router.Map("/posts/{slug}").Get(param);
			router.Map("/posts/latest").Get(literal);

			router.Lock(Sp, new ServiceCollection());

			// Act
			var latest = router.Match(Method.Get, "/posts/latest");
			var other = router.Match(Method.Get, "/posts/other");

			// Assert
			Assert.Same(literal, Assert.IsType<Matched>(latest).Handler.Value);
			Assert.Same(param, Assert.IsType<Matched>(other).Handler.Value);
		}

		[Fact]
		public void Typed_Param_Beats_String_Param()
		{
			// Arrange
			var router = new Router();
			var typed = NewHandler();
			var untyped = NewHandler();
			router.Map("/posts/{slug}").Get(untyped);
			router.Map("/posts/{id:int}").Get(typed);

			router.Lock(Sp, new ServiceCollection());

			// Act
			var number = router.Match(Method.Get, "/posts/42");
			var text = router.Match(Method.Get, "/posts/hello");

			// Assert
			var n = Assert.IsType<Matched>(number);
			Assert.Same(typed, n.Handler.Value);
			Assert.Equal(42, n.Values["id"]);
			var t = Assert.IsType<Matched>(text);
			Assert.Same(untyped, t.Handler.Value);
			Assert.Equal("hello", t.Values["slug"]);
		}

		[Fact]
		public void Literal_And_Param_Beat_Catch_All()
		{
			// Arrange
			var router = new Router();
			var literal = NewHandler();
			var param = NewHandler();
			var catchAll = NewHandler();
			router.Map("/files/{path:*}").Get(catchAll);
			router.Map("/files/readme").Get(literal);
			router.Map("/files/{id:int}").Get(param);

			router.Lock(Sp, new ServiceCollection());

			// Act
			var readme = router.Match(Method.Get, "/files/readme");
			var number = router.Match(Method.Get, "/files/42");
			var other = router.Match(Method.Get, "/files/other");

			// Assert
			Assert.Same(literal, Assert.IsType<Matched>(readme).Handler.Value);
			Assert.Same(param, Assert.IsType<Matched>(number).Handler.Value);
			Assert.Same(catchAll, Assert.IsType<Matched>(other).Handler.Value);
		}

		[Fact]
		public void Backtracks_When_Literal_Branch_Dead_Ends()
		{
			// Arrange
			var router = new Router();
			var literal = NewHandler();
			var param = NewHandler();
			router.Map("/a/latest/x").Get(literal);
			router.Map("/a/{slug}/y").Get(param);

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, "/a/latest/y");

			// Assert
			var matched = Assert.IsType<Matched>(result);
			Assert.Same(param, matched.Handler.Value);
			Assert.Equal("latest", matched.Values["slug"]);
		}

		[Fact]
		public void Backtracks_To_Catch_All_When_Param_Branch_Dead_Ends()
		{
			// Arrange
			var router = new Router();
			var catchAll = NewHandler();
			router.Map("/files/{id:int}/info").Get(NewHandler());
			router.Map("/files/{path:*}").Get(catchAll);

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, "/files/42/download");

			// Assert
			var matched = Assert.IsType<Matched>(result);
			Assert.Same(catchAll, matched.Handler.Value);
			Assert.Equal("42/download", matched.Values["path"]);
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public void Equal_Priority_Tie_Goes_To_Param_Added_First(bool shortFirst)
		{
			// Arrange
			var router = new Router();
			router.Types.Add<short>("short", priority: 10);   // same priority as int, and "42" parses as both
			var shortHandler = NewHandler();
			var intHandler = NewHandler();
			if (shortFirst)
			{
				router.Map("/x/{s:short}").Get(shortHandler);
				router.Map("/x/{i:int}").Get(intHandler);
			}
			else
			{
				router.Map("/x/{i:int}").Get(intHandler);
				router.Map("/x/{s:short}").Get(shortHandler);
			}

			router.Lock(Sp, new ServiceCollection());

			// Act
			var result = router.Match(Method.Get, "/x/42");

			// Assert
			var matched = Assert.IsType<Matched>(result);
			Assert.Same(shortFirst ? shortHandler : intHandler, matched.Handler.Value);
		}

		// sibling types that accept the same value are allowed, not a conflict: the priority decides
		[Fact]
		public void Int_Beats_Long_And_Long_Gets_Values_Too_Big_For_Int()
		{
			// Arrange
			var router = new Router();
			var longHandler = NewHandler();
			var intHandler = NewHandler();
			router.Map("/x/{l:long}").Get(longHandler);
			router.Map("/x/{i:int}").Get(intHandler);

			router.Lock(Sp, new ServiceCollection());

			// Act
			var small = router.Match(Method.Get, "/x/42");
			var big = router.Match(Method.Get, "/x/3000000000");

			// Assert
			var s = Assert.IsType<Matched>(small);
			Assert.Same(intHandler, s.Handler.Value);
			Assert.Equal(42, s.Values["i"]);
			var b = Assert.IsType<Matched>(big);
			Assert.Same(longHandler, b.Handler.Value);
			Assert.Equal(3_000_000_000L, b.Values["l"]);
		}

		[Fact]
		public void Long_Beats_Decimal_And_Decimal_Gets_Fractions()
		{
			// Arrange
			var router = new Router();
			var decimalHandler = NewHandler();
			var longHandler = NewHandler();
			router.Map("/x/{m:decimal}").Get(decimalHandler);
			router.Map("/x/{l:long}").Get(longHandler);

			router.Lock(Sp, new ServiceCollection());

			// Act
			var whole = router.Match(Method.Get, "/x/42");
			var fraction = router.Match(Method.Get, "/x/1.5");

			// Assert
			var w = Assert.IsType<Matched>(whole);
			Assert.Same(longHandler, w.Handler.Value);
			Assert.Equal(42L, w.Values["l"]);
			var f = Assert.IsType<Matched>(fraction);
			Assert.Same(decimalHandler, f.Handler.Value);
			Assert.Equal(1.5m, f.Values["m"]);
		}

		[Theory]
		[InlineData("1e30", 1e30)]   // too big for decimal
		[InlineData("79228162514264337593543950336", 79228162514264337593543950336d)]   // decimal.MaxValue + 1
		public void Decimal_Beats_Double_And_Double_Gets_Values_Too_Big_For_Decimal(
			string segment, double expected)
		{
			// Arrange
			var router = new Router();
			var doubleHandler = NewHandler();
			var decimalHandler = NewHandler();
			router.Map("/x/{d:double}").Get(doubleHandler);
			router.Map("/x/{m:decimal}").Get(decimalHandler);

			router.Lock(Sp, new ServiceCollection());

			// Act
			var fraction = router.Match(Method.Get, "/x/1.5");
			var exponent = router.Match(Method.Get, "/x/1e5");
			var other = router.Match(Method.Get, $"/x/{segment}");

			// Assert
			var f = Assert.IsType<Matched>(fraction);
			Assert.Same(decimalHandler, f.Handler.Value);
			Assert.Equal(1.5m, f.Values["m"]);
			var e = Assert.IsType<Matched>(exponent);
			Assert.Same(decimalHandler, e.Handler.Value);
			Assert.Equal(100_000m, e.Values["m"]);
			var o = Assert.IsType<Matched>(other);
			Assert.Same(doubleHandler, o.Handler.Value);
			Assert.Equal(expected, o.Values["d"]);
		}

		[Theory]
		[InlineData("int")]
		[InlineData("long")]
		[InlineData("decimal")]
		[InlineData("double")]
		public void Numbers_Beat_Bool_And_Bool_Gets_Words(string number)
		{
			// Arrange
			// "1" parses as a bool too, so bool is tried after every number type, even when it was added first (#128)
			var router = new Router();
			var boolHandler = NewHandler();
			var numberHandler = NewHandler();
			router.Map("/x/{b:bool}").Get(boolHandler);
			router.Map($"/x/{{n:{number}}}").Get(numberHandler);

			router.Lock(Sp, new ServiceCollection());

			// Act
			var one = router.Match(Method.Get, "/x/1");
			var on = router.Match(Method.Get, "/x/on");

			// Assert
			Assert.Same(numberHandler, Assert.IsType<Matched>(one).Handler.Value);
			var o = Assert.IsType<Matched>(on);
			Assert.Same(boolHandler, o.Handler.Value);
			Assert.Equal(true, o.Values["b"]);
		}

		[Theory]
		[InlineData(true)]
		[InlineData(false)]
		public void Custom_Type_With_Default_Priority_Beats_Bool(bool boolFirst)
		{
			// Arrange
			// an ID type must get 1 and 0, which bool also reads, whichever route is added first (#128)
			var router = new Router();
			router.Types.Add<short>("postid");
			var boolHandler = NewHandler();
			var idHandler = NewHandler();
			if (boolFirst)
			{
				router.Map("/x/{b:bool}").Get(boolHandler);
				router.Map("/x/{id:postid}").Get(idHandler);
			}
			else
			{
				router.Map("/x/{id:postid}").Get(idHandler);
				router.Map("/x/{b:bool}").Get(boolHandler);
			}

			router.Lock(Sp, new ServiceCollection());

			// Act
			var one = router.Match(Method.Get, "/x/1");
			var on = router.Match(Method.Get, "/x/on");

			// Assert
			Assert.Same(idHandler, Assert.IsType<Matched>(one).Handler.Value);
			Assert.Same(boolHandler, Assert.IsType<Matched>(on).Handler.Value);
		}

		[Fact]
		public void Does_Not_Depend_On_Registration_Order()
		{
			// Arrange
			var first = new Router();
			var second = new Router();
			var literalA = NewHandler();
			var paramA = NewHandler();
			var literalB = NewHandler();
			var paramB = NewHandler();
			first.Map("/posts/latest").Get(literalA);
			first.Map("/posts/{slug}").Get(paramA);
			second.Map("/posts/{slug}").Get(paramB);
			second.Map("/posts/latest").Get(literalB);

			first.Lock(Sp, new ServiceCollection());
			second.Lock(Sp, new ServiceCollection());

			// Act
			var a = first.Match(Method.Get, "/posts/latest");
			var b = second.Match(Method.Get, "/posts/latest");

			// Assert
			Assert.Same(literalA, Assert.IsType<Matched>(a).Handler.Value);
			Assert.Same(literalB, Assert.IsType<Matched>(b).Handler.Value);
		}
	}
}
