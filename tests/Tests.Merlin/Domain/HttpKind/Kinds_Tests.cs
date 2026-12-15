// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Reflection;
using Merlin.Replies;
using Wrap;
using Wrap.Testing;

namespace Merlin.Domain.HttpKind_Tests;

/// <summary>
/// Each kind is a field and a constant holding its name, named after the <see cref="Status"/> it maps to (#46). They are
/// read by reflection so a pair that doesn't match, or a kind with no status, is found for every kind, new ones included.
/// </summary>
public class Kinds_Tests
{
	private const BindingFlags PublicStatic = BindingFlags.Public | BindingFlags.Static;

	private static T Value<T>(Type type, string name) =>
		Assert.IsType<T>(type.GetField(name, PublicStatic)?.GetValue(null));

	public static TheoryData<string> All =>
		[.. typeof(HttpKind).GetFields(PublicStatic).Where(f => f.FieldType == typeof(FailureKind)).Select(f => f.Name)];

	[Theory]
	[MemberData(nameof(All))]
	public void Has_Matching_Name_Constant(string name)
	{
		// Arrange
		var kind = Value<FailureKind>(typeof(HttpKind), name);

		// Act
		var result = new FailureKind(Value<string>(typeof(HttpKind), $"{name}Name"));

		// Assert
		Assert.Equal(kind, result);
	}

	[Theory]
	[MemberData(nameof(All))]
	public void Maps_To_Status_With_Same_Name(string name)
	{
		// Arrange
		var failure = R.Fail(Rnd.Str).WithKind(Value<FailureKind>(typeof(HttpKind), name));

		// Act
		var result = Reply.Error(failure);

		// Assert
		Assert.Equal(Value<Status>(typeof(Status), name), result.AssertOk().Status);
	}

	[Theory]
	[InlineData("BadRequest", nameof(FailureKind.Invalid))]
	[InlineData("Unauthorised", nameof(FailureKind.Unauthenticated))]
	[InlineData("Forbidden", nameof(FailureKind.Forbidden))]
	[InlineData("NotFound", nameof(FailureKind.NotFound))]
	[InlineData("Conflict", nameof(FailureKind.Conflict))]
	[InlineData("InternalServerError", nameof(FailureKind.Unexpected))]
	[InlineData("ServiceUnavailable", nameof(FailureKind.Unavailable))]
	[InlineData("GatewayTimeout", nameof(FailureKind.Timeout))]
	public void Uses_Wrap_Kind_Where_There_Is_One(string name, string expected)
	{
		// Act
		var result = Value<FailureKind>(typeof(HttpKind), name);

		// Assert
		Assert.Equal(new(expected), result);
	}
}
