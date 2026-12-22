// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Diagnostics;
using Merlin.Domain;
using Merlin.Replies;

namespace Merlin.App_Tests;

public partial class RunAsync_Tests
{
	// with this category on at any level, ASP.NET Core makes an Activity and a log scope for every request, about 1.6 KB
	// that nothing uses unless the app asks for it, so Merlin turns it off (#203)
	public class Request_Log
	{
		private const string Category = "Microsoft.AspNetCore.Hosting.Diagnostics";

		// send one request, and return whether it had an Activity and whether ASP.NET Core logged it
		private static async Task<(bool HasActivity, bool IsLogged)> SendOne(params string[] args)
		{
			var hasActivity = false;
			await using var host = await TestHost.StartAsync(
				r => r.Map("/").Get(_ =>
				{
					hasActivity = Activity.Current is not null;
					return Reply.Text(Rnd.Str);
				}),
				args: args
			);
			_ = await host.SendAsync(Method.Get, "/");
			return (hasActivity, host.Logs.Any(l => l.Category == Category));
		}

		[Fact]
		public async Task Is_Off_By_Default()
		{
			// Arrange

			// Act
			var result = await SendOne();

			// Assert
			Assert.Equal((false, false), result);
		}

		// in args, not added to the builder afterwards: this fails if Merlin's own value is ever put after the app's settings,
		// or set with Logging.AddFilter, which settings can't change
		[Fact]
		public async Task App_Settings_Can_Turn_It_On()
		{
			// Arrange

			// Act
			var result = await SendOne($"--Logging:LogLevel:{Category}=Information");

			// Assert
			Assert.Equal((true, true), result);
		}

		// the Activity carries the trace ID that HttpClient passes on to other services
		[Fact]
		public async Task Warning_Level_Makes_An_Activity_But_Logs_No_Requests()
		{
			// Arrange

			// Act
			var result = await SendOne($"--Logging:LogLevel:{Category}=Warning");

			// Assert
			Assert.Equal((true, false), result);
		}

		// a rule for a provider beats a general one, however broad its category, so Merlin's value can't win here: the docs
		// say so
		[Fact]
		public async Task Broader_Category_Under_A_Provider_Turns_It_On()
		{
			// Arrange

			// Act
			var result = await SendOne("--Logging:Test:LogLevel:Default=Information");

			// Assert
			Assert.Equal((true, true), result);
		}

		// the most specific category wins, so a general logging section doesn't bring the cost back by accident
		[Theory]
		[InlineData("Default")]
		[InlineData("Microsoft.AspNetCore")]
		public async Task Broader_Category_Does_Not_Turn_It_On(string category)
		{
			// Arrange

			// Act
			var result = await SendOne($"--Logging:LogLevel:{category}=Information");

			// Assert
			Assert.Equal((false, false), result);
		}
	}
}
