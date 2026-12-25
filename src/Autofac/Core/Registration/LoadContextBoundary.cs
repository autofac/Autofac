// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP1_0_OR_GREATER
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Autofac.Core.Lifetime;

namespace Autofac.Core.Registration;

/// <summary>
/// Keeps types from collectible load contexts out of the registries above a load-context scope, so a
/// context can unload once the scope is disposed.
/// </summary>
/// <remarks>
/// <para>
/// A registry above almost always comes to hold such a type by being asked about a service that refers to
/// it. A service refers to a type when the type is the service type, a generic argument or element type of
/// it, the key of a keyed service or that key's type, or the type of the <see cref="Service"/> object
/// itself. The scope looks such a service up itself, through its copies of the sources above it, and asks
/// its parent about every other service exactly as an ordinary child scope does.
/// </para>
/// <para>
/// A load context that a load-context scope above was created for stays that scope's to keep, and a
/// registry above that already has a record of a service holds what the service refers to anyway. The
/// scope asks its parent about those services too.
/// </para>
/// <para>
/// The boundary can't see a type that a source above returns for a service that doesn't refer to it, such
/// as a source that scans loaded assemblies, or a type held inside a key object, such as a tuple.
/// </para>
/// <para>
/// The scope's parent links and copies share one boundary, so they agree about every service.
/// </para>
/// </remarks>
internal sealed class LoadContextBoundary
{
    private readonly List<IComponentRegistry> _registriesAbove = new();
    private readonly object _loadContextScopeTag;
    private readonly ConditionalWeakTable<IComponentRegistration, IComponentRegistration>.CreateValueCallback _withBoundedLifetime;

    /// <summary>
    /// The registration the scope uses in place of each one a source above returned, so services that
    /// share a registration share its instances. Held weakly, because an ordinary child scope of this one
    /// runs the adapter copies too, and what they make there must be released with that child. Created when
    /// the first is needed.
    /// </summary>
    private ConditionalWeakTable<IComponentRegistration, IComponentRegistration>? _keptRegistrations;

    /// <summary>
    /// The answer for each service that refers to a collectible type, decided once so the parent links and
    /// every copy agree even when a registry above learns the service partway through a lookup. Created
    /// when the first is needed.
    /// </summary>
    private ConcurrentDictionary<Service, bool>? _decisions;

    /// <summary>
    /// Initializes a new instance of the <see cref="LoadContextBoundary"/> class.
    /// </summary>
    /// <param name="parent">The registry directly above the scope.</param>
    /// <param name="loadContextScopeTag">The tag of the load-context scope, which no scope above it shares.</param>
    public LoadContextBoundary(IComponentRegistry parent, object loadContextScopeTag)
    {
        _loadContextScopeTag = loadContextScopeTag;
        _withBoundedLifetime = registration => WithBoundedLifetime(registration, _loadContextScopeTag);
        LoadContextsAbove = LoadContextParentSource.LoadContextsAt(parent);

        for (var registry = parent; registry is not null; registry = RegistryAbove(registry))
        {
            _registriesAbove.Add(registry);
        }
    }

    /// <summary>
    /// Gets the load contexts that load-context scopes at or above the scope's parent were created for.
    /// </summary>
    public AssemblyLoadContext[] LoadContextsAbove
    {
        get;
    }

    /// <summary>
    /// Determines whether the scope looks up a service itself, rather than asking the registries above it.
    /// </summary>
    /// <param name="service">The service being looked up.</param>
    /// <returns>
    /// <see langword="true"/> if the service refers to a collectible load context that no load-context scope
    /// above was created for, and no registry above had a record of the service when the scope first looked
    /// it up. The answer for a service never changes.
    /// </returns>
    public bool LooksUpInScope(Service service)
    {
        // The usual case, and the only one an application without collectible load contexts reaches.
        if (!MayReferToCollectibleType(service))
        {
            return false;
        }

        var decisions = _decisions;
        if (decisions is null)
        {
            decisions = new ConcurrentDictionary<Service, bool>();
            decisions = Interlocked.CompareExchange(ref _decisions, decisions, null) ?? decisions;
        }

        return decisions.GetOrAdd(service, static (service, boundary) => boundary.Decide(service), this);
    }

    /// <summary>
    /// Gives the scope a registration whose lifetime finds no scope above it, in place of one that a source
    /// above returned for a service the scope looks up itself.
    /// </summary>
    /// <param name="registration">The registration the source returned.</param>
    /// <returns>The registration the scope adds.</returns>
    /// <remarks>
    /// A lifetime such as a matching scope's with an outer scope's tag would otherwise keep an instance of a
    /// type from the load context in a scope above, and keep the context alive. The scope's tracker already
    /// restricts <see cref="RootScopeLifetime"/> to the scope, and <see cref="CurrentScopeLifetime"/> never
    /// leaves it, so those registrations are used as they are. An external registration stands for one in a
    /// registry above, so it keeps that registration's lifetime here too, as it does in the scope's tracker.
    /// </remarks>
    public IComponentRegistration KeepInScope(IComponentRegistration registration)
    {
        var lifetimeType = registration.Lifetime.GetType();
        if (lifetimeType == typeof(CurrentScopeLifetime) || lifetimeType == typeof(RootScopeLifetime) || registration is ExternalComponentRegistration)
        {
            return registration;
        }

        var kept = _keptRegistrations;
        if (kept is null)
        {
            kept = new ConditionalWeakTable<IComponentRegistration, IComponentRegistration>();
            kept = Interlocked.CompareExchange(ref _keptRegistrations, kept, null) ?? kept;
        }

        // A registration made by a thread that loses the race is dropped undisposed. Disposing it would
        // dispose the registration it decorates, which the winning thread's registration still uses.
        return kept.GetValue(registration, _withBoundedLifetime);
    }

    /// <summary>
    /// Determines whether any type a service refers to could be collectible.
    /// </summary>
    /// <param name="service">The service being looked up.</param>
    /// <returns><see langword="false"/> if the service can't refer to a collectible load context.</returns>
    /// <remarks>
    /// A constructed type is collectible when any of its parts is, so this needn't walk the type.
    /// </remarks>
    private static bool MayReferToCollectibleType(Service service)
    {
        if (service.GetType().IsCollectible)
        {
            return true;
        }

        if (service is not IServiceWithType withType)
        {
            return false;
        }

        if (withType.ServiceType.IsCollectible)
        {
            return true;
        }

        var key = (service as KeyedService)?.ServiceKey;
        return key is not null && (key.GetType().IsCollectible || (key is Type keyType && keyType.IsCollectible));
    }

    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The registry the registration is added to disposes it.")]
    private static ComponentRegistrationLifetimeDecorator WithBoundedLifetime(IComponentRegistration registration, object loadContextScopeTag)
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
        if (!RefersToLoadContextNotAbove(service))
        {
            return false;
        }

        // A registry of another kind can't say whether it has a record, so the scope asks it as usual.
        foreach (var registry in _registriesAbove)
        {
            if (registry is not ComponentRegistry componentRegistry || componentRegistry.HasServiceInfo(service))
            {
                return false;
            }
        }

        return true;
    }

    private bool RefersToLoadContextNotAbove(Service service)
    {
        // An assembly can define a Service of its own, so the service object's type counts as well.
        var serviceType = (service as IServiceWithType)?.ServiceType;
        var key = (service as KeyedService)?.ServiceKey;

        return TypeRefersToLoadContextNotAbove(service.GetType()) ||
            (serviceType is not null && TypeRefersToLoadContextNotAbove(serviceType)) ||
            (key is not null && (TypeRefersToLoadContextNotAbove(key.GetType()) || (key is Type keyType && TypeRefersToLoadContextNotAbove(keyType))));
    }

    private bool TypeRefersToLoadContextNotAbove(Type type)
    {
        if (!type.IsCollectible)
        {
            return false;
        }

        // A constructed generic type's assembly is its definition's, so its arguments are walked as well.
        if (AssemblyLoadContext.GetLoadContext(type.Assembly) is { IsCollectible: true } loadContext && Array.IndexOf(LoadContextsAbove, loadContext) < 0)
        {
            return true;
        }

        if (type.HasElementType && TypeRefersToLoadContextNotAbove(type.GetElementType()!))
        {
            return true;
        }

        if (type.IsGenericType)
        {
            foreach (var argument in type.GetGenericArguments())
            {
                if (TypeRefersToLoadContextNotAbove(argument))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
#endif
