// Merlin: Test Apps
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

#if BAD_ROUTE
using Merlin.Extensions;
using Merlin.Replies;
using Merlin.Routes;
using Wrap.Linq;

namespace AotSmoke;

/// <summary>
/// A route whose handler and template disagree, so the app must not build: only run.sh turns this on.
/// </summary>
internal static class BadRoute
{
	internal static void Map(Router router) =>
		router
			.Map("/posts/{id:int}")
				.Get(req => from id in req.Route<Guid>("id")
							from reply in Reply.Text(id.ToString())
							select reply);
}
#endif
