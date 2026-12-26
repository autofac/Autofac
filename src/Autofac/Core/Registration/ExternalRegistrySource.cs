// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Core.Registration;

/// <summary>
/// Gives a child scope the registrations in a registry above it, except those that adapters made there,
/// which the child's adapters make again for it.
/// </summary>
[SuppressMessage("Microsoft.ApiDesignGuidelines", "CA2213", Justification = "The creator of the component registry is responsible for disposal.")]
internal sealed class ExternalRegistrySource : IRegistrationSource
{
    private readonly IComponentRegistry _registry;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExternalRegistrySource"/> class.
    /// </summary>
    /// <param name="registry">Component registry to pull registrations from.</param>
    public ExternalRegistrySource(IComponentRegistry registry)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
    }

    /// <summary>
    /// Gets the registry this source pulls registrations from.
    /// </summary>
    public IComponentRegistry Registry => _registry;

    /// <inheritdoc/>
    public bool IsAdapterForIndividualComponents => false;

    /// <summary>
    /// Retrieve registrations for an unregistered service, to be used
    /// by the container.
    /// </summary>
    /// <param name="service">The service that was requested.</param>
    /// <param name="registrationAccessor">A function that will return existing registrations for a service.</param>
    /// <returns>Registrations providing the service.</returns>
    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        return RegistrationsFrom(_registry, service);
    }

    /// <summary>
    /// Gets what a child scope takes from a registry for a service.
    /// </summary>
    /// <param name="registry">The registry to pull registrations from.</param>
    /// <param name="service">The service that was requested.</param>
    /// <returns>The registrations, wrapped for the child scope.</returns>
    internal static IEnumerable<IComponentRegistration> RegistrationsFrom(IComponentRegistry registry, Service service)
    {
        // Issue #475: This method was refactored significantly to handle
        // registrations made on the fly in parent lifetime scopes to correctly
        // pass to child lifetime scopes.

        // Issue #1554: Only a scope's start looks this service up, and each scope starts just its own
        // components. Every RegisterInstance offers it, so passing it down costs a wrapper per instance.
        if (service is AutoActivateService)
        {
            return Array.Empty<IComponentRegistration>();
        }

        // Taking the registrations as a list means a service with none there needs no iterator to
        // wrap them, and enumerating them doesn't box an enumerator.
        var registrations = registry is ComponentRegistry componentRegistry
            ? componentRegistry.RegistrationsOrEmptyFor(service)
            : new List<IComponentRegistration>(registry.RegistrationsFor(service));

        return registrations.Count == 0 ? Array.Empty<IComponentRegistration>() : WrapRegistrations(service, registrations);
    }

    private static IEnumerable<IComponentRegistration> WrapRegistrations(Service service, IReadOnlyList<IComponentRegistration> registrations)
    {
        // Issue #272: Skip what adapters made, because the child's adapters make it again. An external
        // registration targets another registration, but it came from a registry further up, not an adapter.
        for (var i = 0; i < registrations.Count; i++)
        {
            var registration = registrations[i];
            if (registration is ExternalComponentRegistration || !registration.IsAdapting())
            {
                yield return new ExternalComponentRegistration(service, registration);
            }
        }
    }
}
