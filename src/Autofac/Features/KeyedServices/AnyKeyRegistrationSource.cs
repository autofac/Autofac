// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Activators.Delegate;
using Autofac.Core.Registration;
using Autofac.Util;

namespace Autofac.Features.KeyedServices;

/// <summary>
/// Provides fallback registrations for keyed services that can be satisfied by <see cref="KeyedService.AnyKey"/>.
/// </summary>
/// <remarks>
/// Adapters are created per registry, never cached and shared. The registry an adapter goes
/// into builds its pipeline and disposes it, and the adapter has to target the any-key
/// registration visible in that registry - both of which differ per scope (issue #1497).
/// </remarks>
internal sealed class AnyKeyRegistrationSource : IRegistrationSource
{
    /// <inheritdoc/>
    public bool IsAdapterForIndividualComponents => true;

    /// <inheritdoc/>
    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        if (service == null)
        {
            throw new ArgumentNullException(nameof(service));
        }

        if (registrationAccessor == null)
        {
            throw new ArgumentNullException(nameof(registrationAccessor));
        }

        if (service is not KeyedService keyedService ||
            KeyedService.IsAnyKey(keyedService.ServiceKey) ||
            keyedService.ServiceType.IsCollectionServiceType())
        {
            return Enumerable.Empty<IComponentRegistration>();
        }

        // If there are already specific registrations for this key, do nothing. Issue #1500: this
        // source's own adapters don't count, because a query stopped by a deadlock may have added
        // some, and it is queried again to add the rest.
        if (registrationAccessor(service).Any(r => !r.Registration.Metadata.ContainsKey(MetadataKeys.AnyKeyAdapter)))
        {
            return Enumerable.Empty<IComponentRegistration>();
        }

        var anyKeyService = new KeyedService(KeyedService.AnyKey, keyedService.ServiceType);
        var anyKeyRegistrations = registrationAccessor(anyKeyService).ToArray();

        if (anyKeyRegistrations.Length == 0)
        {
            return Enumerable.Empty<IComponentRegistration>();
        }

        var adapters = new IComponentRegistration[anyKeyRegistrations.Length];
        for (var i = 0; i < anyKeyRegistrations.Length; i++)
        {
            adapters[i] = CreateAdapterRegistration(anyKeyRegistrations[i], keyedService);
        }

        return adapters;
    }

    private static ComponentRegistration CreateAdapterRegistration(ServiceRegistration anyKeyRegistration, KeyedService requestedService)
    {
        var metadata = new Dictionary<string, object?>(anyKeyRegistration.Registration.Metadata)
        {
            [MetadataKeys.AnyKeyAdapter] = true,
        };

        ComponentRegistration? adapterRegistration = null;

        var activator = new DelegateActivator(
            requestedService.ServiceType,
            (c, p) =>
            {
                var request = new ResolveRequest(
                    new KeyedService(KeyedService.AnyKey, requestedService.ServiceType),
                    anyKeyRegistration,
                    p,
                    adapterRegistration);

                return c.ResolveComponent(request);
            });

        adapterRegistration = new ComponentRegistration(
            Guid.NewGuid(),
            activator,
            anyKeyRegistration.Registration.Lifetime,
            anyKeyRegistration.Registration.Sharing,
            anyKeyRegistration.Registration.Ownership,
            new[] { requestedService },
            metadata,
            anyKeyRegistration.Registration);

        return adapterRegistration;
    }
}
