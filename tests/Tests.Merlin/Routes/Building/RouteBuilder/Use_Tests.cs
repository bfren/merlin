// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Reflection;
using Merlin.Domain;

namespace Merlin.Routes.Building.RouteBuilder_Tests;

public class Use_Tests
{
	private const BindingFlags Public =
		BindingFlags.Public | BindingFlags.Instance;

	// the builder Router.Map returns, found by reflection so the test doesn't depend on what the builder types are called
	private static Type Mapped =>
		Assert.Single(typeof(Router).GetMethods(Public), m => m.Name == nameof(Router.Map)).ReturnType;

	private static bool HasUse(Type type) =>
		type.GetMethods(Public).Any(m => m.Name == "Use");

	/// <summary>
	/// A route's hooks wrap every method of its template, so <c>Use</c> comes before the methods: after a method it would read as
	/// if it wrapped only that method (issue #41). The types enforce it, so <c>.Get(h).Use(hook)</c> does not compile.
	/// </summary>
	[Theory]
	[InlineData(nameof(RouteBuilder.Get))]
	[InlineData(nameof(RouteBuilder.Post))]
	[InlineData(nameof(RouteBuilder.Put))]
	[InlineData(nameof(RouteBuilder.Patch))]
	[InlineData(nameof(RouteBuilder.Delete))]
	[InlineData(nameof(RouteBuilder.Head))]
	[InlineData(nameof(RouteBuilder.Trace))]
	public void Cannot_Follow_A_Method(string method)
	{
		// Arrange
		var afterMap = Mapped.GetMethods(Public).Where(m => m.Name == method).ToList();
		var afterMethod = afterMap.SelectMany(m => m.ReturnType.GetMethods(Public)).Where(m => m.Name == method).ToList();

		// Act
		var withUse = afterMap.Concat(afterMethod)
			.Where(m => HasUse(m.ReturnType))
			.Select(m => $"{m.DeclaringType?.Name}.{m}");

		// Assert: four overloads (sync, async and a factory of each) straight after Map, and after another method
		Assert.Equal(4, afterMap.Count);
		Assert.Equal(16, afterMethod.Count);
		Assert.Empty(withUse);
	}

	[Fact]
	public void Can_Follow_Map()
	{
		// Arrange
		var router = new Router();

		// Act
		var result = Record.Exception(() => router.Map("/").Use(next => next).Use<object>(_ => next => next).Get(Substitute.For<HandlerAsync>()));

		// Assert
		Assert.True(HasUse(Mapped));
		Assert.Null(result);
	}
}
