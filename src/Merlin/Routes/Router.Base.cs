// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Wrap;

namespace Merlin.Routes;

public sealed partial class Router
{
	private Maybe<string> basePath;

	public Router Base(string basePath)
	{
		// routes cannot be added once the application has started
		EnsureUnlocked();

		// base path can only be set once
		if (this.basePath is not None)
		{
			throw new InvalidOperationException($"Base Path has already been set: '{basePath}'.");
		}

		this.basePath = Trim(basePath);

		return this;
	}
}
