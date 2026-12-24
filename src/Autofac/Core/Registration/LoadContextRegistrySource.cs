// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP1_0_OR_GREATER
using System.Runtime.Loader;

namespace Autofac.Core.Registration;

/// <summary>
/// Provides a load-context scope with registrations from the registry above it, without that registry
/// coming to reference types from the scope's <see cref="AssemblyLoadContext"/>.
/// </summary>
/// <remarks>
/// For a service key involving a context nobody above owns, the scope runs the sources above itself
/// and keeps what they return. For any other key it behaves as a child scope does.
/// </remarks>
[SuppressMessage("Microsoft.ApiDesignGuidelines", "CA2213", Justification = "The creator of the component registry is responsible for disposal.")]
internal sealed class LoadContextRegistrySource : IRegistrationSource
{
    private readonly IComponentRegistry _registry;
    private readonly AssemblyLoadContext[] _ownedAbove;

    /// <summary>
    /// Initializes a new instance of the <see cref="LoadContextRegistrySource"/> class.
    /// </summary>
    /// <param name="registry">The registry above the scope.</param>
    /// <param name="loadContext">The context the scope owns.</param>
    /// <param name="ownedAbove">The contexts owned by load-context scopes at or above <paramref name="registry"/>.</param>
    public LoadContextRegistrySource(IComponentRegistry registry, AssemblyLoadContext loadContext, AssemblyLoadContext[] ownedAbove)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _ownedAbove = ownedAbove;
        OwnedContexts = ownedAbove.Append(loadContext).ToArray();
    }

    /// <summary>
    /// Gets the registry above the scope.
    /// </summary>
    public IComponentRegistry Registry => _registry;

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
            if (source is LoadContextRegistrySource loadContextSource)
            {
                return loadContextSource.OwnedContexts;
            }

            if (source is ExternalRegistrySource externalSource)
            {
                return OwnedContextsAt(externalSource.Registry);
            }
        }

        return Array.Empty<AssemblyLoadContext>();
    }

    /// <inheritdoc/>
    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        return LoadContextKey.IsLocal(service, _ownedAbove)
            ? RegistrationsForLocalKey(_registry, service, registrationAccessor)
            : ExternalRegistrySource.RegistrationsFrom(_registry, service);
    }

    private static IEnumerable<IComponentRegistration> RegistrationsForLocalKey(IComponentRegistry registry, Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        // A registry that already has the service holds its types, so asking it costs nothing more.
        if (registry is not ComponentRegistry componentRegistry || componentRegistry.HasServiceInfo(service))
        {
            foreach (var registration in ExternalRegistrySource.RegistrationsFrom(registry, service))
            {
                yield return registration;
            }

            yield break;
        }

        // The sources in the order the registry queries them. The scope has its own copies of the adapters.
        foreach (var source in registry.Sources)
        {
            if (source.IsAdapterForIndividualComponents)
            {
                continue;
            }

            var provided = source switch
            {
                ExternalRegistrySource external => RegistrationsForLocalKey(external.Registry, service, registrationAccessor),
                LoadContextRegistrySource loadContext => RegistrationsForLocalKey(loadContext.Registry, service, registrationAccessor),
                _ => source.RegistrationsFor(service, registrationAccessor),
            };

            foreach (var registration in provided)
            {
                yield return registration;
            }
        }
    }
}
#endif
