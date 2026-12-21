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

    [SuppressMessage(
        "CodeQuality",
        "IDE0052:Remove unread private members",
        Justification = "Intentionally holding a reference to the reflection cache in the tracker to keep the shared instance 'alive'.")]
    private readonly ReflectionCacheSet _capturedReflectionCache;

    /// <summary>
    /// Passed to sources. Replaced for each inquiry before the tracker is complete and once when it
    /// completes, so a source that keeps what it made for a registry, keyed on this, drops what it
    /// made while the registry could still change.
    /// </summary>
    private Func<Service, IEnumerable<ServiceRegistration>> _registrationAccessor;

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
    /// Registrations a source returned for one of several services they expose, with the thread that
    /// lists each, raises <see cref="Registered"/> and builds its pipeline. The other services only
    /// add it. Created when a source first returns one.
    /// </summary>
    private ConcurrentDictionary<IComponentRegistration, SharedRegistrationClaim>? _sharedRegistrations;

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
    {
        if (registration == null)
        {
            throw new ArgumentNullException(nameof(registration));
        }

        registration = AdaptRegistration(registration, isShared: false);

        // Registrations built by the registration builders hold an array, which avoids an
        // enumerator allocation per registration.
        if (registration.Services is Service[] services)
        {
            foreach (var service in services)
            {
                AddImplementation(service, registration, preserveDefaults, originatingSource);
            }
        }
        else
        {
            foreach (var service in registration.Services)
            {
                AddImplementation(service, registration, preserveDefaults, originatingSource);
            }
        }

        // Only when we are keeping the populated service information will we store registrations and
        // build pipelines for them. Issue #1542: a load-context scope's lookup of a collectible
        // service still needs the pipeline, but this registry must not keep the registration.
        if (_ephemeralServiceInfo is null)
        {
            if (ShouldKeepRegistration(registration, originatingSource is not null))
            {
                Enqueue(registration);
            }

            RaiseRegisteredAndBuild(registration, buildPipeline: originatingSource is not null);
        }
    }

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
        // Issue #1500: middleware doesn't depend on registrations, so this doesn't wait for a
        // registration another thread is still preparing.
        var info = TryGetInitializedServiceInfo(service) ?? GetOrInitializeServiceInfo(service);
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
        _registrationAccessor = ServiceRegistrationsFor;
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
    /// Adapts a registration before this registry adds it.
    /// </summary>
    /// <param name="registration">The registration.</param>
    /// <param name="isShared">Whether a source returned it for one of several services it exposes, in
    /// which case each of them must get the same adapted registration.</param>
    /// <returns>The registration to add.</returns>
    private protected virtual IComponentRegistration AdaptRegistration(IComponentRegistration registration, bool isShared)
        => registration;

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
            TrackedMonitor.Enter(info, ref lockTaken);
            AutofacMetrics.RecordLockContention("Service", instrumentationService, wait.GetElapsedTime());
        }
        else
        {
            TrackedMonitor.Enter(info, ref lockTaken);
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

    private static bool ExposesOnly(IComponentRegistration registration, Service service)
    {
        // Registrations built by the registration builders hold an array, which avoids an
        // enumerator allocation per registration.
        if (registration.Services is Service[] services)
        {
            return services.Length == 1 && services[0].Equals(service);
        }

        var exposesService = false;
        foreach (var exposed in registration.Services)
        {
            if (!exposed.Equals(service))
            {
                return false;
            }

            exposesService = true;
        }

        return exposesService;
    }

    private static bool Exposes(IComponentRegistration registration, Service service)
    {
        if (registration.Services is Service[] services)
        {
            return Array.IndexOf(services, service) >= 0;
        }

        return registration.Services.Contains(service);
    }

    private static bool IsDeadlock(Exception exception)
    {
        // Activation wraps an exception from a component's constructor, so a deadlock found while a
        // source resolves something can arrive wrapped.
        var current = exception;
        while (current is not DeadlockDetectedException)
        {
            if (current.InnerException is not { } inner)
            {
                return false;
            }

            current = inner;
        }

        return true;
    }

    /// <summary>
    /// Puts back the per-scope sources an isolated lookup skipped before it failed, so a lookup that
    /// isn't isolated and continues the info queries them.
    /// </summary>
    /// <param name="info">The service info.</param>
    /// <param name="skipped">The sources skipped, in the order they were skipped.</param>
    private static void RequeueSkippedSources(ServiceRegistrationInfo info, List<(IRegistrationSource Source, int AlreadyAdded)> skipped)
    {
        // Requeued sources are queried last in first, so these go in reverse to keep their order.
        for (var i = skipped.Count - 1; i >= 0; i--)
        {
            info.RequeueInterruptedSource(skipped[i].Source, skipped[i].AlreadyAdded);
        }
    }

    /// <summary>
    /// Checks whether a collectible service looked up from a load-context scope should be dropped
    /// from this registry once the lookup finishes. Explicit registrations are kept.
    /// </summary>
    /// <param name="service">The service that was looked up.</param>
    /// <param name="info">Its info after the lookup.</param>
    /// <returns><see langword="true"/> if the registry should forget the service.</returns>
    private static bool ShouldForgetCollectibleService(Service service, ServiceRegistrationInfo info)
        => CollectibleService.InvolvesCollectibleTypes(service) && !info.HasExplicitImplementations;

    /// <summary>
    /// Checks whether this registry should keep a registration after adding it. Source-built
    /// registrations of collectible services looked up from a load-context scope are returned to
    /// that lookup and then released.
    /// </summary>
    /// <param name="registration">The registration that was added.</param>
    /// <param name="fromSource">Whether a registration source provided it.</param>
    /// <returns><see langword="true"/> if the registration should stay on this registry.</returns>
    private bool ShouldKeepRegistration(IComponentRegistration registration, bool fromSource)
    {
        if (!fromSource)
        {
            return true;
        }

        if (registration.Services is Service[] services)
        {
            foreach (var service in services)
            {
                if (IsIsolatedCollectibleLookup(service))
                {
                    return false;
                }
            }
        }
        else
        {
            foreach (var service in registration.Services)
            {
                if (IsIsolatedCollectibleLookup(service))
                {
                    return false;
                }
            }
        }

        return !CollectibleService.TypeInvolvesCollectibleTypes(registration.Activator.LimitType) || !IsAnyIsolatedLookupRunning(registration);
    }

    /// <summary>
    /// Checks whether a service is currently being initialized by an isolated lookup and involves
    /// collectible types.
    /// </summary>
    /// <param name="service">The service to inspect.</param>
    /// <returns><see langword="true"/> if the lookup should not keep collectible registrations.</returns>
    private bool IsIsolatedCollectibleLookup(Service service)
        => CollectibleService.InvolvesCollectibleTypes(service)
            && _serviceInfo.TryGetValue(service, out var info)
            && info.IsolatedLookupRunning;

    /// <summary>
    /// Checks whether any service of a registration is in an isolated lookup.
    /// </summary>
    /// <param name="registration">The registration whose services to inspect.</param>
    /// <returns><see langword="true"/> if an isolated lookup of one of those services is running.</returns>
    private bool IsAnyIsolatedLookupRunning(IComponentRegistration registration)
    {
        foreach (var service in registration.Services)
        {
            if (_serviceInfo.TryGetValue(service, out var info) && info.IsolatedLookupRunning)
            {
                return true;
            }
        }

        return false;
    }

    private void Enqueue(IComponentRegistration registration)
    {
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
    }

    private void RaiseRegisteredAndBuild(IComponentRegistration registration, bool buildPipeline)
    {
        // Issue #1503: Registered comes first so handlers can attach to PipelineBuilding, which
        // throws once the pipeline exists.
        // Issue #1500: a thread doing this is the last chosen to break a deadlock, because an
        // exception here leaves the registration without a pipeline.
        DeadlockDetector.BeginPreparing();
        try
        {
            var handler = Registered;
            handler?.Invoke(this, registration);

            if (buildPipeline)
            {
                registration.BuildResolvePipeline(this);
            }
        }
        finally
        {
            DeadlockDetector.EndPreparing();
        }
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
        var info = TryGetInitializedServiceInfo(service) ?? GetOrInitializeServiceInfo(service);

        // Issue #1500: a registration another thread is still preparing is waited for here, where a
        // lookup already waits for a thread initializing the service, rather than in the resolve
        // pipeline, where a shared-instance lock can be held.
        info.WaitForPendingRegistrations();
        return info;
    }

    /// <summary>
    /// Gets the service info if it is already initialized.
    /// </summary>
    /// <param name="service">The service being queried.</param>
    /// <returns>The service info, or <see langword="null"/> if it isn't initialized.</returns>
    /// <remarks>
    /// Kept out of <see cref="GetOrInitializeServiceInfo"/>, whose exception handling costs a warm
    /// lookup time.
    /// </remarks>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private ServiceRegistrationInfo? TryGetInitializedServiceInfo(Service service)
        => service is not ScopeIsolatedService && _serviceInfo.TryGetValue(service, out var existing) && existing.IsInitialized
            ? existing
            : null;

    /// <summary>
    /// Ensures the service info is initialized and returns it.
    /// </summary>
    /// <param name="service">The service being queried.</param>
    /// <returns>The initialized service info.</returns>
    private ServiceRegistrationInfo GetOrInitializeServiceInfo(Service service)
    {
        // Issue #1500: an info dropped while this thread waited for its lock is no longer the
        // registry's, so the service is looked up again.
        var info = InitializeServiceInfo(service);
        while (info.IsDiscarded)
        {
            info = InitializeServiceInfo(service);
        }

        return info;
    }

    /// <summary>
    /// Initializes the registry's info for a service, unless it was dropped while this thread waited
    /// for its lock.
    /// </summary>
    /// <param name="service">The service being queried.</param>
    /// <returns>The initialized service info, or a discarded one.</returns>
    private ServiceRegistrationInfo InitializeServiceInfo(Service service)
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
        var stepStarted = false;
        try
        {
            EnterServiceInfoLock(info, instrumentationService, ref lockTaken);

            if (info.IsInitialized || info.IsDiscarded)
            {
                return info;
            }

            // Counted before anything can throw, so the decrement in finally always has a matching
            // increment.
            info.InitializationDepth = checked((ushort)(info.InitializationDepth + 1));
            stepStarted = true;

            // A nested pass, started by a source looking up this service, isn't isolated itself.
            var ownsIsolatedLookup = isScopeIsolatedService && !info.IsolatedLookupRunning;
            info.IsolatedLookupRunning |= isScopeIsolatedService;
            try
            {
                succeeded = PopulateServiceInfo(service, info, isScopeIsolatedService);
            }
            finally
            {
                if (ownsIsolatedLookup)
                {
                    info.IsolatedLookupRunning = false;
                }
            }
        }
        finally
        {
            // Issue #1500: taking the lock throws if waiting for it would deadlock, and the service
            // then belongs to the thread that holds it.
            if (lockTaken)
            {
                EndInitializationStep(service, info, stepStarted, succeeded, isScopeIsolatedService);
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
    /// Ends this thread's part in initializing a service, completing it when the outermost part
    /// succeeded, and releases the service's lock.
    /// </summary>
    /// <param name="service">The service.</param>
    /// <param name="info">Its info, whose lock this thread holds.</param>
    /// <param name="stepStarted">Whether this thread counted a step, rather than finding the service
    /// already initialized.</param>
    /// <param name="succeeded">Whether this part finished querying sources.</param>
    /// <param name="isScopeIsolatedService">Whether the inquiry was isolated to a scope.</param>
    private void EndInitializationStep(Service service, ServiceRegistrationInfo info, bool stepStarted, bool succeeded, bool isScopeIsolatedService)
    {
        if (stepStarted && --info.InitializationDepth == 0)
        {
            if (succeeded)
            {
                info.CompleteInitialization();
            }

            // An isolated lookup that finds no registrations or custom middleware isn't remembered, so
            // a load-context scope's types aren't kept. Issue #1500: nor is one that fails; a lookup
            // that fails after finding something leaves the info for the next lookup to continue.
            // Issue #1542: a collectible service with only source-built registrations is forgotten
            // too, so closing an open generic over a plugin type does not pin the load context.
            if (isScopeIsolatedService && (info.TryDiscard() || ShouldForgetCollectibleService(service, info)))
            {
                _serviceInfo.TryRemove(service, out _);
                _ephemeralServiceInfo?.Remove(service);
            }
        }

        TrackedMonitor.Exit(info);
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

                // Registrations can still change until the registry is complete, so a source that keeps
                // what it made gets a new key for each pass and sees the latest configuration.
                _registrationAccessor = ServiceRegistrationsFor;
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

        // Drain sources in-order; registrations can enqueue additional sources.
        List<(IRegistrationSource Source, int AlreadyAdded)>? skipped = null;
        try
        {
            while (info.HasSourcesToQuery)
            {
                var next = info.DequeueNextSource(out var alreadyAdded);

                // Do not query per-scope registration sources for isolated services.
                if (isScopeIsolatedService && next is IPerScopeRegistrationSource)
                {
                    (skipped ??= new List<(IRegistrationSource Source, int AlreadyAdded)>()).Add((next, alreadyAdded));
                    continue;
                }

                QuerySource(next, service, info, alreadyAdded);
            }
        }
        catch when (skipped is not null)
        {
            RequeueSkippedSources(info, skipped);
            throw;
        }

        return true;
    }

    /// <summary>
    /// Queries a source for a service and adds what it returns.
    /// </summary>
    /// <param name="source">The source.</param>
    /// <param name="service">The service being initialized.</param>
    /// <param name="info">That service's info, whose monitor this thread holds.</param>
    /// <param name="alreadyAdded">How many of the source's registrations were added by an earlier,
    /// interrupted query, to skip.</param>
    /// <remarks>
    /// Each registration is added as it is returned, because a source can look up the service it is
    /// returning registrations for and expect to see the ones it already returned.
    /// </remarks>
    private void QuerySource(IRegistrationSource source, Service service, ServiceRegistrationInfo info, int alreadyAdded)
    {
        // Read now, because an isolated lookup the source starts sets it until its finally block, which
        // runs after this method's exception filter.
        var isInIsolatedLookup = info.IsolatedLookupRunning;
        var returned = 0;
        try
        {
            foreach (var provided in source.RegistrationsFor(service, _registrationAccessor))
            {
                // Counted before it is added, because an add that throws has already recorded it.
                if (returned++ < alreadyAdded)
                {
                    continue;
                }

                if (ExposesOnly(provided, service))
                {
                    AddRegistration(provided, preserveDefaults: true, originatingSource: source);
                }
                else
                {
                    AddSharedRegistration(service, info, provided);
                }
            }
        }
        catch (Exception ex) when (isInIsolatedLookup || IsDeadlock(ex))
        {
            // Issue #1500: the next lookup of this service asks the source again, and skips what it
            // returned before it was stopped. A failed isolated lookup that found something leaves the
            // info for the next lookup to continue, so a source that threw in it, or in a nested pass a
            // source started by looking up this service, is asked again, as on a fresh start.
            info.RequeueInterruptedSource(source, Math.Max(returned, alreadyAdded));
            throw;
        }
    }

    /// <summary>
    /// Adds a component a source returned for one of several services it exposes.
    /// </summary>
    /// <param name="service">The service the source was queried for.</param>
    /// <param name="info">That service's info, whose monitor this thread holds.</param>
    /// <param name="provided">The component.</param>
    /// <remarks>
    /// <para>
    /// Services are initialized under their own monitors, so the component is added only
    /// for the service being initialized. Each other service it exposes queries the source itself, and
    /// a source that shares the component returns the same registration again.
    /// </para>
    /// <para>
    /// Whichever service adds the registration first raises <see cref="Registered"/> and builds its
    /// pipeline before that service is initialized. Another service can be initialized on another
    /// thread meanwhile. That service records the registration as pending, and lookups of it wait in
    /// <see cref="GetInitializedServiceInfo"/>, after its monitor is released.
    /// </para>
    /// </remarks>
    private void AddSharedRegistration(Service service, ServiceRegistrationInfo info, IComponentRegistration provided)
    {
        if (!Exposes(provided, service))
        {
            return;
        }

        // The container is built on one thread, and nothing is kept from initializing a service
        // before then, so the registration needn't be adapted the same way for each service.
        if (_ephemeralServiceInfo is not null)
        {
            info.AddImplementation(AdaptRegistration(provided, isShared: false), preserveDefaults: true, originatedFromSource: true);
            return;
        }

        var registration = AdaptRegistration(provided, isShared: true);
        info.AddImplementation(registration, preserveDefaults: true, originatedFromSource: true);

        var shared = _sharedRegistrations;
        if (shared is null)
        {
            shared = new ConcurrentDictionary<IComponentRegistration, SharedRegistrationClaim>();
            shared = Interlocked.CompareExchange(ref _sharedRegistrations, shared, null) ?? shared;
        }

        // The claim is made before it is published, so a thread that loses finds it unfinished until
        // the winner is done.
        var claim = new SharedRegistrationClaim(registration);
        var existing = shared.GetOrAdd(registration, claim);
        if (!ReferenceEquals(existing, claim))
        {
            if (!existing.IsFinished)
            {
                info.AddPendingRegistration(existing);
            }

            return;
        }

        try
        {
            if (ShouldKeepRegistration(registration, fromSource: true))
            {
                Enqueue(registration);
            }

            RaiseRegisteredAndBuild(registration, buildPipeline: true);
        }
        finally
        {
            claim.Finish();

            // Issue #1542: the claim table keys on the registration, so a collectible registration
            // would pin the load context if it stayed there after the lookup.
            if (!ShouldKeepRegistration(registration, fromSource: true))
            {
                shared.TryRemove(registration, out _);
            }
        }
    }

    /// <summary>
    /// Seeds service info with middleware and registration sources.
    /// </summary>
    /// <param name="service">The service being initialized.</param>
    /// <param name="info">The service info to update.</param>
    /// <param name="registrationSources">Sources to query for registrations.</param>
    private void BeginServiceInfoInitialization(Service service, ServiceRegistrationInfo info, IEnumerable<IRegistrationSource> registrationSources)
    {
        // Add any additional service pipeline configuration from external sources. Issue #1500: if one
        // throws, for instance when a deadlock stops it looking up another service, what it added is
        // removed and it is asked again, but the sources before it aren't, so the next lookup doesn't
        // add their middleware twice.
        //
        // A source that looks up this service starts a nested pass, which provides the sources after
        // it and builds the pipeline. Each source is counted before it is asked, so that pass doesn't
        // ask it again. What it adds after the lookup isn't in the pipeline, so it is removed if the
        // source throws, and the source isn't asked again.
        while (info.MiddlewareSourcesProvided < _servicePipelineSources.Count)
        {
            var i = info.MiddlewareSourcesProvided;
            info.MiddlewareSourcesProvided = checked((ushort)(i + 1));
            var before = info.SnapshotServiceMiddleware();
            try
            {
                _servicePipelineSources[i].ProvideMiddleware(service, this, info);
            }
            catch
            {
                if (info.IsInitializing)
                {
                    info.RestoreServiceMiddleware(info.MiddlewareAtNestedBuild);
                }
                else
                {
                    // A nested pass started by this source may have provided later sources before one
                    // threw; that one is already rolled back, and this removes what the others added.
                    info.RestoreServiceMiddleware(before);
                    info.MiddlewareSourcesProvided = i;
                }

                throw;
            }
        }

        if (!info.IsInitializing)
        {
            info.BeginInitialization(registrationSources);

            // A nested pass, started by a middleware source looking up this service.
            if (info.InitializationDepth > 1)
            {
                info.MiddlewareAtNestedBuild = info.SnapshotServiceMiddleware();
            }
        }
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
}
