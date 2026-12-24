// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP1_0_OR_GREATER
using System.Runtime.Loader;

namespace Autofac.Core.Registration;

/// <summary>
/// Gives a load-context scope's registry the sources it takes from the registries above it.
/// </summary>
internal static class LoadContextParentSources
{
    /// <summary>
    /// Adds a link to the registry above, a copy of each source above that the scope asks only about
    /// services it handles itself, and the adapters wrapped to keep what they make for those services
    /// in the scope, so the registry's usual handling of nested lookups, retries, and failures applies
    /// to each source as it does above.
    /// </summary>
    /// <param name="parent">The registry directly above the scope.</param>
    /// <param name="tracker">The scope's tracker.</param>
    /// <param name="loadContext">The context the scope owns.</param>
    /// <param name="scopeTag">The tag of the scope.</param>
    /// <param name="adapters">The adapters above, which an ordinary child scope takes as they are.</param>
    public static void Add(IComponentRegistry parent, IRegisteredServicesTracker tracker, AssemblyLoadContext loadContext, object scopeTag, List<IRegistrationSource> adapters)
    {
        var filter = new LoadContextKeyFilter(parent, scopeTag);

        // The tracker queries the registration sources last added first: the scope's own, then the link
        // and copies in the order the registries above query them, then the adapters.
        foreach (var adapter in adapters)
        {
            tracker.AddRegistrationSource(new LocalKeyAdapterSource(adapter, filter));
        }

        var sources = new List<IRegistrationSource>();
        FlattenSources(parent, sources);
        for (var i = sources.Count - 1; i >= 0; i--)
        {
            tracker.AddRegistrationSource(new LocalKeyRegistrationSource(sources[i], filter));
        }

        tracker.AddRegistrationSource(new LoadContextParentSource(parent, filter, loadContext));

        // Middleware sources are asked in the order added, as the registries above ask theirs.
        tracker.AddServiceMiddlewareSource(new LoadContextParentMiddlewareSource(parent, filter));
        var middlewareSources = new List<IServiceMiddlewareSource>();
        FlattenMiddlewareSources(parent, middlewareSources);
        foreach (var source in middlewareSources)
        {
            tracker.AddServiceMiddlewareSource(new LocalKeyMiddlewareSource(source, filter));
        }
    }

    private static void FlattenSources(IComponentRegistry registry, List<IRegistrationSource> sources)
    {
        foreach (var source in registry.Sources)
        {
            switch (source)
            {
                case { IsAdapterForIndividualComponents: true }:
                    // The scope has its own copy of every adapter above it, as any child scope does.
                    break;
                case ExternalRegistrySource external:
                    FlattenSources(external.Registry, sources);
                    break;
                case LoadContextParentSource parentLink:
                    FlattenSources(parentLink.Registry, sources);
                    break;
                case LocalKeyRegistrationSource:
                    // A copy made by a load-context scope above; its link reaches the original.
                    break;
                default:
                    sources.Add(source);
                    break;
            }
        }
    }

    private static void FlattenMiddlewareSources(IComponentRegistry registry, List<IServiceMiddlewareSource> sources)
    {
        foreach (var source in registry.ServiceMiddlewareSources)
        {
            switch (source)
            {
                case ExternalRegistryServiceMiddlewareSource external:
                    FlattenMiddlewareSources(external.Registry, sources);
                    break;
                case LoadContextParentMiddlewareSource parentLink:
                    FlattenMiddlewareSources(parentLink.Registry, sources);
                    break;
                case LocalKeyMiddlewareSource:
                    break;
                default:
                    sources.Add(source);
                    break;
            }
        }
    }
}
#endif
