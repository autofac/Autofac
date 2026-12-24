// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP1_0_OR_GREATER
using System.Runtime.Loader;

namespace Autofac.Core.Registration;

/// <summary>
/// Links a load-context scope to the registry above it for every service the scope doesn't handle itself.
/// </summary>
[SuppressMessage("Microsoft.ApiDesignGuidelines", "CA2213", Justification = "The creator of the component registry is responsible for disposal.")]
internal sealed class LoadContextParentSource : IRegistrationSource
{
    private readonly LoadContextKeyFilter _filter;

    /// <summary>
    /// Initializes a new instance of the <see cref="LoadContextParentSource"/> class.
    /// </summary>
    /// <param name="registry">The registry above the scope.</param>
    /// <param name="filter">Decides which services the scope handles itself.</param>
    /// <param name="loadContext">The context the scope owns.</param>
    public LoadContextParentSource(IComponentRegistry registry, LoadContextKeyFilter filter, AssemblyLoadContext loadContext)
    {
        Registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _filter = filter;
        OwnedContexts = filter.OwnedAbove.Append(loadContext).ToArray();
    }

    /// <summary>
    /// Gets the registry above the scope.
    /// </summary>
    public IComponentRegistry Registry
    {
        get;
    }

    /// <summary>
    /// Gets the contexts owned by the scope and the load-context scopes above it.
    /// </summary>
    public AssemblyLoadContext[] OwnedContexts
    {
        get;
    }

    /// <summary>
    /// Gets a value indicating whether components are adapted from the same logical scope. They are
    /// not, because they come from the registry above.
    /// </summary>
    public bool IsAdapterForIndividualComponents => false;

    /// <summary>
    /// Gets the contexts that load-context scopes at or above a registry own.
    /// </summary>
    /// <param name="registry">The registry above a new load-context scope.</param>
    /// <returns>The owned contexts, which are none when no load-context scope is above.</returns>
    public static AssemblyLoadContext[] OwnedContextsAt(IComponentRegistry registry)
    {
        foreach (var source in registry.Sources)
        {
            if (source is LoadContextParentSource parentLink)
            {
                return parentLink.OwnedContexts;
            }

            if (source is ExternalRegistrySource external)
            {
                return OwnedContextsAt(external.Registry);
            }
        }

        return Array.Empty<AssemblyLoadContext>();
    }

    /// <inheritdoc/>
    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        return _filter.IsLocal(service)
            ? Array.Empty<IComponentRegistration>()
            : ExternalRegistrySource.RegistrationsFrom(Registry, service);
    }
}
#endif
