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
    /// Initializes a new instance of the <see cref="ScopeRestrictedRegisteredServicesTracker"/> class.
    /// </summary>
    /// <param name="restrictedRootScopeLifetime">The scope to which registrations are restricted.</param>
    internal ScopeRestrictedRegisteredServicesTracker(IComponentLifetime restrictedRootScopeLifetime)
        : base(new ConcurrentDictionary<Service, ServiceRegistrationInfo>(ChildScopeConcurrencyLevel, DefaultCapacity))
    {
        _restrictedRootScopeLifetime = restrictedRootScopeLifetime;
    }

    /// <inheritdoc/>
    private protected override void AddRegistration(IComponentRegistration registration, bool preserveDefaults, IRegistrationSource? originatingSource, List<Service>? heldFor)
    {
        if (registration == null)
        {
            throw new ArgumentNullException(nameof(registration));
        }

        var toRegister = registration;

        if (registration.Lifetime is RootScopeLifetime && registration is not ExternalComponentRegistration)
        {
#pragma warning disable CA2000 // Dispose objects before losing scope
            toRegister = new ComponentRegistrationLifetimeDecorator(registration, _restrictedRootScopeLifetime);
#pragma warning restore CA2000 // Dispose objects before losing scope
        }

        base.AddRegistration(toRegister, preserveDefaults, originatingSource, heldFor);
    }
}
