// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Reflection;
using Merlin.Routes.Templates;

namespace Merlin.Analyzers.MerlinTypes_Tests;

public class ParamTypeNames_Tests
{
	[Fact]
	public void Matches_Merlins_Built_In_Types()
	{
		// the analyzer can't load Merlin, so it has its own list: a type added to ParamTypes must be added there too

		// Arrange
		var field = typeof(ParamTypes).GetField("types", BindingFlags.NonPublic | BindingFlags.Instance)!;
		var types = (Dictionary<string, ParamType>)field.GetValue(new ParamTypes())!;
		var expected = types.ToDictionary(x => x.Key, x => x.Value.Type.FullName!);
		expected["*"] = typeof(string).FullName!; // a catch-all, which is not in ParamTypes

		// Act
		var result = MerlinTypes.ParamTypeNames;

		// Assert
		Assert.Equal(expected.OrderBy(x => x.Key), result.OrderBy(x => x.Key));
	}
}
