// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP1_0_OR_GREATER
using System.Runtime.Loader;

namespace Autofac.Core.Registration;

/// <summary>
/// Decides which service keys a load-context scope handles itself, instead of asking the registries above it.
/// </summary>
/// <remarks>
/// A registry above can only come to reference a plugin type through the service key it is asked about,
/// so the scope never asks one about a key involving a collectible context nobody above owns. A registry
/// that already has the key holds the type anyway, and the scope asks it as an ordinary child scope does.
/// </remarks>
internal sealed class LoadContextKeyFilter
{
    private readonly List<IComponentRegistry> _registriesAbove = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="LoadContextKeyFilter"/> class.
    /// </summary>
    /// <param name="parent">The registry directly above the scope.</param>
    public LoadContextKeyFilter(IComponentRegistry parent)
    {
        OwnedAbove = LoadContextParentSource.OwnedContextsAt(parent);

        for (var registry = parent; registry is not null; registry = RegistryAbove(registry))
        {
            _registriesAbove.Add(registry);
        }
    }

    /// <summary>
    /// Gets the contexts owned by load-context scopes at or above the scope's parent.
    /// </summary>
    public AssemblyLoadContext[] OwnedAbove
    {
        get;
    }

    /// <summary>
    /// Determines whether the scope handles a service itself.
    /// </summary>
    /// <param name="service">The service being looked up.</param>
    /// <returns><see langword="true"/> if no registry above may be asked about the service.</returns>
    public bool IsLocal(Service service)
    {
        if (!LoadContextKey.IsLocal(service, OwnedAbove))
        {
            return false;
        }

        foreach (var registry in _registriesAbove)
        {
            if (registry is not ComponentRegistry componentRegistry || componentRegistry.HasServiceInfo(service))
            {
                return false;
            }
        }

        return true;
    }

    private static IComponentRegistry? RegistryAbove(IComponentRegistry registry)
    {
        foreach (var source in registry.Sources)
        {
            if (source is ExternalRegistrySource external)
            {
                return external.Registry;
            }

            if (source is LoadContextParentSource parentLink)
            {
                return parentLink.Registry;
            }
        }

        return null;
    }
}
#endif
