// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using Merlin.Routes.Building;

namespace Merlin.Routes;

public sealed partial class Router
{
	public GroupBuilder Group(string path)
	{
		// routes cannot be added once the application has started
		EnsureUnlocked();

		return new(this, Trim(path));
	}

	internal GroupBuilder Group(string existing, string path) =>
		Group($"{existing}{Sep}{Trim(path)}");
}
