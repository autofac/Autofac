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
    private readonly bool _isolatedScope;

    /// <summary>
    /// Initializes a new instance of the <see cref="ExternalRegistrySource"/> class.
    /// </summary>
    /// <param name="registry">Component registry to pull registrations from.</param>
    /// <param name="isolatedScope">
    /// Indicates whether queries to the external registry and wrapped with
    /// <see cref="ScopeIsolatedService"/>, to indicate that the destination
    /// registry should not hold on to type information that does not result in a registration.
    /// </param>
    public ExternalRegistrySource(IComponentRegistry registry, bool isolatedScope)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _isolatedScope = isolatedScope;
    }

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
        // Issue #475: This method was refactored significantly to handle
        // registrations made on the fly in parent lifetime scopes to correctly
        // pass to child lifetime scopes.
        var serviceForLookup = service;

        if (_isolatedScope)
        {
            // If we need to isolate services to a particular scope,
            // we wrap the service in ScopeIsolatedService to tell the parent
            // registry not to hold on to any types that don't result in implementations.
            serviceForLookup = new ScopeIsolatedService(service);
        }

        // Taking the registrations as a list means a service with none there needs no iterator to
        // wrap them, and enumerating them doesn't box an enumerator.
        var registrations = _registry is ComponentRegistry registry
            ? registry.RegistrationsOrEmptyFor(serviceForLookup)
            : new List<IComponentRegistration>(_registry.RegistrationsFor(serviceForLookup));

        return registrations.Count == 0 ? Array.Empty<IComponentRegistration>() : WrapRegistrations(service, registrations);
    }

    private static IComponentRegistration[] WrapRegistrations(Service service, IReadOnlyList<IComponentRegistration> registrations)
    {
        // Issue #272: Taking from the registry the following registrations:
        //   - non-adapting own registrations: wrap them with ExternalComponentRegistration
        // Issue #1500: an array, because the registry would otherwise copy an iterator's results into one.
        var wrapped = new IComponentRegistration[registrations.Count];
        var count = 0;
        for (var i = 0; i < registrations.Count; i++)
        {
            var registration = registrations[i];
            if (registration is ExternalComponentRegistration || !registration.IsAdapting())
            {
                wrapped[count++] = new ExternalComponentRegistration(service, registration);
            }
        }

        if (count != wrapped.Length)
        {
            Array.Resize(ref wrapped, count);
        }

        return wrapped;
    }
}
