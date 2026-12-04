// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Wrap;

namespace Merlin.Routes;

public sealed partial class Router
{
	private Maybe<string> basePath;

	public void Base(string path)
	{
		// routes cannot be added once the application has started
		EnsureUnlocked();

		// group names must be unique
		if (basePath is not None)
		{
			throw new InvalidOperationException($"Base Path has already been set: '{path}'.");
		}

		basePath = Trim(path);
	}
}
