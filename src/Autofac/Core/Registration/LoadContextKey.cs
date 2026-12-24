// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP1_0_OR_GREATER
using System.Runtime.Loader;

namespace Autofac.Core.Registration;

/// <summary>
/// Decides whether a service key belongs to a load-context scope instead of the registries above it.
/// </summary>
internal static class LoadContextKey
{
    /// <summary>
    /// Determines whether a service involves a collectible <see cref="AssemblyLoadContext"/> that no
    /// load-context scope above owns.
    /// </summary>
    /// <param name="service">The service being looked up.</param>
    /// <param name="ownedContexts">The contexts owned by load-context scopes at or above the scope's parent.</param>
    /// <returns><see langword="true"/> if only the scope may hold the service.</returns>
    /// <remarks>
    /// A registry can only come to reference a type through the service key it is asked about, so a
    /// scope never asks one about a local key.
    /// </remarks>
    public static bool IsLocal(Service service, AssemblyLoadContext[] ownedContexts)
    {
        if (service is not IServiceWithType withType)
        {
            return false;
        }

        var serviceType = withType.ServiceType;
        var key = (service as KeyedService)?.ServiceKey;

        // The usual case: nothing involved is collectible. A constructed type reports IsCollectible
        // when any of its parts do, so this needn't walk the type.
        if (!serviceType.IsCollectible && (key is null || !(key.GetType().IsCollectible || (key is Type keyType && keyType.IsCollectible))))
        {
            return false;
        }

        return InvolvesUnownedContext(serviceType, ownedContexts) ||
            (key is not null && (InvolvesUnownedContext(key.GetType(), ownedContexts) || (key is Type keyAsType && InvolvesUnownedContext(keyAsType, ownedContexts))));
    }

    private static bool InvolvesUnownedContext(Type type, AssemblyLoadContext[] ownedContexts)
    {
        if (!type.IsCollectible)
        {
            return false;
        }

        // A constructed generic type's assembly is its definition's, so its arguments are walked as well.
        if (AssemblyLoadContext.GetLoadContext(type.Assembly) is { IsCollectible: true } context && Array.IndexOf(ownedContexts, context) < 0)
        {
            return true;
        }

        if (type.HasElementType && InvolvesUnownedContext(type.GetElementType()!, ownedContexts))
        {
            return true;
        }

        if (type.IsGenericType)
        {
            foreach (var argument in type.GetGenericArguments())
            {
                if (InvolvesUnownedContext(argument, ownedContexts))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
#endif
