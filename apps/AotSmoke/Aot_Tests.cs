// Merlin: Test Apps
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Net;
using System.Runtime;
using Merlin;
using Xunit;

namespace AotSmoke;

/// <summary>
/// Run in the native executable <c>run.sh</c> publishes, through <c>xunit.v3.aot</c>, so that a failure shows the
/// actual value (#135).
/// </summary>
public class Aot_Tests(RunningApp app) : IClassFixture<RunningApp>
{
	private static CancellationToken Cancellation =>
		TestContext.Current.CancellationToken;

	// from the package's buildTransitive targets
	[Fact]
	public void Server_GC_Is_On()
	{
		// Arrange

		// Act
		var result = GCSettings.IsServerGC;

		// Assert
		Assert.True(result);
	}

	// without the commit
	[Fact]
	public async Task App_Version_Is_The_Packed_Version()
	{
		// Arrange
		var expected = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "Version"), Cancellation);

		// Act
		var result = App.Version;

		// Assert
		Assert.Equal(expected.Trim(), result);
	}

	[Fact]
	public async Task Typed_Route_Param_Is_Parsed()
	{
		// Arrange

		// Act
		var result = await app.Client.GetStringAsync("/add/2/3", Cancellation);

		// Assert
		Assert.Equal("5", result);
	}

	[Fact]
	public async Task Handler_Factory_Resolves_A_Registered_Singleton()
	{
		// Arrange

		// Act
		var result = await app.Client.GetStringAsync("/greet/Ben", Cancellation);

		// Assert
		Assert.Equal("Hello, Ben!", result);
	}

	[Fact]
	public async Task Hook_Adds_A_Header()
	{
		// Arrange

		// Act
		using var response = await app.Client.GetAsync("/add/1/1", Cancellation);

		// Assert
		Assert.Equal(["ran"], response.Headers.GetValues("X-Hook"));
	}

	[Fact]
	public async Task Json_Body_Is_Read_And_Written()
	{
		// Arrange
		using var content = new StringContent("""{"name":"Pen","count":2}""", null, "application/json");

		// Act
		var result = await PostAsync("/json", content);

		// Assert
		Assert.Equal("""{"name":"Pen","count":3}""", result);
	}

	[Fact]
	public async Task Form_Binds_With_A_Nested_Object()
	{
		// Arrange
		using var content = new FormUrlEncodedContent(
			[new("name", "Pen"), new("count", "2"), new("address.city", "Leeds")]
		);

		// Act
		var result = await PostAsync("/form", content);

		// Assert
		Assert.Equal("""{"name":"Pen","count":2,"address":{"city":"Leeds"}}""", result);
	}

	// Form<T>(name), FormOrNone<T> and FormAll<T>
	[Fact]
	public async Task Single_Form_Fields_Are_Read_From_One_Body()
	{
		// Arrange
		using var content = new FormUrlEncodedContent(
			[new("name", "Pen"), new("agree", "on"), new("id", "1"), new("id", "2")]
		);

		// Act
		var result = await PostAsync("/fields", content);

		// Assert
		Assert.Equal("Pen True 1,2", result);
	}

	// Form(), which needs no type registered for JSON
	[Fact]
	public async Task Every_Form_Field_Is_Read_With_Its_Files()
	{
		// Arrange
		using var content = new MultipartFormDataContent
		{
			{ new StringContent(""), "empty" },
			{ new StringContent("a"), "tag" },
			{ new StringContent("b"), "tag" },
			{ new StringContent("hello"), "notes", "notes.txt" }
		};

		// Act
		var result = await PostAsync("/every-field", content);

		// Assert
		Assert.Equal("empty= tag=a|b notes.txt:5", result);
	}

	// the package's generator wrote the template's code
	[Fact]
	public async Task Plume_Template_Encodes_Its_Values_And_Tests_A_Maybe()
	{
		// Arrange

		// Act
		var result = await app.Client.GetStringAsync("/page/a&b", Cancellation);

		// Assert
		Assert.Equal("<h1>a&amp;b</h1>\n<ul>\n  <li>&lt;Pen&gt;: 0012</li>\n  <li>one</li>\n</ul>\n<p>13</p>\n", result);
	}

	[Fact]
	public async Task Failure_Becomes_A_Problem_Reply()
	{
		// Arrange

		// Act
		using var response = await app.Client.GetAsync("/missing", Cancellation);
		var body = await response.Content.ReadAsStringAsync(Cancellation);

		// Assert
		Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
		Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
		Assert.Contains("\"detail\":\"No such item.\"", body, StringComparison.Ordinal);
	}

	// the hook gets ASP.NET Core's check from the app's services
	[Theory]
	[InlineData("same-origin", HttpStatusCode.OK)]
	[InlineData("cross-site", HttpStatusCode.Forbidden)]
	public async Task Csrf_Hook_Refuses_Another_Site(string site, HttpStatusCode expected)
	{
		// Arrange
		using var request = new HttpRequestMessage(HttpMethod.Post, "/csrf");
		request.Headers.Add("Sec-Fetch-Site", site);

		// Act
		using var response = await app.Client.SendAsync(request, Cancellation);

		// Assert
		Assert.Equal(expected, response.StatusCode);
	}

	private async Task<string> PostAsync(string path, HttpContent content)
	{
		using var response = await app.Client.PostAsync(path, content, Cancellation);
		return await response.Content.ReadAsStringAsync(Cancellation);
	}
}
