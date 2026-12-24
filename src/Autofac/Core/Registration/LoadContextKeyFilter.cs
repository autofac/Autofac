// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP1_0_OR_GREATER
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Autofac.Core.Lifetime;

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
    private readonly object _loadContextScopeTag;
    private readonly ConditionalWeakTable<IComponentRegistration, IComponentRegistration>.CreateValueCallback _bind;

    /// <summary>
    /// The wrapper made for each registration, so every service that shares
    /// a registration gets the same component. Created when the first is needed.
    /// </summary>
    private ConditionalWeakTable<IComponentRegistration, IComponentRegistration>? _boundedRegistrations;

    /// <summary>
    /// What the filter decided for each service involving a collectible type, so the link and every copy
    /// agree even if a registry above learns the service during a lookup. Created when the first is needed.
    /// </summary>
    private ConcurrentDictionary<Service, bool>? _decisions;

    /// <summary>
    /// Initializes a new instance of the <see cref="LoadContextKeyFilter"/> class.
    /// </summary>
    /// <param name="parent">The registry directly above the scope.</param>
    /// <param name="loadContextScopeTag">The tag of the load-context scope.</param>
    public LoadContextKeyFilter(IComponentRegistry parent, object loadContextScopeTag)
    {
        _loadContextScopeTag = loadContextScopeTag;
        _bind = inner => Bind(inner, _loadContextScopeTag);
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
        if (!LoadContextKey.InvolvesCollectible(service))
        {
            return false;
        }

        var decisions = _decisions;
        if (decisions is null)
        {
            decisions = new ConcurrentDictionary<Service, bool>();
            decisions = Interlocked.CompareExchange(ref _decisions, decisions, null) ?? decisions;
        }

        return decisions.GetOrAdd(service, static (key, filter) => filter.Decide(key), this);
    }

    /// <summary>
    /// Keeps the instances of a registration in the load-context scope, as a
    /// scope's registry does for a singleton, so a scope above never holds a plugin type.
    /// </summary>
    /// <param name="registration">A registration a source above made for the scope.</param>
    /// <returns>The registration the scope should use.</returns>
    public IComponentRegistration Bound(IComponentRegistration registration)
    {
        // The current scope is always at or below the load-context scope, and the scope's tracker already
        // restricts the root. Any other lifetime may pick a scope above.
        var lifetimeType = registration.Lifetime.GetType();
        if (lifetimeType == typeof(CurrentScopeLifetime) || lifetimeType == typeof(RootScopeLifetime) || registration is ExternalComponentRegistration)
        {
            return registration;
        }

        var bounded = _boundedRegistrations;
        if (bounded is null)
        {
            bounded = new ConditionalWeakTable<IComponentRegistration, IComponentRegistration>();
            bounded = Interlocked.CompareExchange(ref _boundedRegistrations, bounded, null) ?? bounded;
        }

        // A wrapper that loses the race is never registered, so nothing needs to dispose it.
        return bounded.GetValue(registration, _bind);
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The registry the wrapper is added to disposes it.")]
    private static ComponentRegistrationLifetimeDecorator Bind(IComponentRegistration registration, object loadContextScopeTag)
        => new ComponentRegistrationLifetimeDecorator(registration, new LoadContextBoundedLifetime(registration.Lifetime, loadContextScopeTag));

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

    private bool Decide(Service service)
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
}
#endif
