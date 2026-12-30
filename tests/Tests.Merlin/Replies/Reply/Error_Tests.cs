// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Globalization;
using System.Text.Json;
using Merlin.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;
using Wrap;
using Wrap.Testing;
using static Merlin.Replies.Helpers;

namespace Merlin.Replies.Reply_Tests;

public partial class Error_Tests
{
	public class Status
	{
		// kinds by name, as FailureKind is not serializable and Test Explorer could not list each row
		private static readonly Dictionary<string, FailureKind> FailureKinds = new()
		{
			[HttpKind.BadRequestName] = HttpKind.BadRequest,
			[HttpKind.UnauthorisedName] = HttpKind.Unauthorised,
			[HttpKind.ForbiddenName] = HttpKind.Forbidden,
			[HttpKind.NotFoundName] = HttpKind.NotFound,
			[HttpKind.ConflictName] = HttpKind.Conflict,
			[nameof(FailureKind.Cancelled)] = FailureKind.Cancelled,
			[HttpKind.ServiceUnavailableName] = HttpKind.ServiceUnavailable,
			[HttpKind.GatewayTimeoutName] = HttpKind.GatewayTimeout,
			[HttpKind.InternalServerErrorName] = HttpKind.InternalServerError,
			[nameof(FailureKind.Unspecified)] = FailureKind.Unspecified,
		};

		public static FailureKind KindOf(string name) =>
			FailureKinds[name];

		public static TheoryData<string, int> Kinds =>
			new()
			{
				{ HttpKind.BadRequestName, StatusCodes.Status400BadRequest },
				{ HttpKind.UnauthorisedName, StatusCodes.Status401Unauthorized },
				{ HttpKind.ForbiddenName, StatusCodes.Status403Forbidden },
				{ HttpKind.NotFoundName, StatusCodes.Status404NotFound },
				{ HttpKind.ConflictName, StatusCodes.Status409Conflict },
				{ nameof(FailureKind.Cancelled), StatusCodes.Status500InternalServerError },
				{ HttpKind.ServiceUnavailableName, StatusCodes.Status503ServiceUnavailable },
				{ HttpKind.GatewayTimeoutName, StatusCodes.Status504GatewayTimeout },
				{ HttpKind.InternalServerErrorName, StatusCodes.Status500InternalServerError },
				{ nameof(FailureKind.Unspecified), StatusCodes.Status500InternalServerError },
			};

		[Theory]
		[MemberData(nameof(Kinds))]
		public void Maps_Kind_To_Status(string kind, int expected)
		{
			// Arrange
			var failure = R.Fail(Rnd.Str).WithKind(KindOf(kind));

			// Act
			var result = Reply.Error(failure);

			// Assert
			Assert.Equal(expected, result.AssertOk().Status.Value);
		}

		[Fact]
		public void Defaults_To_500()
		{
			// Arrange
			var failure = R.Fail(Rnd.Str);

			// Act
			var result = Reply.Error(failure);

			// Assert
			Assert.Equal(Domain.Status.InternalServerError, result.AssertOk().Status);
		}

		[Fact]
		public void Custom_Kind_Is_500()
		{
			// Arrange
			var failure = R.Fail(Rnd.Str).WithKind(new($"Tests.{Rnd.Str}"));

			// Act
			var result = Reply.Error(failure);

			// Assert
			Assert.Equal(Domain.Status.InternalServerError, result.AssertOk().Status);
		}

		[Theory]
		[InlineData(typeof(TimeoutException), StatusCodes.Status504GatewayTimeout)]
		[InlineData(typeof(InvalidOperationException), StatusCodes.Status500InternalServerError)]
		public void Uses_Kind_Chosen_From_Exception(Type exception, int expected)
		{
			// Arrange
			var failure = new Failure((Exception)Activator.CreateInstance(exception)!);

			// Act
			var result = Reply.Error(failure);

			// Assert
			Assert.Equal(expected, result.AssertOk().Status.Value);
		}

		[Fact]
		public async Task Writes_Status()
		{
			// Arrange
			var reply = Reply.Error(R.Fail(Rnd.Str).WithKind(HttpKind.NotFound)).AssertOk();

			// Act
			var (_, response, _) = await WriteAsync(reply);

			// Assert
			Assert.Equal(StatusCodes.Status404NotFound, response.StatusCode);
		}
	}

	public class Body
	{
		public static TheoryData<string> ClientKinds =>
			[
				HttpKind.BadRequestName,
				HttpKind.UnauthorisedName,
				HttpKind.ForbiddenName,
				HttpKind.NotFoundName,
				HttpKind.ConflictName,
			];

		public static TheoryData<string> ServerKinds =>
			[
				HttpKind.ServiceUnavailableName,
				HttpKind.GatewayTimeoutName,
				HttpKind.InternalServerErrorName,
				nameof(FailureKind.Unspecified),
			];

		private static async Task<JsonElement> ProblemAsync(Failure failure)
		{
			var (_, _, body) = await WriteAsync(Reply.Error(failure).AssertOk());
			return JsonElement.Parse(body);
		}

		[Theory]
		[MemberData(nameof(ClientKinds))]
		public async Task Client_Error_Writes_Message_As_Detail(string kind)
		{
			// Arrange
			var message = Rnd.Str;
			var failure = R.Fail(message).WithKind(Status.KindOf(kind));

			// Act
			var result = await ProblemAsync(failure);

			// Assert
			Assert.Equal(message, result.GetProperty("detail").GetString());
		}

		[Theory]
		[MemberData(nameof(ClientKinds))]
		public async Task Client_Error_Detail_Fills_Named_Placeholders_From_Args_In_Order(string kind)
		{
			// Arrange
			var (name, number) = (Rnd.Str, Rnd.Int);
			var failure = R.Fail("Value {Name} is not {Number}.", name, number).WithKind(Status.KindOf(kind));

			// Act
			var result = await ProblemAsync(failure);

			// Assert
			Assert.Equal($"Value {name} is not {number}.", result.GetProperty("detail").GetString());
		}

		[Fact]
		public async Task Client_Error_Detail_Formats_Args_With_Default_Culture()
		{
			// Arrange
			var value = 1234.5; // a decimal point, which de-DE writes as a comma
			var failure = R.Fail("Value {Number} is too big.", value).WithKind(HttpKind.BadRequest);
			var server = CultureInfo.CurrentCulture;
			CultureInfo.CurrentCulture = new("de-DE");
			Assert.NotEqual(value.ToString(F.DisplayCulture), value.ToString(CultureInfo.CurrentCulture));

			// Act
			JsonElement result;
			try
			{
				result = await ProblemAsync(failure);
			}
			finally
			{
				CultureInfo.CurrentCulture = server;
			}

			// Assert
			Assert.Equal($"Value {value.ToString(F.DisplayCulture)} is too big.", result.GetProperty("detail").GetString());
		}

		// not the list's type name, which says nothing to the client (#214)
		[Fact]
		public async Task Client_Error_Detail_Writes_List_As_Its_Items()
		{
			// Arrange
			var (first, second) = (Rnd.Int, Rnd.Int);
			var failure = R.Fail("Values {Numbers} are too big.", new List<int> { first, second }).WithKind(HttpKind.BadRequest);

			// Act
			var result = await ProblemAsync(failure);

			// Assert
			Assert.Equal($"Values [{first}, {second}] are too big.", result.GetProperty("detail").GetString());
		}

		// Wrap writes anything it can loop over as a list, and a raw form value holds a list: a handler that wants plain
		// text passes a string, as the binders give (#214)
		[Fact]
		public async Task Client_Error_Detail_Writes_Raw_Form_Value_As_List()
		{
			// Arrange
			var (tag, id) = (Rnd.Str, Rnd.Int);
			var failure = R.Fail("Tag {Tag} on {Id} is not allowed.", new StringValues(tag), id).WithKind(HttpKind.BadRequest);

			// Act
			var result = await ProblemAsync(failure);

			// Assert
			Assert.Equal($"Tag [{tag}] on {id} is not allowed.", result.GetProperty("detail").GetString());
		}

		[Fact]
		public async Task Client_Error_Detail_Uses_Format_In_Placeholder()
		{
			// Arrange
			var failure = R.Fail("Price {Price:0.00} is too low.", 1.5).WithKind(HttpKind.BadRequest);

			// Act
			var result = await ProblemAsync(failure);

			// Assert
			Assert.Equal("Price 1.50 is too low.", result.GetProperty("detail").GetString());
		}

		// Wrap rc.5 left the placeholder in the text and gave its value to the next one (#221)
		[Fact]
		public async Task Client_Error_Detail_Pads_Placeholder_With_Alignment()
		{
			// Arrange
			var id = Rnd.Int;
			var failure = R.Fail("Total {Total,8} for {Id} is too low.", 1.5, id).WithKind(HttpKind.BadRequest);

			// Act
			var result = await ProblemAsync(failure);

			// Assert
			Assert.Equal($"Total      1.5 for {id} is too low.", result.GetProperty("detail").GetString());
		}

		// a message is numbered or named, never both, so a pattern such as [0-9]{4} needs no escaping: Wrap rc.5 gave
		// the number the next value (#221)
		[Fact]
		public async Task Client_Error_Detail_Keeps_Number_In_Braces_In_Named_Message()
		{
			// Arrange
			var (code, id) = (Rnd.Str, Rnd.Int);
			var failure = R.Fail("Code {Code} must match [0-9]{4} for {Id}.", code, id).WithKind(HttpKind.BadRequest);

			// Act
			var result = await ProblemAsync(failure);

			// Assert
			Assert.Equal($"Code {code} must match [0-9]{{4}} for {id}.", result.GetProperty("detail").GetString());
		}

		// Wrap gives a failed parse the kind Invalid, as the text is usually from the request. It had no kind before rc.8,
		// so it was a 500 (#245)
		[Fact]
		public async Task Failed_Parse_Is_400_With_Message_As_Detail()
		{
			// Arrange
			var text = Rnd.Str;
			var failure = R.Parse<int>(text, CultureInfo.InvariantCulture).AssertFailure();

			// Act
			var result = await ProblemAsync(failure);

			// Assert
			Assert.Equal(StatusCodes.Status400BadRequest, result.GetProperty("status").GetInt32());
			Assert.Equal($"'{text}' is not a valid Int32.", result.GetProperty("detail").GetString());
		}

		private sealed class ThrowingToString
		{
			public override string ToString() =>
				throw new InvalidOperationException("ToString is broken.");
		}

		[Fact]
		public async Task Client_Error_Detail_Keeps_Message_Unfilled_When_Arg_ToString_Throws()
		{
			// Arrange
			var failure = R.Fail("Value {Thing} is not {Number}.", new ThrowingToString(), Rnd.Int).WithKind(HttpKind.BadRequest);

			// Act
			var result = await ProblemAsync(failure);

			// Assert
			Assert.Equal("Value {Thing} is not {Number}.", result.GetProperty("detail").GetString());
		}

		[Fact]
		public async Task Client_Error_Detail_Keeps_Placeholders_When_Args_Is_Null()
		{
			// Arrange
			var failure = R.Fail("Value {Thing} is broken.", (object[])null!).WithKind(HttpKind.BadRequest);

			// Act
			var result = await ProblemAsync(failure);

			// Assert
			Assert.Equal("Value {Thing} is broken.", result.GetProperty("detail").GetString());
		}

		[Fact]
		public async Task Client_Error_With_Null_Message_And_Args_Does_Not_Throw()
		{
			// Arrange
			var failure = R.Fail((string)null!, Rnd.Int).WithKind(HttpKind.BadRequest);

			// Act
			var result = await ProblemAsync(failure);

			// Assert
			Assert.Equal(400, result.GetProperty("status").GetInt32());
		}

		[Theory]
		[MemberData(nameof(ServerKinds))]
		public async Task Server_Error_Leaves_Out_Detail(string kind)
		{
			// Arrange
			var message = Rnd.Str;
			var failure = R.Fail(message).WithKind(Status.KindOf(kind));

			// Act
			var result = await ProblemAsync(failure);

			// Assert
			Assert.False(result.TryGetProperty("detail", out _));
			Assert.DoesNotContain(message, result.GetRawText());
		}

		[Fact]
		public async Task Cancelled_Leaves_Out_Detail()
		{
			// Arrange
			var message = Rnd.Str;
			var failure = R.Fail(message).WithKind(FailureKind.Cancelled);

			// Act
			var result = await ProblemAsync(failure);

			// Assert
			// a 5xx, and the message may be an exception's
			Assert.False(result.TryGetProperty("detail", out _));
			Assert.DoesNotContain(message, result.GetRawText());
		}

		[Fact]
		public async Task Custom_Kind_Leaves_Out_Detail()
		{
			// Arrange
			var message = Rnd.Str;
			var failure = R.Fail(message).WithKind(new($"Tests.{Rnd.Str}"));

			// Act
			var result = await ProblemAsync(failure);

			// Assert
			Assert.False(result.TryGetProperty("detail", out _));
			Assert.DoesNotContain(message, result.GetRawText());
		}

		[Fact]
		public async Task Exception_Failure_Leaves_Out_Exception_Message()
		{
			// Arrange
			var message = Rnd.Str;
			var failure = new Failure(new InvalidOperationException(message));

			// Act
			var result = await ProblemAsync(failure);

			// Assert
			Assert.DoesNotContain(message, result.GetRawText());
		}

		public static TheoryData<string, string> Titles =>
			new()
			{
				{ HttpKind.BadRequestName, "Bad Request" },
				{ HttpKind.UnauthorisedName, "Unauthorized" },
				{ HttpKind.ForbiddenName, "Forbidden" },
				{ HttpKind.NotFoundName, "Not Found" },
				{ HttpKind.ConflictName, "Conflict" },
				{ nameof(FailureKind.Cancelled), "Internal Server Error" },
				{ HttpKind.ServiceUnavailableName, "Service Unavailable" },
				{ HttpKind.GatewayTimeoutName, "Gateway Timeout" },
				{ HttpKind.InternalServerErrorName, "Internal Server Error" },
				{ nameof(FailureKind.Unspecified), "Internal Server Error" },
			};

		[Theory]
		[MemberData(nameof(Titles))]
		public async Task Writes_Reason_Phrase_As_Title(string kind, string expected)
		{
			// Arrange
			var failure = R.Fail(Rnd.Str).WithKind(Status.KindOf(kind));

			// Act
			var result = await ProblemAsync(failure);

			// Assert
			Assert.Equal(expected, result.GetProperty("title").GetString());
		}

		[Theory]
		[MemberData(nameof(Status.Kinds), MemberType = typeof(Status))]
		public async Task Does_Not_Write_Context(string kind, int _)
		{
			// Arrange
			var (type, function) = (Rnd.Str, Rnd.Str);
			var failure = R.Fail(Rnd.Str).WithContext(type, function).WithKind(Status.KindOf(kind));

			// Act
			var result = await ProblemAsync(failure);

			// Assert
			Assert.DoesNotContain(type, result.GetRawText());
			Assert.DoesNotContain(function, result.GetRawText());
		}
	}
}
