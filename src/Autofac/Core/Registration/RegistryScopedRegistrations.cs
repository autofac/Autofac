// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace Autofac.Core.Registration;

/// <summary>
/// The registrations a source made for each registry it serves, so that every service sharing a
/// component gets the same registration (issue #1500).
/// </summary>
/// <typeparam name="TKey">What identifies a registration within one registry.</typeparam>
/// <remarks>
/// Keyed weakly on the registration accessor a registry passes to its sources. A registry's
/// registrations therefore live only as long as it does, and a source used by several registries keeps
/// theirs apart. A registry passes a new accessor for each inquiry made before it is complete, so
/// registrations made while its configuration can still change are not kept.
/// </remarks>
internal sealed class RegistryScopedRegistrations<TKey>
    where TKey : notnull
{
    private readonly ConditionalWeakTable<object, ConcurrentDictionary<TKey, IComponentRegistration>> _byRegistry = new();

    /// <summary>
    /// Gets the registration made for a key in a registry, making it the first time.
    /// </summary>
    /// <param name="registrationAccessor">The accessor the registry passed to the source.</param>
    /// <param name="key">What identifies the registration.</param>
    /// <param name="create">Makes the registration.</param>
    /// <returns>The registration for every service that shares it.</returns>
    public IComponentRegistration GetOrAdd(object registrationAccessor, TKey key, Func<TKey, IComponentRegistration> create)
    {
        var registrations = _byRegistry.GetValue(registrationAccessor, static _ => new ConcurrentDictionary<TKey, IComponentRegistration>());

        // A registration that loses a race is never added to a registry, so nothing disposes it.
        return registrations.GetOrAdd(key, create);
    }
}
