// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Security.Claims;
using System.Text.Json;
using Merlin.Domain;
using Merlin.Routes;
using Microsoft.AspNetCore.Http;
using Wrap;
using Wrap.Testing;
using static Merlin.Extensions.ReqExtensions_Tests.Helpers;

namespace Merlin.Extensions.ReqExtensions_Tests;

public class Claim_Tests
{
	private const string MissingMessage = "Claim {Name} is missing.";

	private const string NotAuthenticatedMessage = "Claim {Name} is missing because the user is not authenticated.";

	private const string InvalidMessage = "Claim {Name} is not a valid {Type}.";

	public class Valid
	{
		[Fact]
		public void Returns_Parsed_Int()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReqWithClaims(new Claim("tenant", $"{value}"));

			// Act
			var result = req.Claim<int>("tenant");

			// Assert
			result.AssertOk(value);
		}

		[Fact]
		public void Returns_String()
		{
			// Arrange
			var value = Rnd.Str;
			var req = NewReqWithClaims(new Claim(ClaimTypes.Name, value));

			// Act
			var result = req.Claim<string>(ClaimTypes.Name);

			// Assert
			result.AssertOk(value);
		}

		[Fact]
		public void Returns_Parsed_Guid()
		{
			// Arrange
			var value = Guid.NewGuid();
			var req = NewReqWithClaims(new Claim("sub", value.ToString()));

			// Act
			var result = req.Claim<Guid>("sub");

			// Assert
			result.AssertOk(value);
		}

		[Fact]
		public void Ignores_Type_Case()
		{
			// Arrange
			// ClaimsIdentity.FindFirst compares claim types ignoring case
			var value = Rnd.Int;
			var req = NewReqWithClaims(new Claim("tenant", $"{value}"));

			// Act
			var result = req.Claim<int>("TENANT");

			// Assert
			result.AssertOk(value);
		}

		[Fact]
		public void Repeated_Claim_Uses_First_Value()
		{
			// Arrange
			var req = NewReqWithClaims(new Claim(ClaimTypes.Role, "admin"), new Claim(ClaimTypes.Role, "editor"));

			// Act
			var result = req.Claim<string>(ClaimTypes.Role);

			// Assert
			result.AssertOk("admin");
		}

		[Fact]
		public void Reads_Every_Identity()
		{
			// Arrange
			var value = Rnd.Int;
			var user = new ClaimsPrincipal([
				new ClaimsIdentity([new Claim("other", Rnd.Str)], "First"),
				new ClaimsIdentity([new Claim("tenant", $"{value}")], "Second")
			]);
			var req = NewReqWithClaims() with { User = user };

			// Act
			var result = req.Claim<int>("tenant");

			// Assert
			result.AssertOk(value);
		}

		[Fact]
		public void Reads_Unauthenticated_Identity()
		{
			// Arrange
			// an identity with no authentication type is not authenticated: deciding who is belongs to a hook
			var value = Rnd.Int;
			var identity = new ClaimsIdentity([new Claim("tenant", $"{value}")]);
			Assert.False(identity.IsAuthenticated);
			var req = NewReqWithClaims() with { User = new(identity) };

			// Act
			var result = req.Claim<int>("tenant");

			// Assert
			result.AssertOk(value);
		}

		[Fact]
		public void Reads_User_Set_With_With()
		{
			// Arrange
			// a hook's user is held by the Req, not written to the HttpContext (#104)
			var value = Rnd.Int;
			var req = NewReqWithClaims(new Claim("tenant", $"{Rnd.Int}")) with
			{
				User = new(new ClaimsIdentity([new Claim("tenant", $"{value}")], "Hook"))
			};

			// Act
			var result = req.Claim<int>("tenant");

			// Assert
			result.AssertOk(value);
		}
	}

	[Collection(nameof(DisplayCultureCollection))]
	public class Culture
	{
		[Fact]
		public void Number_Ignores_Current_And_Default_Culture()
		{
			// Arrange
			var req = NewReqWithClaims(new Claim("limit", "1.5"));
			using var current = TestCulture.SetCurrent("de-DE");
			using var @default = TestCulture.SetDisplay("de-DE");
			// de-DE reads "." as a group separator
			Assert.Equal(15m, decimal.Parse("1.5", F.DisplayCulture));

			// Act
			var result = req.Claim<decimal>("limit");

			// Assert
			result.AssertOk(1.5m);
		}
	}

	public class Missing_When_Authenticated
	{
		[Fact]
		public void Returns_Failure()
		{
			// Arrange
			var name = Rnd.Str;
			var req = NewReqWithClaims(new Claim("other", $"{Rnd.Int}"));

			// Act
			var result = req.Claim<int>(name);

			// Assert
			result.AssertFailure(MissingMessage, name);
		}

		[Fact]
		public void Failure_Has_Context()
		{
			// Arrange
			var req = NewReqWithClaims();

			// Act
			var result = req.Claim<int>(Rnd.Str);

			// Assert
			Assert.Equal(ContextOf("ClaimIsMissingUnexpected"), result.AssertFailure().Context);
		}

		[Fact]
		public void Failure_Has_Kind_Unexpected()
		{
			// Arrange
			// the user is signed in, so the app's sign-in and the handler disagree about which claims there are
			var req = NewReqWithClaims();

			// Act
			var result = req.Claim<int>(Rnd.Str);

			// Assert
			Assert.Equal(HttpKind.InternalServerError, result.AssertFailure().Kind);
		}

		[Fact]
		public void Authenticated_Identity_After_The_First_Has_Kind_Unexpected()
		{
			// Arrange
			// User.Identity is only the first identity, but every identity is searched for the claim
			var user = new ClaimsPrincipal([
				new ClaimsIdentity(),
				new ClaimsIdentity([new Claim("other", Rnd.Str)], "Cookies")
			]);
			var req = NewReqWithClaims() with { User = user };

			// Act
			var result = req.Claim<int>("tenant");

			// Assert
			Assert.Equal(HttpKind.InternalServerError, result.AssertFailure().Kind);
		}
	}

	public class Missing_When_Not_Authenticated
	{
		private static Req NewReq(ClaimsPrincipal user)
		{
			var http = new DefaultHttpContext { User = user };
			return new(http, null!, new Router(), RouteValuesDictionary.Empty, new JsonSerializerOptions());
		}

		public static TheoryData<ClaimsPrincipal> Users =>
			new()
			{
				// with no user set, HttpContext.User is a principal with one empty identity that isn't authenticated
				new DefaultHttpContext().User,
				// no identities, so User.Identity is null
				new ClaimsPrincipal(),
				// claims, but no authentication type
				new ClaimsPrincipal(new ClaimsIdentity([new Claim("other", "x")]))
			};

		[Theory]
		[MemberData(nameof(Users))]
		public void Returns_Failure(ClaimsPrincipal user)
		{
			// Arrange
			var name = Rnd.Str;
			var req = NewReq(user);

			// Act
			var result = req.Claim<int>(name);

			// Assert
			result.AssertFailure(NotAuthenticatedMessage, name);
		}

		[Fact]
		public void Failure_Has_Context()
		{
			// Arrange
			var req = NewReq(new DefaultHttpContext().User);

			// Act
			var result = req.Claim<int>(Rnd.Str);

			// Assert
			Assert.Equal(ContextOf("ClaimIsMissingUnauthenticated"), result.AssertFailure().Context);
		}

		[Theory]
		[MemberData(nameof(Users))]
		public void Failure_Has_Kind_Unauthenticated(ClaimsPrincipal user)
		{
			// Arrange
			var req = NewReq(user);

			// Act
			var result = req.Claim<int>(Rnd.Str);

			// Assert
			Assert.Equal(HttpKind.Unauthorised, result.AssertFailure().Kind);
		}
	}

	public class Invalid
	{
		[Theory]
		[InlineData("abc")]
		[InlineData("")]
		[InlineData("1.5")]
		public void Unparseable_Value_Returns_Failure(string value)
		{
			// Arrange
			var req = NewReqWithClaims(new Claim("tenant", value));

			// Act
			var result = req.Claim<int>("tenant");

			// Assert
			result.AssertFailure(InvalidMessage, "tenant", typeof(int));
		}

		[Fact]
		public void Repeated_Claim_Parses_Only_First_Value()
		{
			// Arrange
			var req = NewReqWithClaims(new Claim("tenant", "abc"), new Claim("tenant", $"{Rnd.Int}"));

			// Act
			var result = req.Claim<int>("tenant");

			// Assert
			result.AssertFailure(InvalidMessage, "tenant", typeof(int));
		}

		[Fact]
		public void Failure_Has_Context()
		{
			// Arrange
			var req = NewReqWithClaims(new Claim("tenant", "abc"));

			// Act
			var result = req.Claim<int>("tenant");

			// Assert
			Assert.Equal(ContextOf("ClaimIsIncorrectType"), result.AssertFailure().Context);
		}

		[Fact]
		public void Failure_Has_Kind_Unexpected()
		{
			// Arrange
			// the claim comes from the app's own sign-in, so a value that isn't a T is a programming error
			var req = NewReqWithClaims(new Claim("tenant", "abc"));

			// Act
			var result = req.Claim<int>("tenant");

			// Assert
			Assert.Equal(HttpKind.InternalServerError, result.AssertFailure().Kind);
		}
	}
}
