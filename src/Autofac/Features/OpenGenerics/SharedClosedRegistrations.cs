// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Collections.Concurrent;
using Autofac.Core;

namespace Autofac.Features.OpenGenerics;

/// <summary>
/// The closed registration an open generic source made for each service of a closed set, so every
/// service of the set gets the same component (issue #1500).
/// </summary>
/// <remarks>
/// Only sets of more than one service are kept, and only by sources that are not copied into child
/// scopes, so a registration is never shared between registries. Lookups take no lock; adding a set
/// takes this instance's lock, so a set is added whole and the first registration made for it wins.
/// </remarks>
internal sealed class SharedClosedRegistrations
{
    private readonly ConcurrentDictionary<Service, IComponentRegistration> _byService = new();

    /// <summary>
    /// Gets a source's shared registrations, creating them the first time a set needs them.
    /// </summary>
    /// <param name="shared">The source's field.</param>
    /// <returns>The shared registrations.</returns>
    public static SharedClosedRegistrations For(ref SharedClosedRegistrations? shared)
    {
        var current = Volatile.Read(ref shared);
        if (current is null)
        {
            current = new SharedClosedRegistrations();
            current = Interlocked.CompareExchange(ref shared, current, null) ?? current;
        }

        return current;
    }

    /// <summary>
    /// Gets the registration made for a service, if one was made for a set including it.
    /// </summary>
    /// <param name="service">The requested service.</param>
    /// <param name="registration">The registration.</param>
    /// <returns><see langword="true"/> if a registration was made.</returns>
    public bool TryGet(Service service, [NotNullWhen(returnValue: true)] out IComponentRegistration? registration)
        => _byService.TryGetValue(service, out registration);

    /// <summary>
    /// Keeps a registration for every service it exposes, unless another thread kept one first.
    /// </summary>
    /// <param name="service">The requested service.</param>
    /// <param name="services">The services the registration exposes.</param>
    /// <param name="created">The registration just made.</param>
    /// <returns>The registration to return for <paramref name="service"/>.</returns>
    public IComponentRegistration Share(Service service, Service[] services, IComponentRegistration created)
    {
        lock (_byService)
        {
            if (_byService.TryGetValue(service, out var existing))
            {
                // The losing registration was never added to a registry, so nothing disposes it.
                return existing;
            }

            foreach (var exposed in services)
            {
                _byService.TryAdd(exposed, created);
            }

            return created;
        }
    }
}
