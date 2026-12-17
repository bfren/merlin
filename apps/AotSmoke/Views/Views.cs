// Merlin: Test Apps
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Plume;
using Wrap;

namespace AotSmoke;

internal static partial class Views
{
	[Template("page")]
	internal static partial Html Page(string title, Item[] items, Maybe<int> total, Maybe<string> note);

	[Template("row.plume")]
	private static partial Html Row(Item item);
}
