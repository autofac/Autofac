// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP1_0_OR_GREATER
using System.Runtime.Loader;

namespace Autofac.Core.Registration;

/// <summary>
/// Adds a load-context scope's links to the registry above it and its copies of the sources above it.
/// </summary>
internal static class LoadContextScopeSources
{
    /// <summary>
    /// Adds the links to the registry above, which answer for every service the scope doesn't look up itself,
    /// and the scope's copies of the registration sources, middleware sources, and adapters above it, which
    /// answer for the services it does.
    /// </summary>
    /// <param name="parent">The registry directly above the scope.</param>
    /// <param name="tracker">The scope's tracker.</param>
    /// <param name="loadContext">The load context the scope is created for.</param>
    /// <param name="scopeTag">The tag of the scope.</param>
    /// <param name="adapters">The adapters above, which an ordinary child scope takes as they are.</param>
    public static void Add(IComponentRegistry parent, IRegisteredServicesTracker tracker, AssemblyLoadContext loadContext, object scopeTag, List<IRegistrationSource> adapters)
    {
        var boundary = new LoadContextBoundary(parent, scopeTag);

        // The tracker asks the registration sources added last first: the scope's own, then the link and
        // copies in the order the registries above ask them, then the adapters.
        foreach (var adapter in adapters)
        {
            tracker.AddRegistrationSource(new LoadContextAdapterCopy(adapter, boundary));
        }

        var sources = new List<IRegistrationSource>();
        CollectSourcesAbove(parent, sources);
        for (var i = sources.Count - 1; i >= 0; i--)
        {
            tracker.AddRegistrationSource(new LoadContextSourceCopy(sources[i], boundary));
        }

        tracker.AddRegistrationSource(new LoadContextParentSource(parent, boundary, loadContext));

        // Middleware sources are asked in the order added, as the registries above ask theirs.
        tracker.AddServiceMiddlewareSource(new LoadContextParentMiddlewareSource(parent, boundary));
        var middlewareSources = new List<IServiceMiddlewareSource>();
        CollectMiddlewareSourcesAbove(parent, middlewareSources);
        foreach (var source in middlewareSources)
        {
            tracker.AddServiceMiddlewareSource(new LoadContextMiddlewareSourceCopy(source, boundary));
        }
    }

    private static void CollectSourcesAbove(IComponentRegistry registry, List<IRegistrationSource> sources)
    {
        foreach (var source in registry.Sources)
        {
            switch (source)
            {
                case { IsAdapterForIndividualComponents: true }:
                    // Adapters reach the scope through the list it is given, as they reach any child scope.
                    break;
                case ExternalRegistrySource external:
                    CollectSourcesAbove(external.Registry, sources);
                    break;
                case LoadContextParentSource parentLink:
                    CollectSourcesAbove(parentLink.Registry, sources);
                    break;
                case LoadContextSourceCopy:
                    // A load-context scope above made this copy; its parent link reaches the original.
                    break;
                default:
                    sources.Add(source);
                    break;
            }
        }
    }

    private static void CollectMiddlewareSourcesAbove(IComponentRegistry registry, List<IServiceMiddlewareSource> sources)
    {
        foreach (var source in registry.ServiceMiddlewareSources)
        {
            switch (source)
            {
                case ExternalRegistryServiceMiddlewareSource external:
                    CollectMiddlewareSourcesAbove(external.Registry, sources);
                    break;
                case LoadContextParentMiddlewareSource parentLink:
                    CollectMiddlewareSourcesAbove(parentLink.Registry, sources);
                    break;
                case LoadContextMiddlewareSourceCopy:
                    break;
                default:
                    sources.Add(source);
                    break;
            }
        }
    }
}
#endif
