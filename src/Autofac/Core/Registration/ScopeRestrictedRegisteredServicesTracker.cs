// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Collections.Concurrent;
using Autofac.Core.Lifetime;

namespace Autofac.Core.Registration;

/// <summary>
/// A <see cref="IRegisteredServicesTracker" /> where the singletons are scoped with the provided <see cref="IComponentLifetime" />.
/// </summary>
internal sealed class ScopeRestrictedRegisteredServicesTracker : DefaultRegisteredServicesTracker
{
    // A child scope's registry adds services while the scope's configuration action registers
    // components, before the scope is shared. After that it adds a service only when a lookup first
    // needs it, either the service looked up or another service of a registration a source provides.
    // So one lock serves it instead of the lock per processor a default ConcurrentDictionary
    // allocates. Reads take no lock either way. The capacity is the ConcurrentDictionary default.
    private const int ChildScopeConcurrencyLevel = 1;

    private const int DefaultCapacity = 31;

    private readonly IComponentLifetime _restrictedRootScopeLifetime;

    /// <summary>
    /// The wrapper made for each registration that several services share, so every one of them gets
    /// the same component. Created when the first is needed.
    /// </summary>
    private ConcurrentDictionary<IComponentRegistration, IComponentRegistration>? _sharedRestrictions;

    /// <summary>
    /// Initializes a new instance of the <see cref="ScopeRestrictedRegisteredServicesTracker"/> class.
    /// </summary>
    /// <param name="restrictedRootScopeLifetime">The scope to which registrations are restricted.</param>
    internal ScopeRestrictedRegisteredServicesTracker(IComponentLifetime restrictedRootScopeLifetime)
        : base(new ConcurrentDictionary<Service, ServiceRegistrationInfo>(ChildScopeConcurrencyLevel, DefaultCapacity))
    {
        _restrictedRootScopeLifetime = restrictedRootScopeLifetime;
    }

    /// <inheritdoc/>
    private protected override IComponentRegistration AdaptRegistration(IComponentRegistration registration, bool isShared)
    {
        if (registration.Lifetime is not RootScopeLifetime || registration is ExternalComponentRegistration)
        {
            return registration;
        }

        if (!isShared)
        {
            return Restrict(registration);
        }

        var restrictions = _sharedRestrictions;
        if (restrictions is null)
        {
            restrictions = new ConcurrentDictionary<IComponentRegistration, IComponentRegistration>();
            restrictions = Interlocked.CompareExchange(ref _sharedRestrictions, restrictions, null) ?? restrictions;
        }

        // A wrapper that loses the race is never registered, so nothing needs to dispose it.
        return restrictions.GetOrAdd(registration, Restrict);
    }

#pragma warning disable CA2000 // Dispose objects before losing scope
    private IComponentRegistration Restrict(IComponentRegistration registration)
        => new ComponentRegistrationLifetimeDecorator(registration, _restrictedRootScopeLifetime);
#pragma warning restore CA2000 // Dispose objects before losing scope
}
