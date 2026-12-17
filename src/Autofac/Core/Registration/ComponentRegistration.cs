// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Globalization;
using Autofac.Core.Resolving.Middleware;
using Autofac.Core.Resolving.Pipeline;
using Autofac.Util;

namespace Autofac.Core.Registration;

/// <summary>
/// Describes a logical component within the container.
/// </summary>
[SuppressMessage("Microsoft.ApiDesignGuidelines", "CA2213", Justification = "The target registration, if provided, is disposed elsewhere.")]
public class ComponentRegistration : Disposable, IComponentRegistration
{
    /// <summary>
    /// Defines the options copied from a target registration onto this one.
    /// </summary>
    private const RegistrationOptions OptionsCopiedFromTargetRegistration = RegistrationOptions.Fixed |
                                                                            RegistrationOptions.ExcludeFromCollections |
                                                                            RegistrationOptions.DisableDecoration;

    private readonly IComponentRegistration? _target;
    private readonly IResolvePipelineBuilder _lateBuildPipeline;

    private EventHandler<IResolvePipelineBuilder>? _pipelineBuildEvent;
    private IResolvePipeline? _builtComponentPipeline;

    /// <summary>
    /// Created the first time a registry adds this registration for one of several services that
    /// share it. Guards <see cref="_registeringThreads"/>.
    /// </summary>
    private object? _registrationGate;

    /// <summary>
    /// The threads raising the registered event and building the pipeline for a registry.
    /// </summary>
    private List<int>? _registeringThreads;

    /// <summary>
    /// Initializes a new instance of the <see cref="ComponentRegistration"/> class.
    /// </summary>
    /// <param name="id">The registration id.</param>
    /// <param name="activator">The component activator.</param>
    /// <param name="lifetime">The lifetime for activated instances.</param>
    /// <param name="sharing">The sharing setting for the registration.</param>
    /// <param name="ownership">The ownership setting for the registration.</param>
    /// <param name="services">The set of services provided by the registration.</param>
    /// <param name="metadata">Any metadata associated with the registration.</param>
    /// <param name="target">The target/inner registration.</param>
    /// <param name="options">Contains options for the registration.</param>
    public ComponentRegistration(
       Guid id,
       IInstanceActivator activator,
       IComponentLifetime lifetime,
       InstanceSharing sharing,
       InstanceOwnership ownership,
       IEnumerable<Service> services,
       IDictionary<string, object?> metadata,
       IComponentRegistration target,
       RegistrationOptions options = RegistrationOptions.None)
        : this(id, activator, lifetime, sharing, ownership, new ResolvePipelineBuilder(PipelineType.Registration), services, metadata, target, options)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ComponentRegistration"/> class.
    /// </summary>
    /// <param name="id">Unique identifier for the component.</param>
    /// <param name="activator">Activator used to activate instances.</param>
    /// <param name="lifetime">Determines how the component will be associated with its lifetime.</param>
    /// <param name="sharing">Whether the component is shared within its lifetime scope.</param>
    /// <param name="ownership">Whether the component instances are disposed at the end of their lifetimes.</param>
    /// <param name="services">Services the component provides.</param>
    /// <param name="metadata">Data associated with the component.</param>
    /// <param name="options">Contains options for the registration.</param>
    public ComponentRegistration(
       Guid id,
       IInstanceActivator activator,
       IComponentLifetime lifetime,
       InstanceSharing sharing,
       InstanceOwnership ownership,
       IEnumerable<Service> services,
       IDictionary<string, object?> metadata,
       RegistrationOptions options = RegistrationOptions.None)
        : this(id, activator, lifetime, sharing, ownership, new ResolvePipelineBuilder(PipelineType.Registration), services, metadata, options)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ComponentRegistration"/> class.
    /// </summary>
    /// <param name="id">Unique identifier for the component.</param>
    /// <param name="activator">Activator used to activate instances.</param>
    /// <param name="lifetime">Determines how the component will be associated with its lifetime.</param>
    /// <param name="sharing">Whether the component is shared within its lifetime scope.</param>
    /// <param name="ownership">Whether the component instances are disposed at the end of their lifetimes.</param>
    /// <param name="pipelineBuilder">The resolve pipeline builder for the registration.</param>
    /// <param name="services">Services the component provides.</param>
    /// <param name="metadata">Data associated with the component.</param>
    /// <param name="options">The additional registration options.</param>
    [SuppressMessage("S107", "S107", Justification = "Changing this constructor would be a breaking API change.")]
    public ComponentRegistration(
        Guid id,
        IInstanceActivator activator,
        IComponentLifetime lifetime,
        InstanceSharing sharing,
        InstanceOwnership ownership,
        IResolvePipelineBuilder pipelineBuilder,
        IEnumerable<Service> services,
        IDictionary<string, object?> metadata,
        RegistrationOptions options = RegistrationOptions.None)
    {
        if (services == null)
        {
            throw new ArgumentNullException(nameof(services));
        }

        Id = id;
        Activator = activator ?? throw new ArgumentNullException(nameof(activator));
        Lifetime = lifetime ?? throw new ArgumentNullException(nameof(lifetime));
        Sharing = sharing;
        Ownership = ownership;

        _lateBuildPipeline = pipelineBuilder;

        Services = Enforce.ArgumentElementNotNull(services, nameof(services));
        Metadata = metadata ?? throw new ArgumentNullException(nameof(metadata));
        Options = options;
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ComponentRegistration"/> class.
    /// </summary>
    /// <param name="id">Unique identifier for the component.</param>
    /// <param name="activator">Activator used to activate instances.</param>
    /// <param name="lifetime">Determines how the component will be associated with its lifetime.</param>
    /// <param name="sharing">Whether the component is shared within its lifetime scope.</param>
    /// <param name="ownership">Whether the component instances are disposed at the end of their lifetimes.</param>
    /// <param name="pipelineBuilder">The resolve pipeline builder for the registration.</param>
    /// <param name="services">Services the component provides.</param>
    /// <param name="metadata">Data associated with the component.</param>
    /// <param name="target">The component registration upon which this registration is based.</param>
    /// <param name="options">Registration options.</param>
    public ComponentRegistration(
        Guid id,
        IInstanceActivator activator,
        IComponentLifetime lifetime,
        InstanceSharing sharing,
        InstanceOwnership ownership,
        IResolvePipelineBuilder pipelineBuilder,
        IEnumerable<Service> services,
        IDictionary<string, object?> metadata,
        IComponentRegistration target,
        RegistrationOptions options = RegistrationOptions.None)
        : this(id, activator, lifetime, sharing, ownership, pipelineBuilder, services, metadata, options)
    {
        _target = target ?? throw new ArgumentNullException(nameof(target));

        // Certain flags carry over from the target.
        Options = options | (_target.Options & OptionsCopiedFromTargetRegistration);
    }

    /// <inheritdoc />
    public event EventHandler<IResolvePipelineBuilder>? PipelineBuilding
    {
        add
        {
            if (_builtComponentPipeline is object)
            {
                throw new InvalidOperationException(ComponentRegistrationResources.PipelineAlreadyBuilt);
            }

            _pipelineBuildEvent += value;
        }

        remove
        {
            _pipelineBuildEvent -= value;
        }
    }

    /// <summary>
    /// Gets the component registration upon which this registration is based.
    /// If this registration was created directly by the user, returns this.
    /// </summary>
    public IComponentRegistration Target => _target ?? this;

    /// <summary>
    /// Gets a unique identifier for this component (shared in all sub-contexts.)
    /// This value also appears in Services.
    /// </summary>
    public Guid Id
    {
        get;
    }

    /// <summary>
    /// Gets the activator for the registration.
    /// </summary>
    public IInstanceActivator Activator
    {
        get;
    }

    /// <summary>
    /// Gets the lifetime associated with the component.
    /// </summary>
    public IComponentLifetime Lifetime
    {
        get;
    }

    /// <summary>
    /// Gets information about whether the component instances are shared or not.
    /// </summary>
    public InstanceSharing Sharing
    {
        get;
    }

    /// <summary>
    /// Gets information about whether the instances of the component should be disposed by the container.
    /// </summary>
    public InstanceOwnership Ownership
    {
        get;
    }

    /// <summary>
    /// Gets the services provided by the component.
    /// </summary>
    public IEnumerable<Service> Services
    {
        get;
    }

    /// <summary>
    /// Gets additional data associated with the component.
    /// </summary>
    public IDictionary<string, object?> Metadata
    {
        get;
    }

    /// <summary>
    /// Gets the options for the registration.
    /// </summary>
    public RegistrationOptions Options
    {
        get;
    }

    /// <inheritdoc />
    /// <remarks>
    /// A registration that several services share can be visible through one of them while another
    /// thread is still raising its registered event and building its pipeline. Reading the pipeline
    /// then waits for that thread to finish.
    /// </remarks>
    public IResolvePipeline ResolvePipeline
    {
        get => _builtComponentPipeline ?? WaitForResolvePipeline();
        protected set => _builtComponentPipeline = value;
    }

    /// <summary>
    /// Gets a value indicating whether the pipeline has been built.
    /// </summary>
    internal bool IsResolvePipelineBuilt => Volatile.Read(ref _builtComponentPipeline) is not null;

    /// <inheritdoc />
    public void BuildResolvePipeline(IComponentRegistryServices registryServices)
    {
        if (_builtComponentPipeline is object)
        {
            // Nothing to do.
            return;
        }

        _pipelineBuildEvent?.Invoke(this, _lateBuildPipeline);

        // Reset the PipelineBuilding event so we don't accidentally retain
        // references we don't need to.
        _pipelineBuildEvent = null;

        // Published with a release, as another thread can reach the registration through a
        // service it exposes before this one finishes.
        Volatile.Write(ref _builtComponentPipeline, BuildResolvePipeline(registryServices, _lateBuildPipeline));
    }

    /// <summary>
    /// Describes the component in a human-readable form.
    /// </summary>
    /// <returns>A description of the component.</returns>
    public override string ToString()
    {
        // Activator = {0}, Services = [{1}], Lifetime = {2}, Sharing = {3}, Ownership = {4}, Pipeline = {5}
        return string.Format(
            CultureInfo.CurrentCulture,
            ComponentRegistrationResources.ToStringFormat,
            Activator,
            Services.Select(s => s.Description).JoinWith(", "),
            Lifetime,
            Sharing,
            Ownership,
            _builtComponentPipeline is null ? ComponentRegistrationResources.PipelineNotBuilt : _builtComponentPipeline.ToString());
    }

    /// <summary>
    /// Marks this thread as preparing the registration for a registry, so a thread that reaches it
    /// through another service it exposes waits for the pipeline rather than failing.
    /// </summary>
    /// <remarks>
    /// The gate is held only to change state, never while handlers run.
    /// </remarks>
    internal void BeginRegistration()
    {
        var gate = _registrationGate;
        if (gate is null)
        {
            gate = new object();
            gate = Interlocked.CompareExchange(ref _registrationGate, gate, null) ?? gate;
        }

        lock (gate)
        {
            (_registeringThreads ??= new List<int>()).Add(Environment.CurrentManagedThreadId);
        }
    }

    /// <summary>
    /// Ends <see cref="BeginRegistration"/>, whether or not the pipeline was built, releasing threads waiting for it.
    /// </summary>
    internal void EndRegistration()
    {
        var gate = _registrationGate!;
        lock (gate)
        {
            _registeringThreads!.Remove(Environment.CurrentManagedThreadId);
            Monitor.PulseAll(gate);
        }
    }

    /// <summary>
    /// Waits while another thread is between <see cref="BeginRegistration"/> and
    /// <see cref="EndRegistration"/> and the pipeline is not built.
    /// </summary>
    /// <remarks>
    /// A thread preparing the registration itself does not wait, so a handler that reaches the
    /// registration on its own thread sees it as it always has.
    /// </remarks>
    internal void WaitUntilRegistered()
    {
        var gate = Volatile.Read(ref _registrationGate);
        if (gate is null)
        {
            return;
        }

        var thisThread = Environment.CurrentManagedThreadId;
        lock (gate)
        {
            while (_builtComponentPipeline is null &&
                _registeringThreads is { Count: > 0 } registering &&
                !registering.Contains(thisThread))
            {
                Monitor.Wait(gate);
            }
        }
    }

    /// <summary>
    /// Populates the resolve pipeline with middleware based on the registration, and builds the pipeline.
    /// </summary>
    /// <param name="registryServices">The known set of all services.</param>
    /// <param name="pipelineBuilder">The registration's pipeline builder (with user-added middleware already in it).</param>
    /// <returns>The built pipeline.</returns>
    /// <remarks>
    /// A derived implementation can use this to add additional middleware, or return a completely different pipeline if required.
    /// </remarks>
    protected virtual IResolvePipeline BuildResolvePipeline(IComponentRegistryServices registryServices, IResolvePipelineBuilder pipelineBuilder)
    {
        if (HasStartableService())
        {
            _lateBuildPipeline.Use(StartableMiddleware.Instance);
        }

        if (Ownership == InstanceOwnership.OwnedByLifetimeScope)
        {
            // Add the disposal tracking stage.
            _lateBuildPipeline.Use(DisposalTrackingMiddleware.Instance);
        }

        // Add activator error propagation (want it to run outer-most in the Activator phase).
        _lateBuildPipeline.Use(ActivatorErrorHandlingMiddleware.Instance, MiddlewareInsertionMode.StartOfPhase);

        // Allow the activator to configure the pipeline.
        Activator.ConfigurePipeline(registryServices, _lateBuildPipeline);

        return _lateBuildPipeline.Build();
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            Activator.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <inheritdoc />
    protected override ValueTask DisposeAsync(bool disposing)
    {
        if (disposing)
        {
            // Check the Activator type so we don't have to force Activators to implement IAsyncDisposable if they don't need it.
            if (Activator is IAsyncDisposable asyncDispose)
            {
                var vt = asyncDispose.DisposeAsync();
                if (vt.IsCompletedSuccessfully)
                {
                    return vt;
                }

                static async ValueTask Awaiter(ValueTask vt) => await vt.ConfigureAwait(false);
                return Awaiter(vt);
            }
            else
            {
                Activator.Dispose();
            }
        }

        return default;

        // Do not call the base, otherwise the standard Dispose will fire.
    }

    private static bool IsStartableService(Service service)
        => service is TypedService typed && typed.ServiceType == typeof(IStartable);

    private bool HasStartableService()
    {
        // Registrations built by the registration builders hold an array, which avoids an
        // enumerator allocation per registration.
        if (Services is Service[] services)
        {
            return Array.Exists(services, IsStartableService);
        }

        foreach (var service in Services)
        {
            if (IsStartableService(service))
            {
                return true;
            }
        }

        return false;
    }

    private IResolvePipeline WaitForResolvePipeline()
    {
        WaitUntilRegistered();

        return _builtComponentPipeline ?? throw new InvalidOperationException(ComponentRegistrationResources.ComponentPipelineHasNotBeenBuilt);
    }
}
