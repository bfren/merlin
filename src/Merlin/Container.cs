// Merlin: Web Framework for .NET
// Copyright (c) bfren - licensed under https://mit.bfren.dev/2022

using System;
using Microsoft.Extensions.DependencyInjection;
using Wrap;
using Wrap.Extensions;

namespace Merlin;

/// <summary>
/// The services a <see cref="Domain.HandlerFactory"/> can use: registered singletons only, resolved once when the router is locked at startup.
/// </summary>
/// <remarks>
/// A service is resolved only if its last registration is a singleton. A closed generic such as <c>ILogger&lt;T&gt;</c>
/// uses its own registration if it has one, and otherwise its open definition's. Anything else throws, so the mistake
/// fails startup. That covers scoped and transient services, because the handler would keep one instance for good. It
/// also covers unregistered types, including the services the DI container provides for itself (such as
/// <c>IServiceProvider</c> and <c>IServiceScopeFactory</c>), which would get around the check.
/// <c>IEnumerable&lt;T&gt;</c> and keyed services are not supported.
/// </remarks>
// doesn't implement IServiceProvider, so that the root provider never reaches handler code
internal sealed class Container
{
	private readonly IServiceProvider provider;

	private readonly IServiceCollection services;

	/// <summary>
	/// Create a container over the application's services.
	/// </summary>
	/// <param name="provider">The application's root service provider.</param>
	/// <param name="services">The application's service registrations, used to check each service's lifetime.</param>
	public Container(IServiceProvider provider, IServiceCollection services) =>
		(this.provider, this.services) = (provider, services);

	/// <summary>
	/// Get a singleton service.
	/// </summary>
	/// <typeparam name="T">Service type.</typeparam>
	/// <returns>The service.</returns>
	/// <exception cref="InvalidOperationException">The service is not registered, or is registered as scoped or transient.</exception>
	public T Get<T>()
		where T : notnull =>
		Registration(typeof(T)) switch
		{
			Some<ServiceDescriptor>({ Lifetime: ServiceLifetime.Singleton }) =>
				provider.GetRequiredService<T>(),

			Some<ServiceDescriptor>(var d) =>
				throw new InvalidOperationException($"{typeof(T).Name} is {d.Lifetime}: handler factories can only resolve singletons."),

			_ =>
				throw new InvalidOperationException($"{typeof(T).Name} is not registered: handler factories can only resolve registered singletons.")
		};

	// a closed generic such as ILogger<T> is registered by its open definition, ILogger<>
	private Maybe<ServiceDescriptor> Registration(Type type) =>
		services.LastOrNone(d => d.ServiceType == type) switch
		{
			Some<ServiceDescriptor>(var d) =>
				d,

			_ when type.IsConstructedGenericType =>
				services.LastOrNone(d => d.ServiceType == type.GetGenericTypeDefinition()),

			_ =>
				M.None
		};
}
