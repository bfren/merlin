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

public class ClaimOrNone_Tests
{
	private const string InvalidMessage = "Claim {Name} is not a valid {Type}.";

	public class Present
	{
		[Fact]
		public void Returns_Some_Parsed_Value()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReqWithClaims(new Claim("tenant", $"{value}"));

			// Act
			var result = req.ClaimOrNone<int>("tenant");

			// Assert
			Assert.Equal(value, result.AssertOk().AssertSome());
		}

		[Fact]
		public void Returns_Some_String()
		{
			// Arrange
			var value = Rnd.Str;
			var req = NewReqWithClaims(new Claim(ClaimTypes.Name, value));

			// Act
			var result = req.ClaimOrNone<string>(ClaimTypes.Name);

			// Assert
			Assert.Equal(value, result.AssertOk().AssertSome());
		}

		[Fact]
		public void Ignores_Type_Case()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReqWithClaims(new Claim("TENANT", $"{value}"));

			// Act
			var result = req.ClaimOrNone<int>("tenant");

			// Assert
			Assert.Equal(value, result.AssertOk().AssertSome());
		}

		[Fact]
		public void Repeated_Claim_Uses_First_Value()
		{
			// Arrange
			var req = NewReqWithClaims(new Claim(ClaimTypes.Role, "admin"), new Claim(ClaimTypes.Role, "editor"));

			// Act
			var result = req.ClaimOrNone<string>(ClaimTypes.Role);

			// Assert
			Assert.Equal("admin", result.AssertOk().AssertSome());
		}

		[Fact]
		public void Reads_Unauthenticated_Identity()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReqWithClaims() with { User = new(new ClaimsIdentity([new Claim("tenant", $"{value}")])) };

			// Act
			var result = req.ClaimOrNone<int>("tenant");

			// Assert
			Assert.Equal(value, result.AssertOk().AssertSome());
		}

		[Fact]
		public void Reads_User_Set_With_With()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReqWithClaims(new Claim("tenant", $"{Rnd.Int}")) with
			{
				User = new(new ClaimsIdentity([new Claim("tenant", $"{value}")], "Hook"))
			};

			// Act
			var result = req.ClaimOrNone<int>("tenant");

			// Assert
			Assert.Equal(value, result.AssertOk().AssertSome());
		}
	}

	public class Missing
	{
		[Fact]
		public void Authenticated_Returns_None()
		{
			// Arrange
			// a missing claim is only a failure when it is required: Claim<T> decides between 401 and 500
			var req = NewReqWithClaims(new Claim("other", $"{Rnd.Int}"));

			// Act
			var result = req.ClaimOrNone<int>("tenant");

			// Assert
			result.AssertOk().AssertNone();
		}

		[Fact]
		public void Not_Authenticated_Returns_None()
		{
			// Arrange
			var req = new Req(new DefaultHttpContext(), null!, new Router(), RouteValuesDictionary.Empty, new JsonSerializerOptions());

			// Act
			var result = req.ClaimOrNone<string>(Rnd.Str);

			// Assert
			result.AssertOk().AssertNone();
		}
	}

	public class Invalid
	{
		[Theory]
		[InlineData("abc")]
		[InlineData("")]
		public void Unparseable_Value_Returns_Failure(string value)
		{
			// Arrange
			var req = NewReqWithClaims(new Claim("tenant", value));

			// Act
			var result = req.ClaimOrNone<int>("tenant");

			// Assert
			result.AssertFailure(InvalidMessage, "tenant", typeof(int));
		}

		[Fact]
		public void Repeated_Claim_Parses_Only_First_Value()
		{
			// Arrange
			var req = NewReqWithClaims(new Claim("tenant", "abc"), new Claim("tenant", $"{Rnd.Int}"));

			// Act
			var result = req.ClaimOrNone<int>("tenant");

			// Assert
			result.AssertFailure(InvalidMessage, "tenant", typeof(int));
		}

		[Fact]
		public void Failure_Has_Kind_Unexpected()
		{
			// Arrange
			var req = NewReqWithClaims(new Claim("tenant", "abc"));

			// Act
			var result = req.ClaimOrNone<int>("tenant");

			// Assert
			Assert.Equal(FailureKind.Unexpected, result.AssertFailure().Kind);
		}
	}
}
