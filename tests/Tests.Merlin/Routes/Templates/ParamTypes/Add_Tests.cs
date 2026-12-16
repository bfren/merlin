// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Diagnostics.CodeAnalysis;
using Merlin.Domain;
using Merlin.Routes.Matching;
using Microsoft.Extensions.DependencyInjection;
using Wrap.Testing;

namespace Merlin.Routes.Templates.ParamTypes_Tests;

public class Add_Tests
{
	[Fact]
	public void Adds_Type_With_Default_Priority()
	{
		// Arrange
		var types = new ParamTypes();
		var name = Rnd.Str;

		// Act
		types.Add<decimal>(name);

		// Assert
		var result = types.Get(name);
		Assert.Equal(name, result.Name);
		Assert.Equal(typeof(decimal), result.Type);
		Assert.Equal(50, result.Priority);
	}

	[Fact]
	public void Adds_Type_With_Priority()
	{
		// Arrange
		var types = new ParamTypes();
		var name = Rnd.Str;
		var priority = Rnd.Int;

		// Act
		types.Add<decimal>(name, priority);

		// Assert
		Assert.Equal(priority, types.Get(name).Priority);
	}

	[Fact]
	public void Adds_Type_That_Formats_With_ToString()
	{
		// Arrange
		var types = new ParamTypes();
		var name = Rnd.Str;

		// Act
		types.Add<decimal>(name);

		// Assert
		Assert.Equal("1.5", types.Get(name).FormatValue(1.5m));
	}

	[Fact]
	public void Adds_Type_With_Formatter()
	{
		// Arrange
		var types = new ParamTypes();
		var name = Rnd.Str;
		var priority = Rnd.Int;
		var formatted = Rnd.Str;

		// Act
		types.Add<int>(name, priority, _ => formatted);

		// Assert
		var result = types.Get(name);
		Assert.Equal(priority, result.Priority);
		Assert.Equal(formatted, result.FormatValue(Rnd.Int));
	}

	[Fact]
	public void Does_Not_Share_Types_Between_Instances()
	{
		// Arrange
		var first = new ParamTypes();
		var second = new ParamTypes();
		var name = Rnd.Str;

		// Act
		first.Add<decimal>(name);

		// Assert
		Assert.Throws<InvalidOperationException>(() => second.Get(name));
	}

	[Fact]
	public void Reserved_Name_Throws()
	{
		// Arrange
		var types = new ParamTypes();

		// Act
		var result = Record.Exception(() => types.Add<decimal>("*"));

		// Assert
		Assert.IsType<InvalidOperationException>(result);
	}

	[Fact]
	public void Duplicate_Name_Throws()
	{
		// Arrange
		var types = new ParamTypes();
		var name = Rnd.Str;
		types.Add<decimal>(name);

		// Act
		var result = Record.Exception(() => types.Add<int>(name));

		// Assert
		Assert.IsType<ArgumentException>(result);
	}

	[Theory]
	[InlineData("int")]
	[InlineData("String")]
	public void Built_In_Name_Throws(string name)
	{
		// Arrange
		var types = new ParamTypes();

		// Act
		var result = Record.Exception(() => types.Add<decimal>(name));

		// Assert
		Assert.IsType<ArgumentException>(result);
	}

	[Fact]
	public void Param_Type_Uses_Its_Own_Parser_And_Formatter()
	{
		// Arrange
		// the built-in rules need a GUID's hyphens, so an app that leaves them out brings its own parser
		var id = Guid.NewGuid();
		var key = new Templates.ParamType("key", typeof(Guid), 10, (s, [NotNullWhen(true)] out v) =>
		{
			v = Guid.TryParseExact(s, "N", out var x) ? x : null;
			return v is not null;
		}, v => v is Guid x ? x.ToString("N") : string.Empty);
		var router = new Router();
		router.Types.Add(key);
		router.Map("/files/{id:key}", "file").Get(Substitute.For<HandlerAsync>());
		router.Lock(Substitute.For<IServiceProvider>(), new ServiceCollection());

		// Act
		var url = router.Url("file", ("id", id));
		var match = router.Match(Method.Get, $"/files/{id:N}");

		// Assert
		url.AssertOk($"/files/{id:N}");
		Assert.Equal(id, Assert.IsType<Matched>(match).Values["id"]);
	}
}
