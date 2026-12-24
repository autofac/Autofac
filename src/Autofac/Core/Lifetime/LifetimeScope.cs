// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.CompilerServices;
#if NET5_0_OR_GREATER
using System.Runtime.Loader;
#endif
using Autofac.Builder;
using Autofac.Core.Registration;
using Autofac.Core.Resolving;
using Autofac.Diagnostics;
using Autofac.Util;

namespace Autofac.Core.Lifetime;

/// <summary>
/// Lifetime scope implementation.
/// </summary>
[DebuggerDisplay("Tag = {Tag}, IsDisposed = {IsDisposed}")]
[SuppressMessage("Microsoft.ApiDesignGuidelines", "CA2213", Justification = "The creator of the parent lifetime scope is responsible for disposal.")]
public class LifetimeScope : Disposable, ISharingLifetimeScope, IServiceProvider
{
    /// <summary>
    /// The tag applied to root scopes when no other tag is specified.
    /// </summary>
    public static readonly object RootTag = "root";

    // The ConcurrentDictionary default. The capacity is set only because the concurrency level can't be set alone.
    private const int SharedInstanceCapacity = 31;

    /// <summary>
    /// Protects shared instances from concurrent access. Other members and the base class are thread-safe.
    /// </summary>
    private readonly SharedInstanceLock _synchRoot = new();

    // One lock rather than the default of one per processor, which every scope would allocate. Writes are serialized
    // by _synchRoot, except the self-registration in the constructors, which runs before the scope is visible to other
    // threads, and Clear on dispose, which takes the dictionary's own lock. Reads take no lock.
    private readonly ConcurrentDictionary<Guid, object> _sharedInstances = new(concurrencyLevel: 1, SharedInstanceCapacity);

    // Holds only shared instances of decorated services, so it is created on first use, under _synchRoot. Reads take no
    // lock and treat null as not found.
    private ConcurrentDictionary<(Guid, Guid), object>? _sharedQualifiedInstances;
    private object? _anonymousTag;
    private LifetimeScope? _parentScope;

    /// <summary>
    /// Initializes a new instance of the <see cref="LifetimeScope"/> class.
    /// </summary>
    /// <param name="tag">The tag applied to the <see cref="ILifetimeScope"/>.</param>
    /// <param name="componentRegistry">Components used in the scope.</param>
    public LifetimeScope(IComponentRegistry componentRegistry, object tag)
    {
        ComponentRegistry = componentRegistry ?? throw new ArgumentNullException(nameof(componentRegistry));
        Tag = tag ?? throw new ArgumentNullException(nameof(tag));

        _sharedInstances[SelfRegistrationId] = this;
        RootLifetimeScope = this;
        DiagnosticSource = new DiagnosticListener("Autofac");
        Disposer.AddInstanceForDisposal(DiagnosticSource);
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LifetimeScope"/> class.
    /// </summary>
    /// <param name="componentRegistry">Components used in the scope.</param>
    public LifetimeScope(IComponentRegistry componentRegistry)
        : this(componentRegistry, RootTag)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="LifetimeScope"/> class.
    /// </summary>
    /// <param name="tag">The tag applied to the <see cref="ILifetimeScope"/>.</param>
    /// <param name="componentRegistry">Components used in the scope.</param>
    /// <param name="parent">Parent scope.</param>
    protected LifetimeScope(IComponentRegistry componentRegistry, LifetimeScope parent, object tag)
    {
        ComponentRegistry = componentRegistry ?? throw new ArgumentNullException(nameof(componentRegistry));
        Tag = tag ?? throw new ArgumentNullException(nameof(tag));
        _parentScope = parent ?? throw new ArgumentNullException(nameof(parent));

        _sharedInstances[SelfRegistrationId] = this;
        RootLifetimeScope = _parentScope.RootLifetimeScope;
        DiagnosticSource = _parentScope.DiagnosticSource;
    }

    /// <summary>
    /// Fired when a new scope based on the current scope is beginning.
    /// </summary>
    public event EventHandler<LifetimeScopeBeginningEventArgs>? ChildLifetimeScopeBeginning;

    /// <summary>
    /// Fired when this scope is ending.
    /// </summary>
    public event EventHandler<LifetimeScopeEndingEventArgs>? CurrentScopeEnding;

    /// <summary>
    /// Fired when a resolve operation is beginning in this scope.
    /// </summary>
    public event EventHandler<ResolveOperationBeginningEventArgs>? ResolveOperationBeginning;

    /// <summary>
    /// Gets the parent of this node of the hierarchy, or null.
    /// </summary>
    public ISharingLifetimeScope? ParentLifetimeScope => _parentScope;

    /// <summary>
    /// Gets the root of the sharing hierarchy.
    /// </summary>
    public ISharingLifetimeScope RootLifetimeScope
    {
        get;
    }

    /// <summary>
    /// Gets the disposer associated with this container. Instances can be associated
    /// with it manually if required.
    /// </summary>
    public IDisposer Disposer { get; } = new Disposer();

    /// <summary>
    /// Gets the tag applied to the lifetime scope.
    /// </summary>
    /// <remarks>The tag applied to this scope and the contexts generated when
    /// it resolves component dependencies.</remarks>
    public object Tag
    {
        get;
    }

    /// <summary>
    /// Gets the services associated with the components that provide them.
    /// </summary>
    public IComponentRegistry ComponentRegistry
    {
        get;
    }

    /// <summary>
    /// Gets the id of the lifetime scope self-registration.
    /// </summary>
    internal static Guid SelfRegistrationId { get; } = Guid.NewGuid();

    /// <summary>
    /// Gets the <see cref="DiagnosticListener"/> to which
    /// trace events should be written.
    /// </summary>
    internal DiagnosticListener DiagnosticSource
    {
        get;
    }

    /// <summary>
    /// Begin a new anonymous sub-scope. Instances created via the sub-scope
    /// will be disposed along with it.
    /// </summary>
    /// <returns>A new lifetime scope.</returns>
    public ILifetimeScope BeginLifetimeScope()
    {
        return BeginLifetimeScope(MakeAnonymousTag());
    }

    /// <summary>
    /// Begin a new tagged sub-scope. Instances created via the sub-scope
    /// will be disposed along with it.
    /// </summary>
    /// <param name="tag">The tag applied to the <see cref="ILifetimeScope"/>.</param>
    /// <returns>A new lifetime scope.</returns>
    public ILifetimeScope BeginLifetimeScope(object tag)
    {
        CheckNotDisposed();
        CheckTagIsUnique(tag);

        var scope = new LifetimeScope(ComponentRegistry, this, tag);
        RaiseBeginning(scope);
        return scope;
    }

    /// <summary>
    /// Begin a new anonymous sub-scope, with additional components available to it.
    /// Component instances created via the new scope
    /// will be disposed along with it.
    /// </summary>
    /// <param name="configurationAction">Action on a <see cref="ContainerBuilder"/>
    /// that adds component registrations visible only in the new scope.</param>
    /// <returns>A new lifetime scope.</returns>
    /// <example>
    /// <code>
    /// IContainer cr = // ...
    /// using (var lifetime = cr.BeginLifetimeScope(builder =&gt; {
    ///         builder.RegisterType&lt;Foo&gt;();
    ///         builder.RegisterType&lt;Bar&gt;().As&lt;IBar&gt;(); })
    /// {
    ///     var foo = lifetime.Resolve&lt;Foo&gt;();
    /// }
    /// </code>
    /// </example>
    public ILifetimeScope BeginLifetimeScope(Action<ContainerBuilder> configurationAction)
    {
        return BeginLifetimeScope(MakeAnonymousTag(), configurationAction);
    }

    /// <summary>
    /// Begin a new tagged sub-scope, with additional components available to it.
    /// Component instances created via the new scope
    /// will be disposed along with it.
    /// </summary>
    /// <param name="tag">The tag applied to the <see cref="ILifetimeScope"/>.</param>
    /// <param name="configurationAction">Action on a <see cref="ContainerBuilder"/>
    /// that adds component registrations visible only in the new scope.</param>
    /// <returns>A new lifetime scope.</returns>
    /// <example>
    /// <code>
    /// IContainer cr = // ...
    /// using (var lifetime = cr.BeginLifetimeScope("unitOfWork", builder =&gt; {
    ///         builder.RegisterType&lt;Foo&gt;();
    ///         builder.RegisterType&lt;Bar&gt;().As&lt;IBar&gt;(); })
    /// {
    ///     var foo = lifetime.Resolve&lt;Foo&gt;();
    /// }
    /// </code>
    /// </example>
    public ILifetimeScope BeginLifetimeScope(object tag, Action<ContainerBuilder> configurationAction)
    {
        return InternalBeginLifetimeScope(tag, configurationAction);
    }

#if NETCOREAPP1_0_OR_GREATER
    /// <inheritdoc />
    public ILifetimeScope BeginLoadContextLifetimeScope(AssemblyLoadContext loadContext, Action<ContainerBuilder> configurationAction)
    {
        return BeginLoadContextLifetimeScope(MakeAnonymousTag(), loadContext, configurationAction);
    }

    /// <inheritdoc />
    public ILifetimeScope BeginLoadContextLifetimeScope(object tag, AssemblyLoadContext loadContext, Action<ContainerBuilder> configurationAction)
    {
        if (loadContext == AssemblyLoadContext.Default)
        {
            throw new InvalidOperationException(string.Format(CultureInfo.InvariantCulture, LifetimeScopeResources.DefaultLoadContextError, nameof(BeginLoadContextLifetimeScope), nameof(BeginLifetimeScope)));
        }

        var newScope = InternalBeginLifetimeScope(tag, configurationAction, loadContext);

        newScope.CurrentScopeEnding += (sender, args) =>
        {
            // Clear the reflection cache for those assemblies when the inner scope goes away.
            ReflectionCacheSet.Shared.Clear((cacheKey, referencedAssemblySet) =>
            {
                foreach (var refAssembly in referencedAssemblySet)
                {
                    if (AssemblyLoadContext.GetLoadContext(refAssembly) is AssemblyLoadContext assemblyContext && assemblyContext.Equals(loadContext))
                    {
                        return true;
                    }
                }

                return false;
            });
        };

        return newScope;
    }
#endif

    /// <inheritdoc />
    public object ResolveComponent(in ResolveRequest request)
    {
        CheckNotDisposed();

        // Nothing can observe an operation answered from the shared-instance cache, so don't create one.
        if (ResolveOperationBeginning is null &&
            !DiagnosticSource.IsEnabled() &&
            ResolveOperation.TryGetCachedSharedInstance(this, request, out var cached))
        {
            return cached;
        }

        var operation = new ResolveOperation(this, DiagnosticSource);
        var handler = ResolveOperationBeginning;
        handler?.Invoke(this, new ResolveOperationBeginningEventArgs(operation));
        return operation.Execute(request);
    }

    /// <inheritdoc />
    public object CreateSharedInstance(Guid id, Func<object> creator)
    {
        if (creator == null)
        {
            throw new ArgumentNullException(nameof(creator));
        }

        if (_sharedInstances.TryGetValue(id, out var tempResult))
        {
            return tempResult;
        }

        var instrumentationDetail = AutofacMetrics.MetricsEnabled ? $"Tag:{Tag},Id:{id}" : null;
        var lockTaken = false;
        try
        {
            if (AutofacMetrics.MetricsEnabled)
            {
                var wait = ValueStopwatch.StartNew();
                TrackedMonitor.Enter(_synchRoot, ref lockTaken);
                AutofacMetrics.RecordLockContention("LifetimeScopeSharedInstance", instrumentationDetail, wait.GetElapsedTime());
            }
            else
            {
                TrackedMonitor.Enter(_synchRoot, ref lockTaken);
            }

            if (_sharedInstances.TryGetValue(id, out var result))
            {
                return result;
            }

            result = creator();
            if (!_sharedInstances.TryAdd(id, result))
            {
                throw new DependencyResolutionException(string.Format(CultureInfo.CurrentCulture, LifetimeScopeResources.SelfConstructingDependencyDetected, result.GetType().FullName));
            }

            return result;
        }
        finally
        {
            if (lockTaken)
            {
                TrackedMonitor.Exit(_synchRoot);
            }
        }
    }

    /// <inheritdoc/>
    public object CreateSharedInstance(Guid primaryId, Guid? qualifyingId, Func<object> creator)
    {
        if (creator == null)
        {
            throw new ArgumentNullException(nameof(creator));
        }

        if (qualifyingId == null)
        {
            return CreateSharedInstance(primaryId, creator);
        }

        var instanceKey = (primaryId, qualifyingId.Value);

        var existingInstances = _sharedQualifiedInstances;
        if (existingInstances is not null && existingInstances.TryGetValue(instanceKey, out var tempResult))
        {
            return tempResult;
        }

        var instrumentationDetail = AutofacMetrics.MetricsEnabled ? $"Tag:{Tag},Key:{instanceKey}" : null;
        var lockTaken = false;
        try
        {
            if (AutofacMetrics.MetricsEnabled)
            {
                var wait = ValueStopwatch.StartNew();
                TrackedMonitor.Enter(_synchRoot, ref lockTaken);
                AutofacMetrics.RecordLockContention("LifetimeScopeQualifiedSharedInstance", instrumentationDetail, wait.GetElapsedTime());
            }
            else
            {
                TrackedMonitor.Enter(_synchRoot, ref lockTaken);
            }

            var sharedQualifiedInstances = _sharedQualifiedInstances ??= new(concurrencyLevel: 1, SharedInstanceCapacity);
            if (sharedQualifiedInstances.TryGetValue(instanceKey, out var result))
            {
                return result;
            }

            result = creator();
            if (!sharedQualifiedInstances.TryAdd(instanceKey, result))
            {
                throw new DependencyResolutionException(string.Format(CultureInfo.CurrentCulture, LifetimeScopeResources.SelfConstructingDependencyDetected, result.GetType().FullName));
            }

            return result;
        }
        finally
        {
            if (lockTaken)
            {
                TrackedMonitor.Exit(_synchRoot);
            }
        }
    }

    /// <inheritdoc />
    public bool TryGetSharedInstance(Guid id, [NotNullWhen(true)] out object? value) => _sharedInstances.TryGetValue(id, out value);

    /// <inheritdoc/>
    public bool TryGetSharedInstance(Guid primaryId, Guid? qualifyingId, [NotNullWhen(true)] out object? value)
    {
        if (qualifyingId == null)
        {
            return TryGetSharedInstance(primaryId, out value);
        }

        var sharedQualifiedInstances = _sharedQualifiedInstances;
        if (sharedQualifiedInstances is null)
        {
            value = null;
            return false;
        }

        return sharedQualifiedInstances.TryGetValue((primaryId, qualifyingId.Value), out value);
    }

    /// <summary>
    /// Gets the service object of the specified type.
    /// </summary>
    /// <param name="serviceType">An object that specifies the type of service object
    /// to get.</param>
    /// <returns>
    /// A service object of type <paramref name="serviceType"/>.-or- null if there is
    /// no service object of type <paramref name="serviceType"/>.
    /// </returns>
    public object? GetService(Type serviceType)
    {
        if (serviceType == null)
        {
            throw new ArgumentNullException(nameof(serviceType));
        }

        return this.ResolveOptional(serviceType);
    }

    /// <summary>
    /// Releases unmanaged and - optionally - managed resources.
    /// </summary>
    /// <param name="disposing"><see langword="true"/> to release both managed and unmanaged resources; <see langword="false"/> to release only unmanaged resources.</param>
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            var handler = CurrentScopeEnding;

            try
            {
                handler?.Invoke(this, new LifetimeScopeEndingEventArgs(this));
            }
            finally
            {
                Disposer.Dispose();
            }

            // ReSharper disable once InconsistentlySynchronizedField
            _sharedInstances.Clear();
            _parentScope = null;
        }

        base.Dispose(disposing);
    }

    /// <inheritdoc/>
    protected override async ValueTask DisposeAsync(bool disposing)
    {
        if (disposing)
        {
            var handler = CurrentScopeEnding;

            try
            {
                handler?.Invoke(this, new LifetimeScopeEndingEventArgs(this));
            }
            finally
            {
                await Disposer.DisposeAsync().ConfigureAwait(false);
            }

            // ReSharper disable once InconsistentlySynchronizedField
            _sharedInstances.Clear();
            _parentScope = null;
        }

        // Don't call the base (which would just call the normal Dispose).
    }

    [DoesNotReturn]
    private static void ThrowDisposedException()
    {
        throw new ObjectDisposedException(LifetimeScopeResources.ScopeIsDisposed, innerException: null);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private object MakeAnonymousTag() => _anonymousTag = new object();

    private void CheckTagIsUnique(object tag)
    {
        if (ReferenceEquals(tag, _anonymousTag))
        {
            return;
        }

        ISharingLifetimeScope parentScope = this;
        while (parentScope != RootLifetimeScope)
        {
            // In the scope where we are searching for parents, then the parent scope will not be null.
            if (parentScope.Tag.Equals(tag))
            {
                throw new InvalidOperationException(
                    string.Format(CultureInfo.CurrentCulture, LifetimeScopeResources.DuplicateTagDetected, tag));
            }

            // In the scope of searching for tags, the ParentLifetimeScope will always be set.
            parentScope = parentScope.ParentLifetimeScope!;
        }
    }

    [SuppressMessage("CA1030", "CA1030", Justification = "This method raises the event; it's not the event proper.")]
    private void RaiseBeginning(ILifetimeScope scope)
    {
        var handler = ChildLifetimeScopeBeginning;
        handler?.Invoke(this, new LifetimeScopeBeginningEventArgs(scope));
    }

    private LifetimeScope InternalBeginLifetimeScope(
        object tag,
#if NETCOREAPP1_0_OR_GREATER
        Action<ContainerBuilder> configurationAction,
        AssemblyLoadContext? loadContext = null)
#else
        Action<ContainerBuilder> configurationAction)
#endif
    {
        if (configurationAction == null)
        {
            throw new ArgumentNullException(nameof(configurationAction));
        }

        CheckNotDisposed();
        CheckTagIsUnique(tag);

#if NETCOREAPP1_0_OR_GREATER
        var localsBuilder = CreateScopeRestrictedRegistry(tag, configurationAction, loadContext);
#else
        var localsBuilder = CreateScopeRestrictedRegistry(tag, configurationAction);
#endif
        var scope = new LifetimeScope(localsBuilder.Build(), this, tag);
        scope.Disposer.AddInstanceForDisposal(localsBuilder);

        if (localsBuilder.Properties.TryGetValue(MetadataKeys.ContainerBuildOptions, out var options)
            && options is not null
            && !((ContainerBuildOptions)options).HasFlag(ContainerBuildOptions.IgnoreStartableComponents))
        {
            StartableManager.StartStartableComponents(localsBuilder.Properties, scope);
        }

        // Run any build callbacks.
        BuildCallbackManager.RunBuildCallbacks(scope);

        RaiseBeginning(scope);

        return scope;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private void CheckNotDisposed()
    {
        if (IsTreeDisposed())
        {
            // Throw in a separate method to allow this check to be inlined.
            ThrowDisposedException();
        }
    }

#if NETCOREAPP1_0_OR_GREATER
    /// <summary>
    /// Creates and setup the registry for a child scope.
    /// </summary>
    /// <param name="tag">The tag applied to the <see cref="ILifetimeScope"/>.</param>
    /// <param name="configurationAction">Action on a <see cref="ContainerBuilder"/>
    /// that adds component registrations visible only in the child scope.</param>
    /// <param name="loadContext">
    /// The collectible context the scope owns, if it is a load-context scope. Its registry takes services
    /// involving that context from the registries above without them holding on to its types.
    /// </param>
    /// <returns>Registry to use for a child scope.</returns>
    /// <remarks>It is the responsibility of the caller to make sure that the registry is properly
    /// disposed of. This is generally done by adding the registry to the <see cref="Disposer"/>
    /// property of the child scope.</remarks>
    private ComponentRegistryBuilder CreateScopeRestrictedRegistry(
        object tag,
        Action<ContainerBuilder> configurationAction,
        AssemblyLoadContext? loadContext = null)
#else
    /// <summary>
    /// Creates and setup the registry for a child scope.
    /// </summary>
    /// <param name="tag">The tag applied to the <see cref="ILifetimeScope"/>.</param>
    /// <param name="configurationAction">Action on a <see cref="ContainerBuilder"/>
    /// that adds component registrations visible only in the child scope.</param>
    /// <returns>Registry to use for a child scope.</returns>
    /// <remarks>It is the responsibility of the caller to make sure that the registry is properly
    /// disposed of. This is generally done by adding the registry to the <see cref="Disposer"/>
    /// property of the child scope.</remarks>
    private ComponentRegistryBuilder CreateScopeRestrictedRegistry(
        object tag,
        Action<ContainerBuilder> configurationAction)
#endif
    {
        var restrictedRootScopeLifetime = new MatchingScopeLifetime(tag);
        var tracker = new ScopeRestrictedRegisteredServicesTracker(restrictedRootScopeLifetime);

        var fallbackProperties = new FallbackDictionary<string, object?>(ComponentRegistry.Properties);

        foreach (var source in ComponentRegistry.Sources)
        {
            if (source.IsAdapterForIndividualComponents)
            {
                tracker.AddRegistrationSource(source);
            }
        }

        // Issue #272: Only the most nested parent registry with HasLocalComponents is registered as an external source
        // It provides all non-adapting registrations from itself and from it's parent registries
        ISharingLifetimeScope? parent = this;
        while (parent is not null)
        {
            if (parent.ComponentRegistry.HasLocalComponents)
            {
#if NETCOREAPP1_0_OR_GREATER
                if (loadContext is not null)
                {
                    var ownedAbove = LoadContextRegistrySource.OwnedContextsAt(parent.ComponentRegistry);
                    tracker.AddRegistrationSource(new LoadContextRegistrySource(parent.ComponentRegistry, loadContext, ownedAbove));
                    tracker.AddServiceMiddlewareSource(new LoadContextMiddlewareSource(parent.ComponentRegistry, ownedAbove));
                    break;
                }
#endif

                var externalSource = new ExternalRegistrySource(parent.ComponentRegistry);
                tracker.AddRegistrationSource(externalSource);

                // Add a source for the service pipeline stages.
                var externalServicePipelineSource = new ExternalRegistryServiceMiddlewareSource(parent.ComponentRegistry);
                tracker.AddServiceMiddlewareSource(externalServicePipelineSource);

                break;
            }

            parent = parent.ParentLifetimeScope;
        }

        var registryBuilder = new ComponentRegistryBuilder(tracker, fallbackProperties);
        var builder = new ContainerBuilder(fallbackProperties, registryBuilder);

        configurationAction(builder);

        builder.UpdateRegistry(registryBuilder);

        CheckLocalRegistrationsDoNotBindToAncestorScope(tag, tracker.Registrations);

        return registryBuilder;
    }

    private void CheckLocalRegistrationsDoNotBindToAncestorScope(object newScopeTag, IEnumerable<IComponentRegistration> localRegistrations)
    {
        // Issue #1460: A locally-registered component whose MatchingScopeLifetime references an
        // ancestor tag (e.g. InstancePerMatchingLifetimeScope("outer") registered in a child scope's
        // configuration action) gets hoisted into that ancestor on every child scope creation,
        // accumulating instances and causing a memory leak. Fail fast here rather than silently
        // leaking. Only matching-lifetime registrations can trigger this, and creating configured
        // child scopes is a hot path, so we avoid all work (no allocation, no parent-chain walk)
        // unless and until we actually encounter a MatchingScopeLifetime registration.
        HashSet<object>? ancestorTags = null;

        foreach (var registration in localRegistrations)
        {
            if (registration.Lifetime is not MatchingScopeLifetime matchingLifetime)
            {
                continue;
            }

            // Lazily build the set of strict ancestor tags on first need: the current scope and all
            // its parents (but NOT the new child scope's own tag, which is a legal, leak-free target).
            ancestorTags ??= BuildAncestorTagSet();

            foreach (var matchedTag in matchingLifetime.TagsToMatch)
            {
                if (ancestorTags.Contains(matchedTag))
                {
                    throw new InvalidOperationException(
                        string.Format(
                            CultureInfo.CurrentCulture,
                            LifetimeScopeResources.MatchingScopeLifetimeAncestorTag,
                            matchedTag,
                            newScopeTag));
                }
            }
        }
    }

    private HashSet<object> BuildAncestorTagSet()
    {
        var ancestorTags = new HashSet<object>();
        ISharingLifetimeScope? current = this;
        while (current is not null)
        {
            ancestorTags.Add(current.Tag);
            current = current.ParentLifetimeScope;
        }

        return ancestorTags;
    }

    /// <summary>
    /// Gets a value indicating whether this or any of the parent disposables have been disposed.
    /// </summary>
    /// <returns>true if this instance of any of the parent instances have been disposed.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private bool IsTreeDisposed()
    {
        return IsDisposed || (_parentScope?.IsTreeDisposed() ?? false);
    }
}
