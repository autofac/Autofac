// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Globalization;
using System.Runtime.CompilerServices;
using Autofac.Core.Resolving.Pipeline;

namespace Autofac.Core.Registration;

/// <summary>
/// Tracks the services known to the registry.
/// </summary>
internal sealed class ServiceRegistrationInfo : TrackedMonitor, IResolvePipelineBuilder
{
    /// <summary>
    /// Stands in for the sources of an info its registry dropped before it was initialized.
    /// </summary>
    private static readonly object _discarded = new();

    private readonly Service _service;

    /// <summary>
    ///  List of implicit default service implementations. Overriding default implementations are appended to the end,
    ///  so the enumeration should begin from the end too, and the most default implementation comes last.
    /// </summary>
    private List<IComponentRegistration>? _defaultImplementations;

    private volatile bool _isInitialized;

    private IComponentRegistration? _fixedRegistration;

    /// <summary>
    ///  List of service implementations coming from sources. Sources have priority over preserve-default implementations.
    ///  Implementations from sources are enumerated in preserve-default order, so the most default implementation comes first.
    /// </summary>
    private List<IComponentRegistration>? _sourceImplementations;

    /// <summary>
    ///  List of explicit service implementations specified with the PreserveExistingDefaults option.
    ///  Enumerated in preserve-defaults order, so the most default implementation comes first.
    /// </summary>
    private List<IComponentRegistration>? _preserveDefaultImplementations;

    [SuppressMessage("Microsoft.ApiDesignGuidelines", "CA2213", Justification = "The creator of the component registration is responsible for disposal.")]
    private IComponentRegistration? _defaultImplementation;

    /// <summary>
    /// Used for bookkeeping so that the same source is not queried twice (may be null). The array
    /// can be shared with other services and is never written to; sources before
    /// <see cref="_nextSourceToQuery"/> have been queried. Replaced by a
    /// <see cref="RecoveryState"/> holding the array when recovery needs more, which is rare, so
    /// each service doesn't carry those fields. Once initialized, holds what
    /// <see cref="PerScopeImplementations"/> returns instead.
    /// </summary>
    private object? _sourcesToQuery;

    /// <summary>
    /// This and the other counters are <see langword="ushort"/> to keep the info small, and
    /// their increments are checked, so going past 65,535 throws rather than wraps.
    /// </summary>
    private ushort _nextSourceToQuery;

    private IResolvePipeline? _resolvePipeline;

    /// <summary>
    /// Registrations this service shares with services initialized on other threads,
    /// added while one of those threads was still raising their registered event. Written under this
    /// service's monitor before it is initialized, then read without a lock, and cleared once every
    /// one is ready.
    /// </summary>
    private List<SharedRegistrationClaim>? _pendingRegistrations;

    private IResolvePipelineBuilder? _customPipelineBuilder;

    /// <summary>
    /// Initializes a new instance of the <see cref="ServiceRegistrationInfo"/> class.
    /// </summary>
    /// <param name="service">The tracked service.</param>
    public ServiceRegistrationInfo(Service service) => _service = service;

    /// <summary>
    /// Gets a value indicating whether the first time a service is requested, initialization (e.g. reading from sources)
    /// happens. This value will then be set to true. Calling many methods on this type before
    /// initialization is an error.
    /// </summary>
    public bool IsInitialized
    {
        get => _isInitialized;
        private set => _isInitialized = value;
    }

    /// <summary>
    /// Gets or sets a value representing the current initialization depth. Will always be zero for initialized service blocks.
    /// </summary>
    public ushort InitializationDepth
    {
        get; set;
    }

    /// <summary>
    /// Gets or sets how many of the registry's middleware sources have provided middleware for this
    /// service, so one that throws is asked again without asking those before it twice.
    /// </summary>
    public ushort MiddlewareSourcesProvided
    {
        get; set;
    }

    /// <summary>
    /// Gets or sets a value indicating whether an isolated lookup of this service is running.
    /// </summary>
    public bool IsolatedLookupRunning
    {
        get; set;
    }

    /// <summary>
    /// Gets or sets the service middleware as it was when a nested pass built the service pipeline,
    /// for a middleware source that looked up this service and then threw. Set only while initializing.
    /// </summary>
    public IResolvePipelineBuilder? MiddlewareAtNestedBuild
    {
        get
        {
            return (_sourcesToQuery as RecoveryState)?.MiddlewareAtNestedBuild;
        }

        set
        {
            if (value is not null || _sourcesToQuery is RecoveryState)
            {
                Recovery.MiddlewareAtNestedBuild = value;
            }
        }
    }

    /// <summary>
    /// Gets the known implementations. The first implementation is a default one.
    /// </summary>
    public IEnumerable<IComponentRegistration> Implementations
    {
        get
        {
            RequiresInitialization();

            if (_fixedRegistration is object)
            {
                yield return _fixedRegistration;
            }

            var defaultImpls = _defaultImplementations;

            for (var defaultReverseIdx = (defaultImpls?.Count ?? 0) - 1; defaultReverseIdx >= 0; defaultReverseIdx--)
            {
                yield return defaultImpls![defaultReverseIdx];
            }

            if (_sourceImplementations is not null)
            {
                foreach (var item in _sourceImplementations)
                {
                    yield return item;
                }
            }

            if (_preserveDefaultImplementations is not null)
            {
                foreach (var item in _preserveDefaultImplementations)
                {
                    yield return item;
                }
            }
        }
    }

    /// <summary>
    /// Gets the service pipeline. Will throw if not initialized.
    /// </summary>
    public IResolvePipeline ServicePipeline => _resolvePipeline ?? throw new InvalidOperationException(ServiceRegistrationInfoResources.NotInitialized);

    /// <summary>
    /// Gets a value indicating whether any implementations are known.
    /// </summary>
    public bool IsRegistered
    {
        get
        {
            RequiresInitialization();
            return Any;
        }
    }

    /// <summary>
    /// Gets a value indicating whether any implementations are known, including a fixed registration.
    /// </summary>
    public bool HasImplementations
    {
        get
        {
            RequiresInitialization();
            return _fixedRegistration is not null || Any;
        }
    }

    /// <summary>
    /// Gets a value indicating whether any registrations, including a composite, or custom service
    /// middleware are known, so the registry keeps the info whatever a lookup finds. Doesn't require
    /// initialization.
    /// </summary>
    public bool HasRegistrationsOrMiddleware => Any || _fixedRegistration is not null || _customPipelineBuilder is not null;

    /// <summary>
    /// Gets a value indicating whether this registration info has any custom service middleware registered.
    /// </summary>
    public bool HasCustomServiceMiddleware
    {
        get
        {
            RequiresInitialization();
            return _customPipelineBuilder is not null;
        }
    }

    /// <summary>
    /// Gets the set of all middleware registered against the service (excluding the default middleware).
    /// </summary>
    public IEnumerable<IResolveMiddleware> ServiceMiddleware
    {
        get
        {
            if (_customPipelineBuilder is null)
            {
                return Enumerable.Empty<IResolveMiddleware>();
            }

            return _customPipelineBuilder.Middleware.Where(t => !ServicePipelines.IsDefaultMiddleware(t));
        }
    }

    /// <summary>
    /// Gets a value indicating whether this service info is initializing.
    /// </summary>
    public bool IsInitializing => !IsInitialized && _sourcesToQuery is not null;

    /// <summary>
    /// Gets a value indicating whether <see cref="TryDiscard"/> dropped this info before it was
    /// initialized, so a thread that waited for its lock must look the service up again.
    /// </summary>
    public bool IsDiscarded => ReferenceEquals(_sourcesToQuery, _discarded);

    /// <summary>
    /// Gets how many registrations sources have added so far.
    /// </summary>
    public int SourceImplementationCount => _sourceImplementations?.Count ?? 0;

    /// <summary>
    /// Gets or sets how many of the registrations sources added go after those the source being
    /// queried adds, so a source asked after others it was skipped ahead of adds its registrations
    /// where it would have.
    /// </summary>
    public int InsertSourceImplementationsBeforeLast
    {
        get
        {
            return (_sourcesToQuery as RecoveryState)?.InsertBeforeLast ?? 0;
        }

        set
        {
            if (value != 0 || _sourcesToQuery is RecoveryState)
            {
                Recovery.InsertBeforeLast = value;
            }
        }
    }

    /// <summary>
    /// Gets a value indicating whether there are any sources left to query.
    /// </summary>
    public bool HasSourcesToQuery => IsInitializing && (InterruptedSources is { Count: > 0 } || _nextSourceToQuery < SourcesToQuery.Length);

    /// <inheritdoc/>
    IEnumerable<IResolveMiddleware> IResolvePipelineBuilder.Middleware => ServiceMiddleware;

    /// <inheritdoc/>
    PipelineType IResolvePipelineBuilder.Type => PipelineType.Service;

    private IRegistrationSource[] SourcesToQuery => _sourcesToQuery as IRegistrationSource[] ?? ((RecoveryState)_sourcesToQuery!).Sources;

    private List<(IRegistrationSource Source, int AlreadyAdded, int InsertBeforeLast)>? InterruptedSources => (_sourcesToQuery as RecoveryState)?.InterruptedSources;

    /// <summary>
    /// Gets the implementations an <see cref="IPerScopeRegistrationSource"/> provided: one
    /// <see cref="IComponentRegistration"/>, a list of them, or <see langword="null"/>.
    /// </summary>
    private object? PerScopeImplementations => IsInitialized ? _sourcesToQuery : (_sourcesToQuery as RecoveryState)?.PerScopeImplementations;

    private RecoveryState Recovery
    {
        get
        {
            EnforceDuringInitialization();
            if (_sourcesToQuery is not RecoveryState recovery)
            {
                recovery = new RecoveryState((IRegistrationSource[])_sourcesToQuery!);
                _sourcesToQuery = recovery;
            }

            return recovery;
        }
    }

    private bool Any
        => _defaultImplementations is not null ||
        _sourceImplementations is not null ||
        _preserveDefaultImplementations is not null;

    /// <summary>
    /// Copies <see cref="Implementations"/> into a new list, converting each one.
    /// </summary>
    /// <typeparam name="TState">The type of the state passed to <paramref name="select"/>.</typeparam>
    /// <typeparam name="TResult">The type of the list items.</typeparam>
    /// <param name="state">The state passed to <paramref name="select"/>.</param>
    /// <param name="select">Converts an implementation into a list item.</param>
    /// <returns>The converted implementations, in the order <see cref="Implementations"/> has.</returns>
    public List<TResult> ImplementationsToList<TState, TResult>(TState state, Func<TState, IComponentRegistration, TResult> select)
    {
        RequiresInitialization();

        var defaultImpls = _defaultImplementations;
        var count = (_fixedRegistration is null ? 0 : 1) +
            (defaultImpls?.Count ?? 0) +
            (_sourceImplementations?.Count ?? 0) +
            (_preserveDefaultImplementations?.Count ?? 0);
        var list = new List<TResult>(count);

        if (_fixedRegistration is not null)
        {
            list.Add(select(state, _fixedRegistration));
        }

        for (var defaultReverseIdx = (defaultImpls?.Count ?? 0) - 1; defaultReverseIdx >= 0; defaultReverseIdx--)
        {
            list.Add(select(state, defaultImpls![defaultReverseIdx]));
        }

        AddAll(list, _sourceImplementations, state, select);
        AddAll(list, _preserveDefaultImplementations, state, select);

        return list;
    }

    /// <summary>
    /// Add an implementation for the service.
    /// </summary>
    /// <param name="registration">The component registration.</param>
    /// <param name="preserveDefaults">Whether to preserve the defaults.</param>
    /// <param name="originatedFromSource">Whether the registration originated from a dynamic source.</param>
    public void AddImplementation(IComponentRegistration registration, bool preserveDefaults, bool originatedFromSource)
    {
        if (registration.Options.HasOption(RegistrationOptions.Fixed))
        {
            if (_fixedRegistration is null || !originatedFromSource)
            {
                _fixedRegistration = registration;
            }
        }
        else if (preserveDefaults)
        {
            if (originatedFromSource)
            {
                _sourceImplementations ??= new List<IComponentRegistration>();
                var insertBeforeLast = (_sourcesToQuery as RecoveryState)?.InsertBeforeLast ?? 0;
                _sourceImplementations.Insert(_sourceImplementations.Count - insertBeforeLast, registration);
            }
            else
            {
                _preserveDefaultImplementations ??= new List<IComponentRegistration>();
                _preserveDefaultImplementations.Add(registration);
            }
        }
        else
        {
            if (originatedFromSource)
            {
                throw new ArgumentOutOfRangeException(nameof(originatedFromSource));
            }

            _defaultImplementations ??= new List<IComponentRegistration>();
            _defaultImplementations.Add(registration);
        }

        _defaultImplementation = null;
    }

    /// <summary>
    /// Records that an <see cref="IPerScopeRegistrationSource"/> provided an implementation, which
    /// must already have been added.
    /// </summary>
    /// <param name="registration">The implementation.</param>
    public void AddPerScopeImplementation(IComponentRegistration registration)
    {
        var recovery = Recovery;
        recovery.PerScopeImplementations = recovery.PerScopeImplementations switch
        {
            null => registration,
            List<IComponentRegistration> list => Append(list, registration),
            var single => new List<IComponentRegistration> { (IComponentRegistration)single, registration },
        };

        static List<IComponentRegistration> Append(List<IComponentRegistration> list, IComponentRegistration registration)
        {
            list.Add(registration);
            return list;
        }
    }

    /// <summary>
    /// Copies <see cref="Implementations"/> into a new list, leaving out those an
    /// <see cref="IPerScopeRegistrationSource"/> provided.
    /// </summary>
    /// <returns>The implementations, in the order <see cref="Implementations"/> has.</returns>
    public IReadOnlyList<IComponentRegistration> ImplementationsNotFromPerScopeSources()
    {
        var implementations = ImplementationsToList<object?, IComponentRegistration>(null, static (_, implementation) => implementation);
        var perScope = PerScopeImplementations;
        if (perScope is null)
        {
            return implementations;
        }

        var single = perScope as IComponentRegistration;
        var several = single is null ? new HashSet<IComponentRegistration>((List<IComponentRegistration>)perScope) : null;
        var kept = 0;
        for (var i = 0; i < implementations.Count; i++)
        {
            var implementation = implementations[i];
            if (!(single is null ? several!.Contains(implementation) : ReferenceEquals(single, implementation)))
            {
                implementations[kept++] = implementation;
            }
        }

        implementations.RemoveRange(kept, implementations.Count - kept);
        return implementations;
    }

    /// <summary>
    /// Use the specified piece of middleware in the service pipeline.
    /// </summary>
    /// <param name="middleware">The middleware.</param>
    /// <param name="insertionMode">The insertion mode for the pipeline.</param>
    public void UseServiceMiddleware(IResolveMiddleware middleware, MiddlewareInsertionMode insertionMode = MiddlewareInsertionMode.EndOfPhase)
    {
        _customPipelineBuilder ??= new ResolvePipelineBuilder(PipelineType.Service);
        _customPipelineBuilder.Use(middleware, insertionMode);
    }

    /// <summary>
    /// Use the multiple specified pieces of middleware in the service pipeline.
    /// </summary>
    /// <param name="middleware">The set of middleware.</param>
    /// <param name="insertionMode">The insertion mode.</param>
    public void UseServiceMiddlewareRange(IEnumerable<IResolveMiddleware> middleware, MiddlewareInsertionMode insertionMode = MiddlewareInsertionMode.EndOfPhase)
    {
        if (!middleware.Any())
        {
            return;
        }

        _customPipelineBuilder ??= new ResolvePipelineBuilder(PipelineType.Service);
        _customPipelineBuilder.UseRange(middleware, insertionMode);
    }

    /// <summary>
    /// Copies the service middleware, to restore if a middleware source throws partway through.
    /// </summary>
    /// <returns>The copy, or <see langword="null"/> if there is none.</returns>
    public IResolvePipelineBuilder? SnapshotServiceMiddleware() => _customPipelineBuilder?.Clone();

    /// <summary>
    /// Restores service middleware copied with <see cref="SnapshotServiceMiddleware"/>.
    /// </summary>
    /// <param name="snapshot">The copy.</param>
    public void RestoreServiceMiddleware(IResolvePipelineBuilder? snapshot) => _customPipelineBuilder = snapshot;

    /// <summary>
    /// Attempts to access the implementing registration for this service, selecting the correct one based on defaults and all known registrations.
    /// </summary>
    /// <param name="registration">The output registration.</param>
    /// <returns>True if a registration was found; false otherwise.</returns>
    public bool TryGetRegistration([NotNullWhen(returnValue: true)] out IComponentRegistration? registration)
    {
        RequiresInitialization();

        registration = _defaultImplementation ??= _fixedRegistration ??
                                                  _defaultImplementations?.LastOrDefault() ??
                                                  (_sourceImplementations?.Count > 0 ? _sourceImplementations[0] : null) ??
                                                  (_preserveDefaultImplementations?.Count > 0 ? _preserveDefaultImplementations[0] : null);

        return registration is not null;
    }

    /// <summary>
    /// Begin the initialization process for this service info, given the set of dynamic sources.
    /// </summary>
    /// <param name="sources">The set of sources. An array is kept rather than copied, and must not change.</param>
    public void BeginInitialization(IEnumerable<IRegistrationSource> sources)
    {
        IsInitialized = false;
        _sourcesToQuery = sources as IRegistrationSource[] ?? sources.ToArray();
        _nextSourceToQuery = 0;

        // Build the pipeline during service info initialization, so that sources can access it
        // while getting a registration recursively.
        _resolvePipeline ??= BuildPipeline();
    }

    /// <summary>
    /// Dequeue the next registration source.
    /// </summary>
    /// <param name="alreadyAdded">How many of the registrations the source returns were added before
    /// its query was interrupted, to skip.</param>
    /// <param name="insertBeforeLast">What <see cref="InsertSourceImplementationsBeforeLast"/> is while
    /// the source is queried.</param>
    /// <returns>The source.</returns>
    public IRegistrationSource DequeueNextSource(out int alreadyAdded, out int insertBeforeLast)
    {
        EnforceDuringInitialization();

        if (InterruptedSources is { Count: > 0 } interrupted)
        {
            var (source, added, beforeLast) = interrupted[interrupted.Count - 1];
            interrupted.RemoveAt(interrupted.Count - 1);
            alreadyAdded = added;
            insertBeforeLast = beforeLast;
            return source;
        }

        alreadyAdded = 0;
        insertBeforeLast = 0;
        return SourcesToQuery[checked(_nextSourceToQuery++)];
    }

    /// <summary>
    /// Puts back a source whose query was interrupted, so the next thread to initialize this service
    /// queries it again.
    /// </summary>
    /// <param name="source">The source.</param>
    /// <param name="alreadyAdded">How many of its registrations were added before it was interrupted.</param>
    /// <param name="insertBeforeLast">What <see cref="InsertSourceImplementationsBeforeLast"/> is while
    /// it is queried.</param>
    public void RequeueInterruptedSource(IRegistrationSource source, int alreadyAdded, int insertBeforeLast)
    {
        // Kept apart from the cursor, because a nested query on this thread may have queried later
        // sources meanwhile. An outer source interrupted by the same exception is added after an inner
        // one, so it is queried first, as it was the first time.
        if (IsInitializing)
        {
            (Recovery.InterruptedSources ??= new List<(IRegistrationSource Source, int AlreadyAdded, int InsertBeforeLast)>()).Add((source, alreadyAdded, insertBeforeLast));
        }
    }

    /// <summary>
    /// Checks whether the info can be dropped from its registry because it holds no registrations or
    /// custom middleware, and if it isn't initialized, drops what initialization gathered.
    /// </summary>
    /// <returns><see langword="true"/> if the info can be dropped.</returns>
    public bool TryDiscard()
    {
        if (HasRegistrationsOrMiddleware)
        {
            return false;
        }

        if (!IsInitialized)
        {
            _sourcesToQuery = _discarded;
        }

        return true;
    }

    /// <summary>
    /// Complete initialization of the service info.
    /// </summary>
    public void CompleteInitialization()
    {
        EnforceDuringInitialization();

        // Written before the info is published as initialized, because lookups read it without a lock
        // after that.
        _sourcesToQuery = (_sourcesToQuery as RecoveryState)?.PerScopeImplementations;
        IsInitialized = true;
    }

    /// <summary>
    /// Records a registration another thread is still preparing, so lookups wait for it.
    /// </summary>
    /// <param name="claim">The thread preparing it.</param>
    public void AddPendingRegistration(SharedRegistrationClaim claim)
        => (_pendingRegistrations ??= new List<SharedRegistrationClaim>()).Add(claim);

    /// <summary>
    /// Waits for the registrations other threads are still preparing.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void WaitForPendingRegistrations()
    {
        // A source can query a service again on the thread initializing it, which holds the
        // service's monitor; nothing waits for another thread then.
        if (Volatile.Read(ref _pendingRegistrations) is { } pending && IsInitialized)
        {
            WaitForPendingRegistrations(pending);
        }
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return _service.ToString();
    }

    /// <inheritdoc/>
    public override string Describe()
        => string.Format(CultureInfo.CurrentCulture, DeadlockDetectorResources.ServiceInitialization, DeadlockDetector.DescribeService(_service));

    /// <summary>
    /// Creates a copy of an uninitialized <see cref="ServiceRegistrationInfo"/>, preserving existing registrations and custom middleware.
    /// </summary>
    /// <returns>A new service registration info block.</returns>
    /// <exception cref="InvalidOperationException">Thrown if the service registration has been initialized already.</exception>
    public ServiceRegistrationInfo CloneUninitialized()
    {
        if (InitializationDepth != 0 || IsInitializing || IsInitialized)
        {
            throw new InvalidOperationException(ServiceRegistrationInfoResources.NotAfterInitialization);
        }

        var copy = new ServiceRegistrationInfo(_service)
        {
            _fixedRegistration = _fixedRegistration,
            _defaultImplementation = _defaultImplementation,
            MiddlewareSourcesProvided = MiddlewareSourcesProvided,
        };

        if (_sourceImplementations is not null)
        {
            copy._sourceImplementations = new List<IComponentRegistration>(_sourceImplementations);
        }

        if (_preserveDefaultImplementations is not null)
        {
            copy._preserveDefaultImplementations = new List<IComponentRegistration>(_preserveDefaultImplementations);
        }

        if (_defaultImplementations is not null)
        {
            copy._defaultImplementations = new List<IComponentRegistration>(_defaultImplementations);
        }

        if (_customPipelineBuilder is object)
        {
            copy._customPipelineBuilder = _customPipelineBuilder.Clone();
        }

        return copy;
    }

    /// <inheritdoc/>
    IResolvePipeline IResolvePipelineBuilder.Build()
    {
        throw new InvalidOperationException(ServiceRegistrationInfoResources.ServicePipelineCannotBeBuilt);
    }

    /// <inheritdoc/>
    IResolvePipelineBuilder IResolvePipelineBuilder.Use(IResolveMiddleware middleware, MiddlewareInsertionMode insertionMode)
    {
        UseServiceMiddleware(middleware, insertionMode);
        return this;
    }

    /// <inheritdoc/>
    IResolvePipelineBuilder IResolvePipelineBuilder.UseRange(IEnumerable<IResolveMiddleware> middleware, MiddlewareInsertionMode insertionMode)
    {
        UseServiceMiddlewareRange(middleware, insertionMode);
        return this;
    }

    /// <inheritdoc/>
    IResolvePipelineBuilder IResolvePipelineBuilder.Clone()
    {
        if (_customPipelineBuilder is null)
        {
            return new ResolvePipelineBuilder(PipelineType.Service);
        }

        return _customPipelineBuilder.Clone();
    }

    private static void AddAll<TState, TResult>(
        List<TResult> list,
        List<IComponentRegistration>? implementations,
        TState state,
        Func<TState, IComponentRegistration, TResult> select)
    {
        if (implementations is null)
        {
            return;
        }

        foreach (var item in implementations)
        {
            list.Add(select(state, item));
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void RequiresInitialization()
    {
        // Implementations can be read by consumers while we are inside an initialization window,
        // even when the initialization hasn't finished yet.
        // The InitializationDepth property is always 0 outside of the lock-protected initialization block.
        if (InitializationDepth == 0 && !IsInitialized)
        {
            throw new InvalidOperationException(ServiceRegistrationInfoResources.NotInitialized);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void EnforceDuringInitialization()
    {
        if (!IsInitializing)
        {
            throw new InvalidOperationException(ServiceRegistrationInfoResources.NotDuringInitialization);
        }
    }

    private IResolvePipeline BuildPipeline()
    {
        // Build the custom service pipeline (if we need to).
        if (_customPipelineBuilder is object)
        {
            // Add the default stages.
            _customPipelineBuilder.UseRange(ServicePipelines.DefaultMiddleware);

            // Add the default.
            return _customPipelineBuilder.Build();
        }
        else
        {
            // Nothing custom, use an empty pipeline.
            return ServicePipelines.DefaultServicePipeline;
        }
    }

    private void WaitForPendingRegistrations(List<SharedRegistrationClaim> pending)
    {
        var ready = true;
        foreach (var claim in pending)
        {
            ready &= claim.Wait();
        }

        // A thread preparing one of them reads it as it always has; other threads keep waiting.
        if (ready)
        {
            Volatile.Write(ref _pendingRegistrations, null);
        }
    }

    /// <summary>
    /// The sources to query, with what recovering from an interrupted query or a nested pass needs.
    /// </summary>
    private sealed class RecoveryState
    {
        public RecoveryState(IRegistrationSource[] sources) => Sources = sources;

        public IRegistrationSource[] Sources
        {
            get;
        }

        /// <summary>
        /// Gets or sets the sources whose query was interrupted by a deadlock, or skipped and then
        /// requeued, each with how many of its registrations it had already added and
        /// <see cref="InsertBeforeLast"/> for it, queried again before the rest.
        /// </summary>
        public List<(IRegistrationSource Source, int AlreadyAdded, int InsertBeforeLast)>? InterruptedSources
        {
            get; set;
        }

        /// <summary>
        /// Gets or sets how many registrations from sources go after those the source being queried
        /// adds, because they came from sources queried after the point it was skipped.
        /// </summary>
        public int InsertBeforeLast
        {
            get; set;
        }

        public IResolvePipelineBuilder? MiddlewareAtNestedBuild
        {
            get; set;
        }

        /// <summary>
        /// Gets or sets what <see cref="ServiceRegistrationInfo.PerScopeImplementations"/> returns
        /// while the info is initializing.
        /// </summary>
        public object? PerScopeImplementations
        {
            get; set;
        }
    }
}
