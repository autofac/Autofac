// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Diagnostics;
using Autofac.Features.Decorators;

namespace Autofac.Core.Resolving.Pipeline;

/// <summary>
///     Context area for a resolve request.
/// </summary>
internal sealed class DefaultResolveRequestContext : ResolveRequestContext
{
    private object? _instance;
    private EventHandler<ResolveRequestCompletingEventArgs>? _requestCompleting;
#if !NET

    // Without Delegate.HasSingleTarget, this avoids allocating an invocation list for the usual single handler.
    // It counts subscriptions, so delegates combined before one subscription run together, as any event's would.
    private bool _hasMultipleRequestCompletingHandlers;
#endif

    /// <summary>
    /// Initializes a new instance of the <see cref="DefaultResolveRequestContext" /> class.
    /// </summary>
    /// <param name="owningOperation">The owning resolve operation.</param>
    /// <param name="request">The initiating resolve request.</param>
    /// <param name="scope">The lifetime scope.</param>
    /// <param name="diagnosticSource">
    /// The <see cref="DiagnosticListener" /> to which trace events should be written.
    /// </param>
    internal DefaultResolveRequestContext(
        IResolveOperation owningOperation,
        in ResolveRequest request,
        ISharingLifetimeScope scope,
        DiagnosticListener diagnosticSource)
    {
        Operation = owningOperation;
        ActivationScope = scope;
        Parameters = KeyedServiceParameterInjector.AddKeyedServiceParameter(request.Service, request.Parameters, request.Registration);

        // Store only the parts of the request the context exposes, rather than copying the whole struct.
        Registration = request.Registration;
        Service = request.Service;
        DecoratorTarget = request.DecoratorTarget;
        PhaseReached = PipelinePhase.ResolveRequestStart;
        DiagnosticSource = diagnosticSource;
    }

    /// <inheritdoc />
    public override event EventHandler<ResolveRequestCompletingEventArgs>? RequestCompleting
    {
        // A request context is only used on the thread running its resolve operation, so the accessors don't need
        // the atomic updates a field-like event gets.
        add
        {
#if !NET
            _hasMultipleRequestCompletingHandlers |= _requestCompleting is not null;
#endif
            _requestCompleting += value;
        }

        remove
        {
            _requestCompleting -= value;
        }
    }

    /// <summary>
    /// Gets a value indicating whether anything is attached to <see cref="RequestCompleting"/>.
    /// </summary>
    public bool HasRequestCompletingHandlers => _requestCompleting is not null;

    /// <inheritdoc />
    public override IResolveOperation Operation
    {
        get;
    }

    /// <inheritdoc />
    public override ISharingLifetimeScope ActivationScope
    {
        get; protected set;
    }

    /// <inheritdoc />
    public override IComponentRegistration Registration
    {
        get;
    }

    /// <inheritdoc />
    public override Service Service
    {
        get;
    }

    /// <inheritdoc />
    public override IComponentRegistration? DecoratorTarget
    {
        get;
    }

    /// <inheritdoc />
    [DisallowNull]
    public override object? Instance
    {
        get => _instance;
        set => _instance = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <inheritdoc />
    public override bool NewInstanceActivated => Instance is not null && PhaseReached == PipelinePhase.Activation;

    /// <inheritdoc />
    public override DiagnosticListener DiagnosticSource
    {
        get;
    }

    /// <inheritdoc />
    public override IEnumerable<Parameter> Parameters
    {
        get; protected set;
    }

    /// <inheritdoc />
    public override PipelinePhase PhaseReached
    {
        get; set;
    }

    /// <inheritdoc />
    public override IComponentRegistry ComponentRegistry => ActivationScope.ComponentRegistry;

    /// <inheritdoc />
    public override DecoratorContext? DecoratorContext
    {
        get; set;
    }

    /// <inheritdoc />
    public override void ChangeScope(ISharingLifetimeScope newScope)
        => ActivationScope = newScope ?? throw new ArgumentNullException(nameof(newScope));

    /// <inheritdoc />
    public override void ChangeParameters(IEnumerable<Parameter> newParameters)
        => Parameters = KeyedServiceParameterInjector.AddKeyedServiceParameter(Service, newParameters ?? throw new ArgumentNullException(nameof(newParameters)), Registration);

    /// <inheritdoc />
    public override object ResolveComponent(in ResolveRequest request)
        => Operation.GetOrCreateInstance(ActivationScope, request);

    /// <summary>
    /// Complete the request, raising any appropriate events. Every handler runs even if an earlier one throws.
    /// </summary>
    /// <param name="failures">Receives the exceptions thrown by handlers; created on the first one.</param>
    public void CompleteRequest(ref List<Exception>? failures)
    {
        var handler = _requestCompleting;
        if (handler is null)
        {
            return;
        }

        var args = new ResolveRequestCompletingEventArgs(this);
#if NET
        if (handler.HasSingleTarget)
        {
            InvokeHandler(handler, args, ref failures);
            return;
        }

        foreach (var single in Delegate.EnumerateInvocationList(handler))
        {
            InvokeHandler(single, args, ref failures);
        }
#else
        if (!_hasMultipleRequestCompletingHandlers)
        {
            InvokeHandler(handler, args, ref failures);
            return;
        }

        foreach (var single in handler.GetInvocationList())
        {
            InvokeHandler((EventHandler<ResolveRequestCompletingEventArgs>)single, args, ref failures);
        }
#endif
    }

    [SuppressMessage("CA1031", "CA1031", Justification = "Issue #1547: every caught exception is rethrown once the remaining handlers have run.")]
    private void InvokeHandler(EventHandler<ResolveRequestCompletingEventArgs> handler, ResolveRequestCompletingEventArgs args, ref List<Exception>? failures)
    {
        try
        {
            handler(this, args);
        }
        catch (Exception ex)
        {
            (failures ??= new()).Add(ex);
        }
    }
}
