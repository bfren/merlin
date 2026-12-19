// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Collections.Immutable;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Claims;
using Merlin.Routes.Templates;
using Wrap;
using Wrap.Testing;
using static Merlin.Extensions.ReqExtensions_Tests.Helpers;

namespace Merlin.Extensions.ReqExtensions_Tests;

/// <summary>
/// The same text means the same value whichever binder reads it (#128): every row runs through every binder. With each
/// type's own <c>TryParse</c>, moving a value between a query string and a form could change it. Only
/// <c>Json&lt;T&gt;()</c> is different: it keeps System.Text.Json's rules.
/// </summary>
public class Parsing_Tests
{
	private const string Form = "application/x-www-form-urlencoded";

	private const string Id = "0f8fad5b-d9cb-469f-a165-70867728950e";

	private const string HttpDate = "Wed, 21 Oct 2026 07:28:00 GMT";

	/// <summary>
	/// Type, text, and the value every binder gives, or null when every binder refuses the text.
	/// </summary>
	private static readonly (Type Type, string Text, object? Expected)[] Rows =
	[
		(typeof(int), "42", 42),
		(typeof(int), "-42", -42),
		(typeof(int), "+42", 42),
		(typeof(int), "007", 7),
		(typeof(int), " 42", null),
		(typeof(int), "42 ", null),
		(typeof(int), "42-", null),
		(typeof(int), "1,000", null),
		(typeof(int), "1.5", null),
		(typeof(int), "1e3", null),
		(typeof(int), "3000000000", null),   // too big
		(typeof(int), "abc", null),

		(typeof(long), "3000000000", 3_000_000_000L),
		(typeof(long), " 42", null),
		(typeof(long), "1,000", null),

		(typeof(decimal), "1.5", 1.5m),
		(typeof(decimal), "-1.5", -1.5m),
		(typeof(decimal), "1e3", 1000m),
		(typeof(decimal), "1.5E-3", 0.0015m),
		(typeof(decimal), "1,5", null),   // not 15
		(typeof(decimal), "1,000", null),
		(typeof(decimal), " 1.5", null),
		(typeof(decimal), "1.5-", null),
		(typeof(decimal), "1e30", null),   // too big
		(typeof(decimal), "NaN", null),

		(typeof(double), "1.5", 1.5d),
		(typeof(double), "1e300", 1e300d),
		(typeof(double), "NaN", double.NaN),
		(typeof(double), "nan", double.NaN),
		(typeof(double), "1e400", double.PositiveInfinity),
		(typeof(double), "1,5", null),
		(typeof(double), "1,000", null),
		(typeof(double), "1.5 ", null),

		// every other number type follows the same rules
		(typeof(short), "42", (short)42),
		(typeof(short), " 42", null),
		(typeof(uint), "+5", 5u),
		(typeof(uint), "-5", null),
		(typeof(float), "1.5", 1.5f),
		(typeof(float), "1,5", null),

		(typeof(Guid), Id, new Guid(Id)),
		(typeof(Guid), Id.ToUpperInvariant(), new Guid(Id)),
		(typeof(Guid), Id.Replace("-", string.Empty), null),
		(typeof(Guid), $"{{{Id}}}", null),
		(typeof(Guid), $" {Id}", null),
		(typeof(Guid), $"{Id} ", null),

		(typeof(bool), "on", true),
		(typeof(bool), "true", true),
		(typeof(bool), "True", true),
		(typeof(bool), "1", true),
		(typeof(bool), "off", false),
		(typeof(bool), "FALSE", false),
		(typeof(bool), "0", false),
		(typeof(bool), "yes", null),
		(typeof(bool), " true", null),

		(typeof(DateOnly), "2026-12-16", new DateOnly(2026, 12, 16)),
		(typeof(DateOnly), "12/16/2026", null),
		(typeof(DateOnly), "16/12/2026", null),
		(typeof(DateOnly), " 2026-12-16", null),
		(typeof(DateOnly), "2026-12-16T00:00", null),

		(typeof(TimeOnly), "10:30", new TimeOnly(10, 30)),
		(typeof(TimeOnly), "10:30:15", new TimeOnly(10, 30, 15)),
		(typeof(TimeOnly), "10:30:15.25", new TimeOnly(10, 30, 15, 250)),
		(typeof(TimeOnly), "10:30:15.250000099", new TimeOnly(10, 30, 15, 250)),   // Go and Java write 9 digits
		(typeof(TimeOnly), "24:00", new TimeOnly(0, 0)),
		(typeof(TimeOnly), "9:30", null),
		(typeof(TimeOnly), "10:30 AM", null),
		(typeof(TimeOnly), " 10:30", null),

		// a moment: the offset is kept as sent, and without one it is UTC, not the server's time zone
		(typeof(DateTimeOffset), "2026-07-16T10:30", Moment(0)),
		(typeof(DateTimeOffset), "2026-07-16T10:30:00.0000000", Moment(0)),
		(typeof(DateTimeOffset), "2026-07-16T10:30Z", Moment(0)),
		(typeof(DateTimeOffset), "2026-07-16T10:30+05:00", Moment(5)),
		(typeof(DateTimeOffset), "2026-07-16T10:30+05", Moment(5)),
		(typeof(DateTimeOffset), "2026-07-16T10:30:00+05", Moment(5)),
		(typeof(DateTimeOffset), "2026-07-16T10:30:00.000000099Z", Moment(0)),   // Go and Java write 9 digits
		(typeof(DateTimeOffset), "2026-07-16T10:30:00.000000099+05:00", Moment(5)),
		(typeof(DateTimeOffset), "2026-07-16T10:30:00.000000099", Moment(0)),
		(typeof(DateTimeOffset), "2026-07-16T10:30:00.0000000x9Z", null),
		(typeof(DateTimeOffset), "2026-07-16", null),   // a date is not a moment
		(typeof(DateTimeOffset), "07/16/2026", null),
		(typeof(DateTimeOffset), "10:30", null),   // not today at 10:30
		(typeof(DateTimeOffset), "2026-07-16 10:30", null),
		(typeof(DateTimeOffset), " 2026-07-16T10:30", null),

		// a clock reading: no zone stays that way, and a zone is converted to UTC, never to the server's time zone
		(typeof(DateTime), "2026-07-16T10:30", Clock(10, 30, DateTimeKind.Unspecified)),
		(typeof(DateTime), "2026-07-16T10:30:00.0000000", Clock(10, 30, DateTimeKind.Unspecified)),
		(typeof(DateTime), "2026-07-16T10:30Z", Clock(10, 30, DateTimeKind.Utc)),
		(typeof(DateTime), "2026-07-16T10:30+05:00", Clock(5, 30, DateTimeKind.Utc)),
		(typeof(DateTime), "2026-07-16T10:30:00.000000099Z", Clock(10, 30, DateTimeKind.Utc)),
		(typeof(DateTime), "2026-07-16", Clock(0, 0, DateTimeKind.Unspecified)),   // <input type="date">
		(typeof(DateTime), "07/16/2026", null),
		(typeof(DateTime), "10:30", null),
		(typeof(DateTime), " 2026-07-16T10:30", null),

		(typeof(string), " a,b ", " a,b ")
	];

	private static DateTimeOffset Moment(int offsetHours) =>
		new(2026, 7, 16, 10, 30, 0, TimeSpan.FromHours(offsetHours));

	private static DateTime Clock(int hour, int minute, DateTimeKind kind) =>
		new(2026, 7, 16, hour, minute, 0, kind);

	/// <summary>
	/// Reads text as each type through one binder: the value, or null if the binder refuses the text.
	/// </summary>
	private interface IBinder
	{
		Task<object?> Read<T>(string text)
			where T : IParsable<T>;
	}

	private static Task<object?> Read(IBinder binder, Type type, string text) =>
		type switch
		{
			_ when type == typeof(int) => binder.Read<int>(text),
			_ when type == typeof(long) => binder.Read<long>(text),
			_ when type == typeof(short) => binder.Read<short>(text),
			_ when type == typeof(uint) => binder.Read<uint>(text),
			_ when type == typeof(decimal) => binder.Read<decimal>(text),
			_ when type == typeof(double) => binder.Read<double>(text),
			_ when type == typeof(float) => binder.Read<float>(text),
			_ when type == typeof(Guid) => binder.Read<Guid>(text),
			_ when type == typeof(bool) => binder.Read<bool>(text),
			_ when type == typeof(DateOnly) => binder.Read<DateOnly>(text),
			_ when type == typeof(TimeOnly) => binder.Read<TimeOnly>(text),
			_ when type == typeof(DateTimeOffset) => binder.Read<DateTimeOffset>(text),
			_ when type == typeof(DateTime) => binder.Read<DateTime>(text),
			_ when type == typeof(string) => binder.Read<string>(text),
			_ => throw new ArgumentOutOfRangeException(nameof(type), type, "Add the type to Read.")
		};

	private static object? ValueOf<T>(Result<T> result) =>
		result is Ok<T>(var value) ? value : null;

	private static object? FirstOf<T>(ImmutableArray<T> values) =>
		values is [var first, ..] ? first : null;

	private sealed class QueryBinder : IBinder
	{
		public Task<object?> Read<T>(string text) where T : IParsable<T> =>
			Task.FromResult(ValueOf(NewReq(query: $"?v={Uri.EscapeDataString(text)}").Query<T>("v")));
	}

	private sealed class QueryAllBinder : IBinder
	{
		public Task<object?> Read<T>(string text) where T : IParsable<T> =>
			Task.FromResult(FirstOf(NewReq(query: $"?v={Uri.EscapeDataString(text)}").QueryAll<T>("v")));
	}

	private sealed class HeaderBinder : IBinder
	{
		public Task<object?> Read<T>(string text) where T : IParsable<T> =>
			Task.FromResult(ValueOf(NewReqWithHeaders(("X-V", text)).Header<T>("X-V")));
	}

	private sealed class CookieBinder : IBinder
	{
		public Task<object?> Read<T>(string text) where T : IParsable<T> =>
			Task.FromResult(ValueOf(NewReqWithHeaders(("Cookie", $"v={Uri.EscapeDataString(text)}")).Cookie<T>("v")));
	}

	private sealed class ClaimBinder : IBinder
	{
		public Task<object?> Read<T>(string text) where T : IParsable<T> =>
			Task.FromResult(ValueOf(NewReqWithClaims(new Claim("v", text)).Claim<T>("v")));
	}

	private sealed class ClaimAllBinder : IBinder
	{
		public Task<object?> Read<T>(string text) where T : IParsable<T> =>
			Task.FromResult(NewReqWithClaims(new Claim("v", text)).ClaimAll<T>("v") is Ok<ImmutableArray<T>>(var x) ? FirstOf(x) : null);
	}

	private sealed class FormFieldBinder : IBinder
	{
		public async Task<object?> Read<T>(string text) where T : IParsable<T> =>
			ValueOf(await NewReq(Form, $"v={Uri.EscapeDataString(text)}").Form<T>("v"));
	}

	private sealed class FormAllBinder : IBinder
	{
		public async Task<object?> Read<T>(string text) where T : IParsable<T> =>
			await NewReq(Form, $"v={Uri.EscapeDataString(text)}").FormAll<T>("v") is Ok<ImmutableArray<T>>(var x) ? FirstOf(x) : null;
	}

	private sealed class WholeFormBinder : IBinder
	{
		public async Task<object?> Read<T>(string text) where T : IParsable<T> =>
			await NewReq(Form, $"v={Uri.EscapeDataString(text)}").Form<ValueDto<T>>() is Ok<ValueDto<T>>(var dto) ? dto.V : null;
	}

	private static readonly ImmutableDictionary<string, IBinder> Binders =
		ImmutableDictionary.CreateRange<string, IBinder>([
			new("Query", new QueryBinder()),
			new("QueryAll", new QueryAllBinder()),
			new("Header", new HeaderBinder()),
			new("Cookie", new CookieBinder()),
			new("Claim", new ClaimBinder()),
			new("ClaimAll", new ClaimAllBinder()),
			new("Form field", new FormFieldBinder()),
			new("FormAll", new FormAllBinder()),
			new("Whole form", new WholeFormBinder())
		]);

	/// <summary>
	/// Round-trip text, because equality ignores a <see cref="DateTimeOffset"/>'s offset and a <see cref="DateTime"/>'s kind.
	/// </summary>
	private static object? Exact(object? value) =>
		value is DateTime or DateTimeOffset
			? ((IFormattable)value).ToString("O", CultureInfo.InvariantCulture)
			: value;

	public static TheoryData<string, string, string> BinderRows =>
		[.. from binder in Binders.Keys.Order(StringComparer.Ordinal)
			from row in Rows
			select (binder, row.Type.Name, row.Text)];

	private static (Type Type, object? Expected) Find(string type, string text)
	{
		var row = Rows.Single(r => r.Type.Name == type && r.Text == text);
		return (row.Type, row.Expected);
	}

	[Theory]
	[MemberData(nameof(BinderRows))]
	public async Task Every_Binder_Reads_Text_The_Same_Way(string binder, string typeName, string text)
	{
		// Arrange
		var (type, expected) = Find(typeName, text);

		// Act
		var result = await Read(Binders[binder], type, text);

		// Assert
		Assert.Equal(Exact(expected), Exact(result));
	}

	/// <summary>
	/// The route param type for each type that has one built in.
	/// </summary>
	private static readonly ImmutableDictionary<Type, string> ParamNames =
		ImmutableDictionary.CreateRange<Type, string>([
			new(typeof(int), "int"),
			new(typeof(long), "long"),
			new(typeof(decimal), "decimal"),
			new(typeof(double), "double"),
			new(typeof(Guid), "guid"),
			new(typeof(bool), "bool"),
			new(typeof(DateOnly), "dateonly"),
			new(typeof(TimeOnly), "timeonly"),
			new(typeof(DateTimeOffset), "datetime"),
			new(typeof(string), "string")
		]);

	public static TheoryData<string, string> RouteRows =>
		[.. from row in Rows
			where ParamNames.ContainsKey(row.Type)
			select (row.Type.Name, row.Text)];

	[Theory]
	[MemberData(nameof(RouteRows))]
	public void Route_Params_Read_Text_As_Binders_Do(string typeName, string text)
	{
		// Arrange
		var (type, expected) = Find(typeName, text);
		var param = new ParamTypes().Get(ParamNames[type]);

		// Act
		var result = param.TryParse(text, out var value) ? value : null;

		// Assert
		Assert.Equal(Exact(expected), Exact(result));
	}

	[Fact]
	public async Task Http_Date_Is_Read_Only_From_A_Header()
	{
		// Arrange
		// RFC 9110 writes If-Modified-Since and other header dates this way; nothing else does
		var expected = new DateTimeOffset(2026, 10, 21, 7, 28, 0, TimeSpan.Zero);

		// Act
		var header = await Binders["Header"].Read<DateTimeOffset>(HttpDate);
		var others = await Task.WhenAll(Binders.Where(b => b.Key != "Header").Select(b => b.Value.Read<DateTimeOffset>(HttpDate)));

		// Assert
		Assert.Equal(expected, header);
		Assert.All(others, Assert.Null);
	}

	/// <summary>
	/// A type Merlin doesn't know, which allows spaces.
	/// </summary>
	private sealed record class Code(string Value) : IParsable<Code>
	{
		public static Code Parse(string s, IFormatProvider? provider) =>
			TryParse(s, provider, out var code) ? code : throw new FormatException();

		public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, [MaybeNullWhen(false)] out Code result)
		{
			result = s is null ? null : new(s.Trim());
			return result is not null;
		}
	}

	[Fact]
	public async Task Other_Types_Use_Their_Own_Parser()
	{
		// Arrange
		// the whole-form binder is left out: it needs a JSON converter for the type
		var binders = Binders.Where(b => b.Key != "Whole form").Select(b => b.Value);

		// Act
		var results = await Task.WhenAll(binders.Select(b => b.Read<Code>(" abc ")));

		// Assert
		Assert.All(results, x => Assert.Equal(new Code("abc"), x));
	}

	/// <summary>
	/// Dates in the shapes a form type can hold them.
	/// </summary>
	[Fact]
	public async Task Whole_Form_Reads_Optional_Repeated_And_Nested_Dates_The_Same_Way()
	{
		// Arrange
		var req = NewReq(Form, "nullable=2026-07-16T10:30&maybe=2026-07-16T10:30&all=2026-07-16T10:30&all=2026-07-16T10:30%2B05:00&nested.v=2026-07-16T10:30");

		// Act
		var result = await req.Form<DatesDto>();

		// Assert
		var dates = result.AssertOk();
		Assert.Equal(Exact(Moment(0)), Exact(dates.Nullable));
		Assert.Equal(Exact(Moment(0)), Exact(dates.Maybe.AssertSome()));
		Assert.Equal([Exact(Moment(0)), Exact(Moment(5))], (dates.All ?? []).Select(x => Exact(x)));
		Assert.Equal(Exact(Moment(0)), Exact(dates.Nested?.V));
	}

	[Fact]
	public async Task Whole_Form_Names_A_Field_With_An_Invalid_Date()
	{
		// Arrange
		var req = NewReq(Form, "nested.v=2026-07-16");

		// Act
		var result = await req.Form<DatesDto>();

		// Assert
		result.AssertFailure("Form field {Name} is not valid.", "nested.v");
	}
}
