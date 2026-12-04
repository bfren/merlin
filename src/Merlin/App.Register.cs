// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;

namespace Merlin;

public sealed partial class App
{
	/// <summary>
	/// Register a class as a singleton, so an endpoint class route (e.g. <c>Get&lt;T&gt;(e => e.Get)</c>) can resolve it.
	/// </summary>
	/// <remarks>
	/// The same as <c>Builder.Services.AddSingleton&lt;T&gt;()</c>. Endpoint classes are resolved once, at startup, so they must be singletons.
	/// </remarks>
	/// <typeparam name="T">Service type, created by the container from its public constructor.</typeparam>
	/// <returns>The application's service collection, to add more services.</returns>
	public IServiceCollection Register<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] T>()
		where T : class =>
		Builder.Services
			.AddSingleton<T>();

	/// <summary>
	/// Register an implementation of a service as a singleton, so an endpoint class route can resolve it as either type.
	/// </summary>
	/// <remarks>
	/// Registers <typeparamref name="TImplementation"/> as a singleton, and <typeparamref name="TService"/> as a singleton
	/// that returns the same instance, so <c>Get&lt;TService&gt;</c> and <c>Get&lt;TImplementation&gt;</c> share one object.
	/// Endpoint classes are resolved once, at startup, so they must be singletons.
	/// </remarks>
	/// <typeparam name="TService">Service type, e.g. an interface.</typeparam>
	/// <typeparam name="TImplementation">Implementation type, created by the container from its public constructor.</typeparam>
	/// <returns>The application's service collection, to add more services.</returns>
	public IServiceCollection Register<TService, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TImplementation>()
		where TService : class
		where TImplementation : class, TService
	{
		// only add service factory if they are not of the same type 
		if (typeof(TService) != typeof(TImplementation))
		{
			_ = Builder.Services.AddSingleton<TService, TImplementation>(s => s.GetRequiredService<TImplementation>());
		}

		// register the implementation type as normal
		return Register<TImplementation>();
	}
}
