// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Core.Registration;

/// <summary>
/// Pulls registrations from another component registry.
/// Excludes most auto-generated registrations - currently has issues with
/// collection registrations.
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

    /// <summary>
    /// Gets a value indicating whether components are adapted from the same logical scope.
    /// In this case because the components that are adapted do not come from the same
    /// logical scope, we must return false to avoid duplicating them.
    /// </summary>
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

        // Taking the registrations as a list means a service with none there needs no iterator to
        // wrap them, and enumerating them doesn't box an enumerator.
        var registrations = registry is ComponentRegistry componentRegistry
            ? componentRegistry.RegistrationsOrEmptyFor(service)
            : new List<IComponentRegistration>(registry.RegistrationsFor(service));

        return registrations.Count == 0 ? Array.Empty<IComponentRegistration>() : WrapRegistrations(service, registrations);
    }

    private static IEnumerable<IComponentRegistration> WrapRegistrations(Service service, IReadOnlyList<IComponentRegistration> registrations)
    {
        // Issue #272: Taking from the registry the following registrations:
        //   - non-adapting own registrations: wrap them with ExternalComponentRegistration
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
