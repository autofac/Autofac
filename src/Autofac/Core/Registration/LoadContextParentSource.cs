// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP1_0_OR_GREATER
using System.Runtime.Loader;

namespace Autofac.Core.Registration;

/// <summary>
/// Links a load-context scope to the registry above it for every service the scope doesn't look up itself.
/// </summary>
[SuppressMessage("Microsoft.ApiDesignGuidelines", "CA2213", Justification = "The creator of the component registry is responsible for disposal.")]
internal sealed class LoadContextParentSource : IRegistrationSource
{
    private readonly LoadContextBoundary _boundary;

    /// <summary>
    /// Initializes a new instance of the <see cref="LoadContextParentSource"/> class.
    /// </summary>
    /// <param name="registry">The registry above the scope.</param>
    /// <param name="boundary">Decides which services the scope looks up itself.</param>
    /// <param name="loadContext">The load context the scope is created for.</param>
    public LoadContextParentSource(IComponentRegistry registry, LoadContextBoundary boundary, AssemblyLoadContext loadContext)
    {
        Registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _boundary = boundary;
        LoadContexts = boundary.LoadContextsAbove.Append(loadContext).ToArray();
    }

    /// <summary>
    /// Gets the registry above the scope.
    /// </summary>
    public IComponentRegistry Registry
    {
        get;
    }

    /// <summary>
    /// Gets the load contexts that the scope and the load-context scopes above it were created for.
    /// </summary>
    public AssemblyLoadContext[] LoadContexts
    {
        get;
    }

    /// <summary>
    /// Gets a value indicating whether components are adapted from the same logical scope. They are
    /// not, because they come from the registry above.
    /// </summary>
    public bool IsAdapterForIndividualComponents => false;

    /// <summary>
    /// Gets the load contexts that load-context scopes at or above a registry were created for.
    /// </summary>
    /// <param name="registry">The registry above a new load-context scope.</param>
    /// <returns>The load contexts, which are none when no load-context scope is above.</returns>
    public static AssemblyLoadContext[] LoadContextsAt(IComponentRegistry registry)
    {
        foreach (var source in registry.Sources)
        {
            if (source is LoadContextParentSource parentLink)
            {
                return parentLink.LoadContexts;
            }

            if (source is ExternalRegistrySource external)
            {
                return LoadContextsAt(external.Registry);
            }
        }

        return Array.Empty<AssemblyLoadContext>();
    }

    /// <inheritdoc/>
    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        return _boundary.LooksUpInScope(service)
            ? Array.Empty<IComponentRegistration>()
            : ExternalRegistrySource.RegistrationsFrom(Registry, service);
    }
}
#endif
