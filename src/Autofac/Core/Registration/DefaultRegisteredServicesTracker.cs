// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Autofac.Core.Resolving.Pipeline;
using Autofac.Diagnostics;
using Autofac.Util;

namespace Autofac.Core.Registration;

/// <summary>
/// Keeps track of the status of registered services.
/// </summary>
internal class DefaultRegisteredServicesTracker : Disposable, IRegisteredServicesTracker
{
    private static readonly Func<Service, ServiceRegistrationInfo> _regInfoFactory = srv => new ServiceRegistrationInfo(srv);

    private readonly Func<Service, IEnumerable<ServiceRegistration>> _registrationAccessor;

    /// <summary>
    /// Keeps track of the status of registered services.
    /// </summary>
    private readonly ConcurrentDictionary<Service, ServiceRegistrationInfo> _serviceInfo;

    /// <summary>
    /// External registration sources.
    /// </summary>
    private readonly Stack<IRegistrationSource> _dynamicRegistrationSources = new();

    /// <summary>
    /// Registrations added once the tracker is complete, which registration sources can do from any thread.
    /// </summary>
    private readonly ConcurrentQueue<IComponentRegistration> _registrations = new();

    private readonly List<IServiceMiddlewareSource> _servicePipelineSources = new();

    /// <summary>
    /// Makes holding a component for another service atomic with that service taking it.
    /// </summary>
    /// <remarks>
    /// Issue #1500: each service is initialized under its own monitor, so the thread that gets a
    /// component exposing several services from a source must not write into the other services'
    /// infos. It holds the component for each of them instead, and whichever thread initializes that
    /// service takes it: on reaching the source, when its own query of the source returns (the two
    /// threads got the same component, so it keeps the held one), or when it completes. Holding and
    /// the last two of those take this lock, and completing takes it only if something was held. No
    /// source, event handler or other monitor is entered while it is held, so it cannot take part in a
    /// deadlock.
    /// </remarks>
    private readonly object _handoffLock = new();

    [SuppressMessage(
        "CodeQuality",
        "IDE0052:Remove unread private members",
        Justification = "Intentionally holding a reference to the reflection cache in the tracker to keep the shared instance 'alive'.")]
    private readonly ReflectionCacheSet _capturedReflectionCache;

    /// <summary>
    /// Registrations added before the tracker is complete, while the registry is built on one thread.
    /// </summary>
    /// <remarks>
    /// These aren't kept in <see cref="_registrations"/> because building the registry enumerates
    /// them, and enumerating a <see cref="ConcurrentQueue{T}"/> stops it reusing its segment, so the
    /// first registration a source added afterwards would allocate a new one.
    /// </remarks>
    private List<IComponentRegistration>? _registrationsBeforeComplete;

    /// <summary>
    /// The registration sources in the order services query them, shared by every service that begins
    /// initializing until another source is added.
    /// </summary>
    private IRegistrationSource[]? _sourcesToQuery;

    private Dictionary<Service, ServiceRegistrationInfo>? _ephemeralServiceInfo;
    private bool _trackerPopulationComplete;

    /// <summary>
    /// Implementations a source produced for a service that had not yet drained that source, held
    /// until it does so the source's queue position rather than the order services happened to be
    /// resolved in decides the default.
    /// </summary>
    /// <remarks>
    /// Only a component exposing more than one service can populate this, which is rare, so the
    /// field stays <see langword="null"/> for most containers and checking it is a field read. Once
    /// a first implementation is held the map exists for the life of the tracker, and every source
    /// drained from then on costs a lookup against it.
    /// </remarks>
    private DeferredImplementationMap? _deferredSourceImplementations;

    /// <summary>
    /// Held components whose registration has not finished, with the ID of the thread adding each.
    /// Only accessed under <see cref="_handoffLock"/>.
    /// </summary>
    private Dictionary<IComponentRegistration, int>? _heldRegistrationsBeingAdded;

    /// <summary>
    /// Initializes a new instance of the <see cref="DefaultRegisteredServicesTracker"/> class.
    /// </summary>
    public DefaultRegisteredServicesTracker()
        : this(new ConcurrentDictionary<Service, ServiceRegistrationInfo>())
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DefaultRegisteredServicesTracker"/> class.
    /// </summary>
    /// <param name="serviceInfo">The dictionary that keeps the status of registered services.</param>
    private protected DefaultRegisteredServicesTracker(ConcurrentDictionary<Service, ServiceRegistrationInfo> serviceInfo)
    {
        _serviceInfo = serviceInfo;
        _registrationAccessor = ServiceRegistrationsFor;

        // Hold a reference to the reflection cache here so the current instance stays
        // 'active' for the lifetime of the tracker (and therefore the container build + container).
        _capturedReflectionCache = ReflectionCacheSet.Shared;
    }

    /// <summary>
    /// Fired whenever a component is registered - either explicitly or via a
    /// <see cref="IRegistrationSource"/>.
    /// </summary>
    public event EventHandler<IComponentRegistration>? Registered;

    /// <summary>
    /// Fired when an <see cref="IRegistrationSource"/> is added to the registry.
    /// </summary>
    public event EventHandler<IRegistrationSource>? RegistrationSourceAdded;

    /// <inheritdoc />
    public IEnumerable<IComponentRegistration> Registrations
    {
        get
        {
            return EnumerateRegistrations();
        }
    }

    /// <inheritdoc />
    public IEnumerable<IRegistrationSource> Sources
    {
        get
        {
            return _dynamicRegistrationSources;
        }
    }

    /// <inheritdoc/>
    public IEnumerable<IServiceMiddlewareSource> ServiceMiddlewareSources => _servicePipelineSources;

    /// <inheritdoc/>
    public void AddServiceMiddleware(Service service, IResolveMiddleware middleware, MiddlewareInsertionMode insertionMode = MiddlewareInsertionMode.EndOfPhase)
    {
        var info = GetServiceInfo(service);

        info.UseServiceMiddleware(middleware, insertionMode);
    }

    /// <inheritdoc />
    public void AddRegistration(IComponentRegistration registration, bool preserveDefaults, IRegistrationSource? originatingSource = null)
        => AddRegistration(registration, preserveDefaults, originatingSource, heldFor: null);

    /// <inheritdoc />
    public void AddRegistrationSource(IRegistrationSource source)
    {
        if (source == null)
        {
            throw new ArgumentNullException(nameof(source));
        }

        _dynamicRegistrationSources.Push(source);
        _sourcesToQuery = null;

        var handler = RegistrationSourceAdded;
        handler?.Invoke(this, source);
    }

    /// <inheritdoc/>
    public void AddServiceMiddlewareSource(IServiceMiddlewareSource serviceMiddlewareSource)
    {
        if (serviceMiddlewareSource is null)
        {
            throw new ArgumentNullException(nameof(serviceMiddlewareSource));
        }

        _servicePipelineSources.Add(serviceMiddlewareSource);
    }

    /// <inheritdoc/>
    public IEnumerable<IResolveMiddleware> ServiceMiddlewareFor(Service service)
    {
        var info = GetInitializedServiceInfo(service);
        return info.ServiceMiddleware;
    }

    /// <inheritdoc />
    public bool TryGetRegistration(Service service, [NotNullWhen(returnValue: true)] out IComponentRegistration? registration)
    {
        if (service == null)
        {
            throw new ArgumentNullException(nameof(service));
        }

        var info = GetInitializedServiceInfo(service);
        return info.TryGetRegistration(out registration);
    }

    /// <inheritdoc/>
    public bool TryGetServiceRegistration(Service service, out ServiceRegistration serviceRegistration)
    {
        if (service == null)
        {
            throw new ArgumentNullException(nameof(service));
        }

        var info = GetInitializedServiceInfo(service);

        if (info.TryGetRegistration(out var registration))
        {
            serviceRegistration = new ServiceRegistration(info.ServicePipeline, registration);
            return true;
        }

        serviceRegistration = default;
        return false;
    }

    /// <inheritdoc />
    public bool IsRegistered(Service service)
    {
        if (service == null)
        {
            throw new ArgumentNullException(nameof(service));
        }

        return GetInitializedServiceInfo(service).IsRegistered;
    }

    /// <inheritdoc />
    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service)
    {
        // Callers outside the tracker get a list of their own, even an empty one.
        var registrations = RegistrationsOrEmptyFor(service);
        return registrations.Count == 0 ? new List<IComponentRegistration>() : registrations;
    }

    /// <inheritdoc/>
    public IEnumerable<ServiceRegistration> ServiceRegistrationsFor(Service service)
    {
        var registrations = ServiceRegistrationsOrEmptyFor(service);
        return registrations.Count == 0 ? new List<ServiceRegistration>() : registrations;
    }

    /// <inheritdoc/>
    public IReadOnlyList<IComponentRegistration> RegistrationsOrEmptyFor(Service service)
    {
        if (service == null)
        {
            throw new ArgumentNullException(nameof(service));
        }

        var info = GetInitializedServiceInfo(service);
        if (!info.HasImplementations)
        {
            return Array.Empty<IComponentRegistration>();
        }

        return info.ImplementationsToList<object?, IComponentRegistration>(null, static (_, implementation) => implementation);
    }

    /// <inheritdoc/>
    public IReadOnlyList<ServiceRegistration> ServiceRegistrationsOrEmptyFor(Service service)
    {
        if (service == null)
        {
            throw new ArgumentNullException(nameof(service));
        }

        var info = GetInitializedServiceInfo(service);
        if (!info.HasImplementations)
        {
            return Array.Empty<ServiceRegistration>();
        }

        return info.ImplementationsToList(info, static (info, implementation) => new ServiceRegistration(info.ServicePipeline, implementation));
    }

    /// <inheritdoc/>
    public void Complete()
    {
        _trackerPopulationComplete = true;
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        foreach (var registration in Registrations)
        {
            registration.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <inheritdoc />
    protected override async ValueTask DisposeAsync(bool disposing)
    {
        foreach (var registration in Registrations)
        {
            await registration.DisposeAsync().ConfigureAwait(false);
        }

        // Do not call the base, otherwise the standard Dispose will fire.
    }

    /// <summary>
    /// Adds a registration, leaving out the services it is being held for.
    /// </summary>
    /// <param name="registration">The component registration.</param>
    /// <param name="preserveDefaults">Whether to preserve the defaults.</param>
    /// <param name="originatingSource">The source that produced the registration, if any.</param>
    /// <param name="heldFor">Services the registration is held for, which take it themselves.</param>
    private protected virtual void AddRegistration(IComponentRegistration registration, bool preserveDefaults, IRegistrationSource? originatingSource, List<Service>? heldFor)
    {
        var originatedFromDynamicSource = originatingSource is not null;

        AddImplementations(registration, preserveDefaults, originatingSource, heldFor);

        if (_ephemeralServiceInfo is null)
        {
            // Only when we are keeping the populated service information will we store registrations and
            // build pipelines for them.
            // The Registrations collection is only available to consumers once the tracker is contained with a ContainerRegistry
            // and the Complete method has been called.
            if (_trackerPopulationComplete)
            {
                _registrations.Enqueue(registration);
            }
            else
            {
                (_registrationsBeforeComplete ??= new List<IComponentRegistration>()).Add(registration);
            }

            var handler = Registered;
            handler?.Invoke(this, registration);

            if (originatedFromDynamicSource)
            {
                registration.BuildResolvePipeline(this);
            }
        }
    }

    /// <summary>
    /// Acquires the service info lock and records wait time when metrics are enabled.
    /// </summary>
    /// <param name="info">The service info lock target.</param>
    /// <param name="instrumentationService">Optional detail about the service for metrics.</param>
    /// <param name="lockTaken">Tracks whether the lock was acquired.</param>
    private static void EnterServiceInfoLock(ServiceRegistrationInfo info, string? instrumentationService, ref bool lockTaken)
    {
        if (AutofacMetrics.MetricsEnabled)
        {
            var wait = ValueStopwatch.StartNew();
            Monitor.Enter(info, ref lockTaken);
            AutofacMetrics.RecordLockContention("Service", instrumentationService, wait.GetElapsedTime());
        }
        else
        {
            Monitor.Enter(info, ref lockTaken);
        }
    }

    /// <summary>
    /// Gets or creates an ephemeral service info entry used during pre-complete initialization.
    /// </summary>
    /// <param name="ephemeralSet">The ephemeral map for this initialization pass.</param>
    /// <param name="service">The service key.</param>
    /// <param name="info">The baseline service info to clone if needed.</param>
    /// <returns>An ephemeral service info entry for the service.</returns>
    private static ServiceRegistrationInfo GetEphemeralServiceInfo(Dictionary<Service, ServiceRegistrationInfo> ephemeralSet, Service service, ServiceRegistrationInfo info)
    {
        if (ephemeralSet.TryGetValue(service, out var ephemeral))
        {
            return ephemeral;
        }

        var newCopy = info.CloneUninitialized();

        ephemeralSet.Add(service, newCopy);

        return newCopy;
    }

    /// <summary>
    /// Unwraps scope-isolated services and notes when isolation applies.
    /// </summary>
    /// <param name="service">The service to inspect.</param>
    /// <param name="isScopeIsolatedService">Set to <see langword="true"/> when the service is scope isolated.</param>
    /// <returns>The inner service to process.</returns>
    private static Service ResolveScopeIsolation(Service service, ref bool isScopeIsolatedService)
    {
        if (service is ScopeIsolatedService scopeIsolatedService)
        {
            // This is an isolated service query; use the wrapped service instead and
            // remember that fact for later.
            isScopeIsolatedService = true;
            return scopeIsolatedService.Service;
        }

        return service;
    }

    private static bool ExposesOtherServices(IComponentRegistration registration, Service service)
    {
        if (registration.Services is Service[] services)
        {
            return services.Length > 1 || (services.Length == 1 && !services[0].Equals(service));
        }

        foreach (var exposed in registration.Services)
        {
            if (!exposed.Equals(service))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Determines whether two components a source produced on different threads are the same
    /// component, as a source asked the same question returns.
    /// </summary>
    /// <param name="held">The component another thread held.</param>
    /// <param name="provided">The component this thread got.</param>
    /// <returns><see langword="true"/> when they have the same limit type and services.</returns>
    private static bool IsEquivalent(IComponentRegistration held, IComponentRegistration provided)
        => held.Activator.LimitType == provided.Activator.LimitType
            && held.Services.Count() == provided.Services.Count()
            && held.Services.All(provided.Services.Contains);

    private void AddImplementations(IComponentRegistration registration, bool preserveDefaults, IRegistrationSource? originatingSource, List<Service>? heldFor)
    {
        // Registrations built by the registration builders hold an array, which avoids an
        // enumerator allocation per registration.
        if (registration.Services is Service[] services)
        {
            foreach (var service in services)
            {
                if (heldFor is null || !heldFor.Contains(service))
                {
                    AddImplementation(service, registration, preserveDefaults, originatingSource);
                }
            }
        }
        else
        {
            foreach (var service in registration.Services)
            {
                if (heldFor is null || !heldFor.Contains(service))
                {
                    AddImplementation(service, registration, preserveDefaults, originatingSource);
                }
            }
        }
    }

    /// <summary>
    /// Holds an implementation for a service that has not drained the producing source yet, so it
    /// can be applied in source order once that service is initialized.
    /// </summary>
    /// <param name="info">The service info the implementation is being held for.</param>
    /// <param name="source">The source that produced the registration.</param>
    /// <param name="registration">The component registration.</param>
    private void DeferSourceImplementation(ServiceRegistrationInfo info, IRegistrationSource source, IComponentRegistration registration)
    {
        var held = _deferredSourceImplementations;
        if (held is null)
        {
            held = new DeferredImplementationMap();
            held = Interlocked.CompareExchange(ref _deferredSourceImplementations, held, null) ?? held;
        }

        // Append onto a new list rather than mutating one already published, so a concurrent drain
        // can never observe a half-built entry. The update delegate stays pure because
        // ConcurrentDictionary may invoke it more than once.
        held.AddOrUpdate(
            (info, source),
            _ => new[] { registration },
            (_, existing) =>
            {
                var grown = new IComponentRegistration[existing.Count + 1];
                for (var i = 0; i < existing.Count; i++)
                {
                    grown[i] = existing[i];
                }

                grown[existing.Count] = registration;
                return grown;
            });
    }

    private void AddImplementation(Service service, IComponentRegistration registration, bool preserveDefaults, IRegistrationSource? originatingSource)
    {
        var info = GetServiceInfo(service);

        // We are in an ephemeral initialization; use the ephemeral set.
        if (_ephemeralServiceInfo is not null)
        {
            info = GetEphemeralServiceInfo(_ephemeralServiceInfo, service, info);
        }

        info.AddImplementation(registration, preserveDefaults, originatingSource is not null);
    }

    private IEnumerable<IComponentRegistration> EnumerateRegistrations()
    {
        // Both parts are taken as they are when enumeration begins, so registrations added while
        // this runs aren't included. Enumerating the queue takes a snapshot of it, which stops it
        // reusing its current segment, so that happens only when it has registrations: while the
        // registry is built, it has none.
        var registrationsBeforeComplete = _registrationsBeforeComplete;
        var count = registrationsBeforeComplete?.Count ?? 0;
        using var queued = _registrations.IsEmpty ? null : _registrations.GetEnumerator();

        for (var i = 0; i < count; i++)
        {
            yield return registrationsBeforeComplete![i];
        }

        if (queued is not null)
        {
            while (queued.MoveNext())
            {
                yield return queued.Current;
            }
        }
    }

    /// <summary>
    /// Ensures the service info is initialized and returns it.
    /// </summary>
    /// <param name="service">The service being queried.</param>
    /// <returns>The initialized service info.</returns>
    private ServiceRegistrationInfo GetInitializedServiceInfo(Service service)
    {
        var createdEphemeralSet = false;
        var isScopeIsolatedService = false;

        service = ResolveScopeIsolation(service, ref isScopeIsolatedService);

        var info = GetServiceInfo(service);
        var instrumentationService = AutofacMetrics.MetricsEnabled ? service.ToString() : null;
        if (info.IsInitialized)
        {
            return info;
        }

        info = GetServiceInfoForInitialization(service, info, ref createdEphemeralSet);

        var succeeded = false;
        var lockTaken = false;
        try
        {
            EnterServiceInfoLock(info, instrumentationService, ref lockTaken);

            if (info.IsInitialized)
            {
                return info;
            }

            // PopulateServiceInfo increments InitializationDepth; the decrement is paired in finally.
            succeeded = PopulateServiceInfo(service, info, isScopeIsolatedService);
        }
        finally
        {
            info.InitializationDepth--;

            if (info.InitializationDepth == 0)
            {
                if (succeeded)
                {
                    CompleteInitialization(info);
                }

                if (isScopeIsolatedService && (!succeeded || (!info.IsRegistered && !info.HasCustomServiceMiddleware)))
                {
                    // No registrations or custom middleware was found for this service, and this service enquiry is marked as "isolated",
                    // meaning that we shouldn't remember any info for it if it has no registrations.
                    _serviceInfo.TryRemove(service, out _);
                }
            }

            if (lockTaken)
            {
                Monitor.Exit(info);
            }

            // This method was the entry point to an ephemeral initialization pass.
            // Discard the temporary map so later calls start with a clean slate.
            if (createdEphemeralSet)
            {
                _ephemeralServiceInfo?.Clear();
                _ephemeralServiceInfo = null;
            }
        }

        return info;
    }

    /// <summary>
    /// Returns the appropriate service info for initialization, swapping to an ephemeral copy when needed.
    /// </summary>
    /// <param name="service">The service being queried.</param>
    /// <param name="info">The current service info.</param>
    /// <param name="createdEphemeralSet">Set to <see langword="true"/> when a new ephemeral set is created.</param>
    /// <returns>The service info to use for initialization.</returns>
    private ServiceRegistrationInfo GetServiceInfoForInitialization(Service service, ServiceRegistrationInfo info, ref bool createdEphemeralSet)
    {
        if (!_trackerPopulationComplete)
        {
            // We need an ephemeral set for this pre-complete initialization.
            if (_ephemeralServiceInfo is null)
            {
                _ephemeralServiceInfo = new Dictionary<Service, ServiceRegistrationInfo>();
                createdEphemeralSet = true;
            }

            info = GetEphemeralServiceInfo(_ephemeralServiceInfo, service, info);
        }

        return info;
    }

    /// <summary>
    /// Populates service info by querying registration sources and adding derived registrations.
    /// </summary>
    /// <param name="service">The service being initialized.</param>
    /// <param name="info">The service info to populate.</param>
    /// <param name="isScopeIsolatedService"><see langword="true"/> when per-scope sources should be skipped.</param>
    /// <returns><see langword="true"/> when initialization completes.</returns>
    private bool PopulateServiceInfo(Service service, ServiceRegistrationInfo info, bool isScopeIsolatedService)
    {
        if (!info.IsInitializing)
        {
            BeginServiceInfoInitialization(service, info, SourcesToQuery());
        }

        info.InitializationDepth++;

        // Drain sources in-order; registrations can enqueue additional sources.
        while (info.HasSourcesToQuery)
        {
            var next = info.DequeueNextSource();

            // Null unless some multi-service component has held an implementation back, so this is a
            // field read for most containers.
            var held = _deferredSourceImplementations;

            // Do not query per-scope registration sources for isolated services. Anything held from
            // such a source is deliberately not applied - it has no place in an isolated resolve -
            // but it is released, because this service will never drain that source and the entry
            // would otherwise outlive the service info it keys on.
            if (isScopeIsolatedService && next is IPerScopeRegistrationSource)
            {
                held?.TryRemove((info, next), out _);
                continue;
            }

            // A thread that got a component from this source for another of its services may have
            // held it for this one, and querying the source again would create a second component.
            // TryGetValue is lock free where TryRemove takes the bucket lock whether it hits or misses.
            if (held is not null && held.ContainsKey((info, next)) && held.TryRemove((info, next), out var implementations))
            {
                ApplyHeldImplementations(info, implementations);
                continue;
            }

            QuerySource(service, info, next);
        }

        return true;
    }

    private void QuerySource(Service service, ServiceRegistrationInfo info, IRegistrationSource source)
    {
        using var provided = source.RegistrationsFor(service, _registrationAccessor).GetEnumerator();
        while (provided.MoveNext())
        {
            var registration = provided.Current;

            // The container is built on one thread, so nothing needs handing off before then.
            if (_ephemeralServiceInfo is not null || !ExposesOtherServices(registration, service))
            {
                AddRegistration(registration, preserveDefaults: true, originatingSource: source);
                continue;
            }

            // The rest of the source's answer is decided at once, so taking what another thread
            // held and holding for the other services cannot interleave with that thread.
            var remaining = new List<IComponentRegistration> { registration };
            while (provided.MoveNext())
            {
                remaining.Add(provided.Current);
            }

            HandOff(service, info, source, remaining);
            return;
        }
    }

    /// <summary>
    /// Adds the rest of a source's answer once it includes a component exposing other services. A
    /// component another thread already held for this service is taken in place of the equivalent one
    /// this thread got, and the new ones are held for the other services they expose.
    /// </summary>
    /// <param name="service">The service being initialized.</param>
    /// <param name="info">That service's info, whose monitor this thread holds.</param>
    /// <param name="source">The source that produced the components.</param>
    /// <param name="provided">The components, in the order the source returned them.</param>
    private void HandOff(Service service, ServiceRegistrationInfo info, IRegistrationSource source, List<IComponentRegistration> provided)
    {
        IReadOnlyList<IComponentRegistration>? taken = null;
        var heldFor = new List<Service>?[provided.Count];
        var replacement = new IComponentRegistration?[provided.Count];

        lock (_handoffLock)
        {
            _deferredSourceImplementations?.TryRemove((info, source), out taken);
            taken = MatchOrHold(service, info, source, provided, taken, replacement, heldFor);
        }

        if (replacement.Any(r => r is not null))
        {
            WaitUntilAdded(replacement.Where(r => r is not null)!);
        }

        try
        {
            for (var i = 0; i < provided.Count; i++)
            {
                if (replacement[i] is { } held)
                {
                    info.AddImplementation(held, preserveDefaults: true, originatedFromSource: true);
                }
                else
                {
                    AddRegistration(provided[i], preserveDefaults: true, originatingSource: source, heldFor[i]);
                }
            }
        }
        finally
        {
            lock (_handoffLock)
            {
                for (var i = 0; i < provided.Count; i++)
                {
                    if (heldFor[i] is not null)
                    {
                        _heldRegistrationsBeingAdded!.Remove(provided[i]);
                    }
                }

                Monitor.PulseAll(_handoffLock);
            }
        }

        // Held components this thread did not get from the source go after the ones it did.
        if (taken is { Count: > 0 })
        {
            ApplyHeldImplementations(info, taken);
        }
    }

    /// <summary>
    /// Pairs each component that exposes other services with an equivalent one another thread held for
    /// this service, and holds the rest for their other services. Called under <see cref="_handoffLock"/>.
    /// </summary>
    /// <param name="service">The service being initialized.</param>
    /// <param name="info">That service's info.</param>
    /// <param name="source">The source that produced the components.</param>
    /// <param name="provided">The components this thread got.</param>
    /// <param name="taken">The components another thread held for this service, if any.</param>
    /// <param name="replacement">Receives the held component to use in place of each provided one.</param>
    /// <param name="heldFor">Receives the services each provided component is held for.</param>
    /// <returns>The held components that matched none this thread got.</returns>
    private List<IComponentRegistration>? MatchOrHold(
        Service service,
        ServiceRegistrationInfo info,
        IRegistrationSource source,
        List<IComponentRegistration> provided,
        IReadOnlyList<IComponentRegistration>? taken,
        IComponentRegistration?[] replacement,
        List<Service>?[] heldFor)
    {
        var unmatched = taken is null ? null : new List<IComponentRegistration>(taken);
        for (var i = 0; i < provided.Count; i++)
        {
            if (!ExposesOtherServices(provided[i], service))
            {
                continue;
            }

            var candidate = provided[i];
            var match = unmatched?.FindIndex(held => IsEquivalent(held, candidate)) ?? -1;
            if (match >= 0)
            {
                replacement[i] = unmatched![match];
                unmatched.RemoveAt(match);
            }
            else
            {
                heldFor[i] = HoldForOtherServices(info, source, candidate);
            }
        }

        return unmatched;
    }

    /// <summary>
    /// Holds a component for the other services it exposes. Called under <see cref="_handoffLock"/>.
    /// </summary>
    /// <param name="info">The info of the service the component was produced for.</param>
    /// <param name="source">The source that produced the component.</param>
    /// <param name="provided">The component.</param>
    /// <returns>The services the component is held for, or <see langword="null"/> if none.</returns>
    private List<Service>? HoldForOtherServices(ServiceRegistrationInfo info, IRegistrationSource source, IComponentRegistration provided)
    {
        List<Service>? heldFor = null;
        foreach (var other in provided.Services)
        {
            var otherInfo = GetServiceInfo(other);

            // An initialized service takes the component now, as it always has. So does one this
            // thread is initializing further up its stack that has already queried this source, which
            // is where the component belongs in its order.
            // A service that is completing has closed itself to holds, so it takes the component now
            // as an initialized one does.
            if (otherInfo == info ||
                otherInfo.IsInitialized ||
                (Monitor.IsEntered(otherInfo) && !otherInfo.IsSourceQueued(source)) ||
                !otherInfo.TryAcceptHeldImplementations())
            {
                continue;
            }

            DeferSourceImplementation(otherInfo, source, provided);
            (heldFor ??= new List<Service>()).Add(other);
        }

        if (heldFor is not null)
        {
            (_heldRegistrationsBeingAdded ??= new Dictionary<IComponentRegistration, int>())[provided] = Environment.CurrentManagedThreadId;
        }

        return heldFor;
    }

    /// <summary>
    /// Applies components held for a service, once the threads that held them have finished adding them.
    /// </summary>
    /// <param name="info">The service info, whose monitor this thread holds.</param>
    /// <param name="implementations">The held components.</param>
    private void ApplyHeldImplementations(ServiceRegistrationInfo info, IReadOnlyList<IComponentRegistration> implementations)
    {
        WaitUntilAdded(implementations);
        foreach (var provided in implementations)
        {
            info.AddImplementation(provided, preserveDefaults: true, originatedFromSource: true);
        }
    }

    /// <summary>
    /// Waits until the threads that held these components have finished adding them.
    /// </summary>
    /// <param name="implementations">The held components.</param>
    /// <remarks>
    /// The holding thread raises <see cref="Registered"/> before it builds the pipeline (#1503), so a
    /// held component is not ready until that thread finishes. It runs no source and enters no monitor
    /// meanwhile, so the wait ends. A component this thread is adding is not waited for, which is what
    /// happens on one thread.
    /// </remarks>
    private void WaitUntilAdded(IEnumerable<IComponentRegistration> implementations)
    {
        lock (_handoffLock)
        {
            var adding = _heldRegistrationsBeingAdded;
            if (adding is null)
            {
                return;
            }

            var thisThread = Environment.CurrentManagedThreadId;
            foreach (var provided in implementations)
            {
                while (adding.TryGetValue(provided, out var addingThread) && addingThread != thisThread)
                {
                    Monitor.Wait(_handoffLock);
                }
            }
        }
    }

    /// <summary>
    /// Applies anything still held for a service and marks it initialized.
    /// </summary>
    /// <param name="info">The service info, whose monitor this thread holds.</param>
    /// <remarks>
    /// Anything still held was produced by a source this service had already queried, so it arrived too
    /// late for its place in source order and goes last, as it would had this service been resolved
    /// first on one thread. Closing the service to holds first means nothing is held for it once it
    /// completes, and costs no shared lock unless something was held for it.
    /// </remarks>
    private void CompleteInitialization(ServiceRegistrationInfo info)
    {
        if (_ephemeralServiceInfo is not null || info.CloseToHeldImplementations())
        {
            info.CompleteInitialization();
            return;
        }

        List<IReadOnlyList<IComponentRegistration>>? late = null;
        lock (_handoffLock)
        {
            var held = _deferredSourceImplementations!;
            foreach (var entry in held)
            {
                if (entry.Key.Info == info && held.TryRemove(entry.Key, out var implementations))
                {
                    (late ??= new List<IReadOnlyList<IComponentRegistration>>()).Add(implementations);
                }
            }

            info.CloseHeldImplementations();
        }

        if (late is not null)
        {
            foreach (var implementations in late)
            {
                ApplyHeldImplementations(info, implementations);
            }
        }

        info.CompleteInitialization();
    }

    /// <summary>
    /// Seeds service info with middleware and registration sources.
    /// </summary>
    /// <param name="service">The service being initialized.</param>
    /// <param name="info">The service info to update.</param>
    /// <param name="registrationSources">Sources to query for registrations.</param>
    private void BeginServiceInfoInitialization(Service service, ServiceRegistrationInfo info, IEnumerable<IRegistrationSource> registrationSources)
    {
        // Add any additional service pipeline configuration from external sources.
        foreach (var servicePipelineSource in _servicePipelineSources)
        {
            servicePipelineSource.ProvideMiddleware(service, this, info);
        }

        info.BeginInitialization(registrationSources);
    }

    private IRegistrationSource[] SourcesToQuery()
    {
        // Enumerating the stack gives the sources most recently added first, the order to query them in.
        return _sourcesToQuery ??= _dynamicRegistrationSources.ToArray();
    }

    /// <summary>
    /// Gets or creates the service info entry for a service key.
    /// </summary>
    /// <param name="service">The service key.</param>
    /// <returns>The service info entry.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ServiceRegistrationInfo GetServiceInfo(Service service)
    {
        return _serviceInfo.GetOrAdd(service, _regInfoFactory);
    }

    /// <summary>
    /// Implementations held for a service that has not drained the producing source yet. The value
    /// is replaced rather than mutated, so a concurrent reader never sees a half-built entry.
    /// </summary>
    private sealed class DeferredImplementationMap
        : ConcurrentDictionary<(ServiceRegistrationInfo Info, IRegistrationSource Source), IReadOnlyList<IComponentRegistration>>
    {
    }
}
