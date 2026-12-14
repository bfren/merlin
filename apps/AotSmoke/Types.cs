// Merlin: Test Apps
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace AotSmoke;

/// <summary>Read as JSON and written back as JSON.</summary>
internal sealed record class Item(string Name, int Count);

/// <summary>Read from a form, with a nested object bound from dotted names.</summary>
internal sealed record class Order(string Name, int Count, Address Address);

/// <summary>Bound from <c>address.city</c>.</summary>
internal sealed record class Address(string City);

/// <summary>A singleton resolved by a handler factory, through Merlin's annotated <c>Register&lt;T&gt;</c>.</summary>
internal sealed class Greeter
{
	public string Greet(string name) =>
		$"Hello, {name}!";
}

/// <summary>Every type the app reads or writes as JSON.</summary>
[JsonSerializable(typeof(Item))]
[JsonSerializable(typeof(Order))]
internal sealed partial class AotJson : JsonSerializerContext;

/// <summary>Completes <paramref name="started"/> with the bound address once the server is listening.</summary>
internal sealed class Started(IServiceProvider sp, TaskCompletionSource<(Uri, IHostApplicationLifetime)> started) : IHostedService
{
	public Task StartAsync(CancellationToken cancellationToken)
	{
		var lifetime = sp.GetRequiredService<IHostApplicationLifetime>();
		_ = lifetime.ApplicationStarted.Register(() =>
		{
			var address = sp.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
			_ = started.TrySetResult((new(address), lifetime));
		});
		return Task.CompletedTask;
	}

	public Task StopAsync(CancellationToken cancellationToken) =>
		Task.CompletedTask;
}
