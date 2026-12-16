// Merlin: Test Apps
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Plume;

namespace AotSmoke;

internal static partial class Views
{
	[Template("page")]
	internal static partial Html Page(string title, Item[] items);

	[Template("row.plume")]
	private static partial Html Row(Item item);
}
