// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.App_Tests;
using Merlin.Domain;
using Merlin.Replies;
using Wrap;
using Wrap.Linq;

namespace Merlin.Extensions.ReqExtensions_Tests;

// req.Url needs the app's router, so these run a real app rather than building a Req by hand
public class Url_Tests
{
	[Fact]
	public async Task Returns_Url_For_Named_Route()
	{
		// Arrange
		var id = Rnd.Int;
		await using var host = await TestHost.StartAsync(r =>
		{
			r.Map("/posts/{id:int}", "post").Get(_ => Reply.Text(string.Empty));
			r.Map("/make").Get(req =>
				from url in req.Url("post", ("id", id))
				from reply in Reply.Text(url)
				select reply
			);
		});

		// Act
		var (_, body, _) = await host.SendAsync(Method.Get, "/make");

		// Assert
		Assert.Equal($"/posts/{id}", body);
	}

	[Fact]
	public async Task Builds_Url_From_Route_Values()
	{
		// Arrange
		await using var host = await TestHost.StartAsync(r =>
		{
			r.Map("/blog/{year:int}/{slug}", "post").Get(req =>
				from url in req.Url("post", req.RouteValues)
				from reply in Reply.Text(url)
				select reply
			);
		});

		// Act
		var (_, body, _) = await host.SendAsync(Method.Get, "/blog/2026/hello");

		// Assert
		Assert.Equal("/blog/2026/hello", body);
	}

	[Fact]
	public async Task Includes_Base_Path_And_Group()
	{
		// Arrange
		await using var host = await TestHost.StartAsync(r =>
		{
			r.Base("/v1").Group("/api").Map("/users", "users").Get(_ => Reply.Text(string.Empty));
			r.Map("/make").Get(req =>
				from url in req.Url("users")
				from reply in Reply.Text(url)
				select reply
			);
		});

		// Act
		var (_, body, _) = await host.SendAsync(Method.Get, "/v1/make");

		// Assert
		Assert.Equal("/v1/api/users", body);
	}

	[Fact]
	public async Task Unknown_Name_Gives_Error_Reply()
	{
		// Arrange
		await using var host = await TestHost.StartAsync(r =>
			r.Map("/make").Get(req =>
				from url in req.Url(Rnd.Str)
				from reply in Reply.Text(url)
				select reply
			)
		);

		// Act
		var (response, _, _) = await host.SendAsync(Method.Get, "/make");

		// Assert
		Assert.Equal(500, (int)response.StatusCode);
	}

	public static TheoryData<string, object> Values =>
		new()
		{
			{ "int", 42 },
			{ "long", 5_000_000_000L },
			{ "decimal", 1.5m },
			{ "double", 2.5d },
			{ "guid", Guid.NewGuid() },
			{ "bool", true },
			{ "dateonly", new DateOnly(2026, 12, 7) },
			{ "timeonly", new TimeOnly(10, 30, 15, 250) },
			{ "datetime", new DateTimeOffset(2026, 11, 28, 10, 0, 0, 123, TimeSpan.FromHours(2)) },
			{ "string", "a b?c#d" }
		};

	[Theory]
	[MemberData(nameof(Values))]
	public async Task Url_Reaches_Its_Route_With_The_Same_Value(string type, object value)
	{
		// Arrange
		object? captured = null;
		await using var host = await TestHost.StartAsync(r =>
		{
			r.Map($"/target/{{x:{type}}}", "target").Get(req =>
			{
				captured = req.RouteValues["x"];
				return Reply.Text(string.Empty);
			});
			r.Map("/make").Get(req =>
				from url in req.Url("target", ("x", value))
				from reply in Reply.Text(url)
				select reply
			);
		});
		var (_, url, _) = await host.SendAsync(Method.Get, "/make");

		// Act
		var (response, _, _) = await host.SendAsync(Method.Get, url);

		// Assert
		Assert.Equal(200, (int)response.StatusCode);
		Assert.Equal(value, captured);
	}

	[Theory]
	[InlineData(DateTimeKind.Utc)]
	[InlineData(DateTimeKind.Local)]
	[InlineData(DateTimeKind.Unspecified)]
	public async Task Query_DateTime_Reaches_Handler_With_The_Same_Clock_Time(DateTimeKind kind)
	{
		// Arrange
		var value = new DateTime(2026, 11, 28, 10, 0, 0, kind);
		DateTime? captured = null;
		await using var host = await TestHost.StartAsync(r =>
		{
			r.Map("/target", "target").Get(req =>
			{
				if (req.Query<DateTime>("at") is Ok<DateTime>(var at))
				{
					captured = at;
				}

				return Reply.Text(string.Empty);
			});
			r.Map("/make").Get(req =>
				from url in req.Url("target", ("at", value))
				from reply in Reply.Text(url)
				select reply
			);
		});
		var (_, url, _) = await host.SendAsync(Method.Get, "/make");

		// Act
		var (response, _, _) = await host.SendAsync(Method.Get, url);

		// Assert
		// a zone in the URL would make DateTime.TryParse convert to the server's time zone (Kind Local), which shifts
		// the clock time on any server not on UTC
		Assert.Equal(200, (int)response.StatusCode);
		var at = Assert.NotNull(captured);
		Assert.Equal(value.Ticks, at.Ticks);
		Assert.NotEqual(DateTimeKind.Local, at.Kind);
	}

	[Theory]
	[InlineData(0)]
	[InlineData(2)]
	[InlineData(-5)]
	public async Task Query_DateTimeOffset_Reaches_Handler_With_The_Same_Instant_And_Offset(int offsetHours)
	{
		// Arrange
		var value = new DateTimeOffset(2026, 11, 28, 10, 0, 0, 123, TimeSpan.FromHours(offsetHours));
		DateTimeOffset? captured = null;
		await using var host = await TestHost.StartAsync(r =>
		{
			r.Map("/target", "target").Get(req =>
			{
				if (req.Query<DateTimeOffset>("at") is Ok<DateTimeOffset>(var at))
				{
					captured = at;
				}

				return Reply.Text(string.Empty);
			});
			r.Map("/make").Get(req =>
				from url in req.Url("target", ("at", value))
				from reply in Reply.Text(url)
				select reply
			);
		});
		var (_, url, _) = await host.SendAsync(Method.Get, "/make");

		// Act
		var (response, _, _) = await host.SendAsync(Method.Get, url);

		// Assert
		// a query value round-trips when it is read as the type it was written as
		Assert.Equal(200, (int)response.StatusCode);
		var at = Assert.NotNull(captured);
		Assert.Equal(value.UtcTicks, at.UtcTicks);
		Assert.Equal(value.Offset, at.Offset);
	}
}
