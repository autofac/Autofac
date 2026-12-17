// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core.Resolving.Pipeline;

namespace Autofac.Core.Registration;

/// <summary>
///  A wrapper component registration created only to distinguish it from other adapted registrations.
/// </summary>
internal sealed class ExternalComponentRegistration : ComponentRegistration
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ExternalComponentRegistration"/> class.
    /// </summary>
    /// <param name="service">The service to register for.</param>
    /// <param name="target">The target registration ID.</param>
    public ExternalComponentRegistration(Service service, IComponentRegistration target)
        : base(target.Id, new NoOpActivator(target.Activator.LimitType), target.Lifetime, target.Sharing, target.Ownership, new[] { service }, target.Metadata, target)
    {
    }

    /// <inheritdoc/>
    protected override IResolvePipeline BuildResolvePipeline(IComponentRegistryServices registryServices, IResolvePipelineBuilder pipelineBuilder)
    {
        // Issue #1500: a registration source can publish a component exposing several services
        // before its pipeline is built. Failing here would leave this registration without a
        // pipeline for the life of its registry, so pick the target's pipeline up later instead.
        if (Target is ComponentRegistration { IsResolvePipelineBuilt: false })
        {
            return new PendingTargetPipeline(this);
        }

        // Just use the external pipeline.
        return Target.ResolvePipeline;
    }

    /// <summary>
    /// Stands in for the target's pipeline until the target has built it.
    /// </summary>
    private sealed class PendingTargetPipeline : IResolvePipeline
    {
        private readonly ExternalComponentRegistration _registration;

        public PendingTargetPipeline(ExternalComponentRegistration registration)
        {
            _registration = registration;
        }

        public void Invoke(ResolveRequestContext context)
        {
            // Throws while the target is still unbuilt, as resolving the target itself does. Once it
            // is built every thread that gets here stores the same pipeline, so no lock is needed.
            var pipeline = _registration.Target.ResolvePipeline;
            _registration.ResolvePipeline = pipeline;
            pipeline.Invoke(context);
        }
    }

    private sealed class NoOpActivator : IInstanceActivator
    {
        public NoOpActivator(Type limitType)
        {
            LimitType = limitType;
        }

        public Type LimitType
        {
            get;
        }

        public void ConfigurePipeline(IComponentRegistryServices componentRegistryServices, IResolvePipelineBuilder pipelineBuilder)
        {
            // Should never be invoked.
            throw new InvalidOperationException();
        }

        public void Dispose()
        {
            // Do not do anything here.
        }
    }
}
