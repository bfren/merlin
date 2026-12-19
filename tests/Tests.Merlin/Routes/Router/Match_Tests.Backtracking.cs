// Merlin: Unit Tests
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Diagnostics.CodeAnalysis;
using Merlin.Domain;
using Merlin.Routes.Matching;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin.Routes.Router_Tests;

public partial class Match_Tests
{
	/// <summary>
	/// The worst case for backtracking (issue #56): every segment parses as every sibling param type, so the walk
	/// goes down every branch before it finds the route or gives up. Each node in a trie is reached by one path only,
	/// so one walk tries each param node at most once: the cost grows with the routes mapped, not exponentially with
	/// the path. Only routes made to overlap at every level get slow: a table of 20 ordinary routes misses in 0.4 µs
	/// (PR #70).
	/// </summary>
	public class Backtracking
	{
		/// <summary>
		/// Counts parser calls. One counter per thread: Match is synchronous, and tests run in parallel.
		/// </summary>
		private static class Parses
		{
			[ThreadStatic]
			public static int Count;
		}

		/// <summary>
		/// A param type that accepts any segment and counts the call; <typeparamref name="TTag"/> makes each
		/// closed type a different param type.
		/// </summary>
		private sealed record class Counted<TTag> : ISpanParsable<Counted<TTag>>
		{
			public static Counted<TTag> Parse(string s, IFormatProvider? provider) =>
				new();

			public static Counted<TTag> Parse(ReadOnlySpan<char> s, IFormatProvider? provider) =>
				new();

			public static bool TryParse([NotNullWhen(true)] string? s, IFormatProvider? provider, [MaybeNullWhen(false)] out Counted<TTag> result) =>
				TryParse(s.AsSpan(), provider, out result);

			public static bool TryParse(ReadOnlySpan<char> s, IFormatProvider? provider, [MaybeNullWhen(false)] out Counted<TTag> result)
			{
				Parses.Count++;
				result = new();
				return true;
			}
		}

		private sealed class A;

		private sealed class B;

		private sealed class C;

		/// <summary>
		/// Sibling param types, tried in this order (by priority).
		/// </summary>
		private static readonly string[] TypeNames =
			["a", "b", "c"];

		/// <summary>
		/// Every template with <paramref name="depth"/> params, each one any of the types, e.g. <c>/{p0:a}/{p1:c}</c>.
		/// </summary>
		private static IEnumerable<string> Templates(int depth) =>
			depth == 0
				? [""]
				: from t in Templates(depth - 1)
				  from type in TypeNames
				  select $"{t}/{{p{depth - 1}:{type}}}";

		/// <summary>
		/// The number of param nodes in a full trie: k + k^2 + ... + k^depth.
		/// </summary>
		private static int ParamNodes(int depth) =>
			Enumerable.Range(1, depth).Sum(d => (int)Math.Pow(TypeNames.Length, d));

		/// <summary>
		/// A router with every template of <paramref name="depth"/> params ending <c>/stop</c>, and the last one tried
		/// (all <c>c</c>) ending <c>/end</c> too, so a path ending <c>/end</c> matches only after every other branch.
		/// </summary>
		private static (Router router, HandlerAsync last) Full(int depth)
		{
			var router = new Router();
			router.Types.Add<Counted<A>>("a", 1);
			router.Types.Add<Counted<B>>("b", 2);
			router.Types.Add<Counted<C>>("c", 3);

			foreach (var t in Templates(depth))
			{
				router.Map($"{t}/stop").Get(NewHandler());
			}

			var last = NewHandler();
			var lastTemplate = string.Concat(Enumerable.Range(0, depth).Select(i => $"/{{p{i}:c}}"));
			router.Map($"{lastTemplate}/end").Get(last);

			router.Lock(Sp, new ServiceCollection());
			Parses.Count = 0;
			return (router, last);
		}

		private static string Path(int depth, string last) =>
			string.Concat(Enumerable.Range(0, depth).Select(_ => $"/{Rnd.Str}")) + $"/{last}";

		[Theory]
		[InlineData(1)]
		[InlineData(2)]
		[InlineData(3)]
		[InlineData(4)]
		public void Last_Branch_Match_Tries_Each_Param_Node_Once(int depth)
		{
			// Arrange
			var (router, last) = Full(depth);

			// Act
			var result = router.Match(Method.Get, Path(depth, "end"));

			// Assert
			Assert.Same(last, Assert.IsType<Matched>(result).Handler.Value);
			Assert.Equal(ParamNodes(depth), Parses.Count);
		}

		// a miss walks the method's trie once: the search for allowed methods (for 405) skips the method already tried

		[Theory]
		[InlineData(1)]
		[InlineData(2)]
		[InlineData(3)]
		[InlineData(4)]
		public void Not_Found_Walks_Trie_Once(int depth)
		{
			// Arrange
			var (router, _) = Full(depth);

			// Act
			var result = router.Match(Method.Get, Path(depth, Rnd.Str));

			// Assert
			Assert.IsType<NotFound>(result);
			Assert.Equal(ParamNodes(depth), Parses.Count);
		}

		[Fact]
		public void Head_Not_Found_Walks_Get_Trie_Once()
		{
			// Arrange
			var (router, _) = Full(3);

			// Act
			var result = router.Match(Method.Head, Path(3, Rnd.Str));

			// Assert
			Assert.IsType<NotFound>(result);
			Assert.Equal(ParamNodes(3), Parses.Count);
		}
	}
}
