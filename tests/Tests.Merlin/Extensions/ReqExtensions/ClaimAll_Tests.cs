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

public class ClaimAll_Tests
{
	private const string InvalidMessage = "Claim {Name} is not a valid {Type}.";

	public class Present
	{
		[Fact]
		public void Returns_Single_Parsed_Value()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReqWithClaims(new Claim("tenant", $"{value}"));

			// Act
			var result = req.ClaimAll<int>("tenant");

			// Assert
			Assert.Equal([value], result.AssertOk());
		}

		[Fact]
		public void Returns_Every_Parsed_Value_In_Order()
		{
			// Arrange
			var (v0, v1, v2) = (Rnd.Int, Rnd.Int, Rnd.Int);
			var req = NewReqWithClaims(new Claim("tenant", $"{v0}"), new Claim("tenant", $"{v1}"), new Claim("tenant", $"{v2}"));

			// Act
			var result = req.ClaimAll<int>("tenant");

			// Assert
			Assert.Equal([v0, v1, v2], result.AssertOk());
		}

		[Fact]
		public void Returns_Every_String_In_Order()
		{
			// Arrange
			var (v0, v1) = (Rnd.Str, Rnd.Str);
			var req = NewReqWithClaims(new Claim(ClaimTypes.Role, v0), new Claim(ClaimTypes.Role, v1));

			// Act
			var result = req.ClaimAll<string>(ClaimTypes.Role);

			// Assert
			Assert.Equal([v0, v1], result.AssertOk());
		}

		[Fact]
		public void Keeps_Duplicate_Values()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReqWithClaims(new Claim("tenant", $"{value}"), new Claim("tenant", $"{value}"));

			// Act
			var result = req.ClaimAll<int>("tenant");

			// Assert
			Assert.Equal([value, value], result.AssertOk());
		}

		[Fact]
		public void Keeps_Empty_Strings()
		{
			// Arrange
			// unlike an empty query value, an empty claim is not missing: claims are the app's own data
			var value = Rnd.Str;
			var req = NewReqWithClaims(new Claim("tag", ""), new Claim("tag", value));

			// Act
			var result = req.ClaimAll<string>("tag");

			// Assert
			Assert.Equal(["", value], result.AssertOk());
		}

		[Fact]
		public void Ignores_Type_Case()
		{
			// Arrange
			var (v0, v1) = (Rnd.Int, Rnd.Int);
			var req = NewReqWithClaims(new Claim("TENANT", $"{v0}"), new Claim("tenant", $"{v1}"));

			// Act
			var result = req.ClaimAll<int>("Tenant");

			// Assert
			Assert.Equal([v0, v1], result.AssertOk());
		}

		[Fact]
		public void Ignores_Other_Claims()
		{
			// Arrange
			var value = Rnd.Int;
			var req = NewReqWithClaims(new Claim("tenant", $"{value}"), new Claim("other", Rnd.Str));

			// Act
			var result = req.ClaimAll<int>("tenant");

			// Assert
			Assert.Equal([value], result.AssertOk());
		}

		[Fact]
		public void Reads_Every_Identity_In_Order()
		{
			// Arrange
			// the second identity has no authentication type, so it is not authenticated, but it is still read
			var (v0, v1) = (Rnd.Int, Rnd.Int);
			var user = new ClaimsPrincipal([
				new ClaimsIdentity([new Claim("tenant", $"{v0}")], "First"),
				new ClaimsIdentity([new Claim("tenant", $"{v1}")])
			]);
			var req = NewReqWithClaims() with { User = user };

			// Act
			var result = req.ClaimAll<int>("tenant");

			// Assert
			Assert.Equal([v0, v1], result.AssertOk());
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
			var result = req.ClaimAll<int>("tenant");

			// Assert
			Assert.Equal([value], result.AssertOk());
		}
	}

	[Collection(nameof(DisplayCultureCollection))]
	public class Culture
	{
		[Fact]
		public void Number_Ignores_Current_And_Default_Culture()
		{
			// Arrange
			var req = NewReqWithClaims(new Claim("limit", "1.5"), new Claim("limit", "2.25"));
			using var current = TestCulture.SetCurrent("de-DE");
			using var @default = TestCulture.SetDisplay("de-DE");
			// de-DE reads "." as a group separator
			Assert.Equal(15m, decimal.Parse("1.5", F.DisplayCulture));

			// Act
			var result = req.ClaimAll<decimal>("limit");

			// Assert
			Assert.Equal([1.5m, 2.25m], result.AssertOk());
		}
	}

	public class Missing
	{
		[Fact]
		public void Authenticated_Returns_Empty_List()
		{
			// Arrange
			var req = NewReqWithClaims(new Claim("other", Rnd.Str));

			// Act
			var result = req.ClaimAll<string>(ClaimTypes.Role);

			// Assert
			Assert.Empty(result.AssertOk());
		}

		[Fact]
		public void Not_Authenticated_Returns_Empty_List()
		{
			// Arrange
			var req = new Req(new DefaultHttpContext(), null!, new Router(), RouteValuesDictionary.Empty, new JsonSerializerOptions());

			// Act
			var result = req.ClaimAll<string>(ClaimTypes.Role);

			// Assert
			Assert.Empty(result.AssertOk());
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
			var result = req.ClaimAll<int>("tenant");

			// Assert
			result.AssertFailure(InvalidMessage, "tenant", typeof(int));
		}

		[Fact]
		public void Unparseable_Value_After_Valid_Values_Returns_Failure()
		{
			// Arrange
			// QueryAll<T> skips a bad value, but a bad claim is the app's own bug, so it is not hidden
			var req = NewReqWithClaims(new Claim("tenant", $"{Rnd.Int}"), new Claim("tenant", "abc"), new Claim("tenant", $"{Rnd.Int}"));

			// Act
			var result = req.ClaimAll<int>("tenant");

			// Assert
			result.AssertFailure(InvalidMessage, "tenant", typeof(int));
		}

		[Fact]
		public void Failure_Has_Context()
		{
			// Arrange
			var req = NewReqWithClaims(new Claim("tenant", "abc"));

			// Act
			var result = req.ClaimAll<int>("tenant");

			// Assert
			Assert.Equal(ContextOf("ClaimIsIncorrectType"), result.AssertFailure().Context);
		}

		[Fact]
		public void Failure_Has_Kind_Unexpected()
		{
			// Arrange
			var req = NewReqWithClaims(new Claim("tenant", "abc"));

			// Act
			var result = req.ClaimAll<int>("tenant");

			// Assert
			Assert.Equal(HttpKind.InternalServerError, result.AssertFailure().Kind);
		}
	}
}
