// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
#if NETCOREAPP1_0_OR_GREATER
using System.Runtime.Loader;
#endif

namespace Autofac.Core.Registration;

/// <summary>
/// Shared closed registrations for collectible services. Unlike
/// <see cref="RegistryScopedRegistrations{TKey}"/>, these entries can be released when a load-context
/// scope ends, so the cache keys do not pin the load context.
/// </summary>
/// <typeparam name="TKey">What identifies a registration within one registry.</typeparam>
internal sealed class CollectibleSharedRegistrations<TKey>
    where TKey : notnull
{
    private readonly ConditionalWeakTable<object, ConcurrentDictionary<TKey, IComponentRegistration>> _byRegistry = new();

    private readonly List<WeakReference<ConcurrentDictionary<TKey, IComponentRegistration>>> _dictionaries = new();

    /// <summary>
    /// Gets the registration made for a key in a registry, making it the first time.
    /// </summary>
    /// <param name="registrationAccessor">The accessor the registry passed to the source.</param>
    /// <param name="key">What identifies the registration.</param>
    /// <param name="create">Makes the registration.</param>
    /// <returns>The registration for every service that shares it.</returns>
    public IComponentRegistration GetOrAdd(object registrationAccessor, TKey key, Func<TKey, IComponentRegistration> create)
    {
        var registrations = _byRegistry.GetValue(registrationAccessor, CreateDictionary);

        // A registration that loses a race is never added to a registry, so nothing disposes it.
        return registrations.GetOrAdd(key, create);
    }

#if NETCOREAPP1_0_OR_GREATER
    /// <summary>
    /// Drops cached registrations whose types come from <paramref name="loadContext"/>.
    /// </summary>
    /// <param name="loadContext">The load context that is ending.</param>
    /// <param name="typesInKey">The types a key holds.</param>
    public void Release(AssemblyLoadContext loadContext, Func<TKey, IEnumerable<Type>> typesInKey)
    {
        lock (_dictionaries)
        {
            foreach (var weakDictionary in _dictionaries)
            {
                if (!weakDictionary.TryGetTarget(out var registrations))
                {
                    continue;
                }

                foreach (var pair in registrations)
                {
                    foreach (var type in typesInKey(pair.Key))
                    {
                        if (TypeBelongsTo(type, loadContext))
                        {
                            registrations.TryRemove(pair.Key, out _);
                            break;
                        }
                    }
                }
            }
        }
    }

    private static bool TypeBelongsTo(Type type, AssemblyLoadContext loadContext)
    {
        if (AssemblyLoadContext.GetLoadContext(type.Assembly) == loadContext)
        {
            return true;
        }

        if (type.HasElementType)
        {
            return TypeBelongsTo(type.GetElementType()!, loadContext);
        }

        if (type.IsGenericType)
        {
            foreach (var argument in type.GetGenericArguments())
            {
                if (TypeBelongsTo(argument, loadContext))
                {
                    return true;
                }
            }
        }

        return false;
    }
#endif

    private ConcurrentDictionary<TKey, IComponentRegistration> CreateDictionary(object accessor)
    {
        var registrations = new ConcurrentDictionary<TKey, IComponentRegistration>();
        lock (_dictionaries)
        {
            _dictionaries.Add(new WeakReference<ConcurrentDictionary<TKey, IComponentRegistration>>(registrations));
        }

        return registrations;
    }
}
