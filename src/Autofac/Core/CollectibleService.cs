// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Core;

/// <summary>
/// Detects services and types that come from a collectible assembly, such as one loaded into a
/// plugin assembly load context.
/// </summary>
internal static class CollectibleService
{
    /// <summary>
    /// Checks whether a service, or any type it carries, comes from a collectible assembly.
    /// </summary>
    /// <param name="service">The service to inspect.</param>
    /// <returns><see langword="true"/> if the service involves a collectible type.</returns>
    public static bool InvolvesCollectibleTypes(Service service)
    {
        if (service is ScopeIsolatedService isolated)
        {
            return InvolvesCollectibleTypes(isolated.Service);
        }

        return service is IServiceWithType serviceWithType && TypeInvolvesCollectibleTypes(serviceWithType.ServiceType);
    }

    /// <summary>
    /// Checks whether a type, or any type it is constructed from, comes from a collectible assembly.
    /// </summary>
    /// <param name="type">The type to inspect.</param>
    /// <returns><see langword="true"/> if the type involves a collectible type.</returns>
    public static bool TypeInvolvesCollectibleTypes(Type type)
    {
#if NETCOREAPP
        if (type.Assembly.IsCollectible)
        {
            return true;
        }

        if (type.HasElementType)
        {
            return TypeInvolvesCollectibleTypes(type.GetElementType()!);
        }

        if (type.IsGenericType)
        {
            foreach (var argument in type.GetGenericArguments())
            {
                if (TypeInvolvesCollectibleTypes(argument))
                {
                    return true;
                }
            }
        }
#endif
        return false;
    }
}
