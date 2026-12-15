// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Domain;
using Merlin.Routes;
using Merlin.Routes.Matching;
using Microsoft.Extensions.DependencyInjection;
using Wrap.Testing;
using static Merlin.Extensions.ReqExtensions_Tests.Helpers;

namespace Merlin.Extensions.ReqExtensions_Tests;

public class RouteOrNone_Tests
{
	private const string Message = "Route value {Name} is not a {Type}.";

	public class Present
	{
		[Fact]
		public void Returns_Some_Int()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReq(RouteValuesDictionary.Empty.Add("id", value));

			// Act
			var result = req.RouteOrNone<int>("id");

			// Assert
			Assert.Equal(value, result.AssertOk().AssertSome());
		}

		[Fact]
		public void Returns_Some_String()
		{
			// Arrange
			var value = Rnd.Str;
			var req = NewReq(RouteValuesDictionary.Empty.Add("slug", value));

			// Act
			var result = req.RouteOrNone<string>("slug");

			// Assert
			Assert.Equal(value, result.AssertOk().AssertSome());
		}

		[Fact]
		public void Ignores_Name_Case()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReq(RouteValuesDictionary.Empty.Add("id", value));

			// Act
			var result = req.RouteOrNone<int>("ID");

			// Assert
			Assert.Equal(value, result.AssertOk().AssertSome());
		}
	}

	public class Missing
	{
		[Fact]
		public void Returns_None()
		{
			// Arrange
			var req = NewReq();

			// Act
			var result = req.RouteOrNone<int>(Rnd.Str);

			// Assert
			result.AssertOk().AssertNone();
		}

		[Fact]
		public void Returns_None_When_Other_Values_Are_Present()
		{
			// Arrange
			var req = NewReq(RouteValuesDictionary.Empty.Add("year", Rnd.Int));

			// Act
			var result = req.RouteOrNone<int>("page");

			// Assert
			result.AssertOk().AssertNone();
		}
	}

	public class Wrong_Type
	{
		[Fact]
		public void Returns_Failure()
		{
			// Arrange
			var req = NewReq(RouteValuesDictionary.Empty.Add("id", Rnd.Int));

			// Act
			var result = req.RouteOrNone<long>("id");

			// Assert
			result.AssertFailure(Message, "id", typeof(long));
		}

		[Fact]
		public void Does_Not_Convert_To_String()
		{
			// Arrange
			var req = NewReq(RouteValuesDictionary.Empty.Add("id", Rnd.Int));

			// Act
			var result = req.RouteOrNone<string>("id");

			// Assert
			result.AssertFailure(Message, "id", typeof(string));
		}

		[Fact]
		public void Failure_Has_Context()
		{
			// Arrange
			var req = NewReq(RouteValuesDictionary.Empty.Add("id", Rnd.Int));

			// Act
			var result = req.RouteOrNone<long>("id");

			// Assert
			Assert.Equal(ContextOf("RouteValueIsIncorrectType"), result.AssertFailure().Context);
		}

		[Fact]
		public void Has_Kind_Unexpected()
		{
			// Arrange
			var req = NewReq(RouteValuesDictionary.Empty.Add("id", Rnd.Int));

			// Act
			var result = req.RouteOrNone<long>("id");

			// Assert
			// the handler and its template disagree: a programming error, so a 500
			Assert.Equal(HttpKind.InternalServerError, result.AssertFailure().Kind);
		}
	}

	public class With_Optional_Route
	{
		private static Req MatchReq(string path)
		{
			var router = new Router();
			router.Map("/posts/{id:int?}").Get(Substitute.For<HandlerAsync>());
			router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());
			return NewReq(Assert.IsType<Matched>(router.Match(Method.Get, path)).Values);
		}

		[Fact]
		public void Path_Without_Segment_Returns_None()
		{
			// Arrange
			var req = MatchReq("/posts");

			// Act
			var result = req.RouteOrNone<int>("id");

			// Assert
			result.AssertOk().AssertNone();
		}

		[Fact]
		public void Path_With_Segment_Returns_Some()
		{
			// Arrange
			var id = Rnd.Int;
			var req = MatchReq($"/posts/{id}");

			// Act
			var result = req.RouteOrNone<int>("id");

			// Assert
			Assert.Equal(id, result.AssertOk().AssertSome());
		}
	}
}
