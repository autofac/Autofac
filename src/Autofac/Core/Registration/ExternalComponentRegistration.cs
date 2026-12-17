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
        // Just use the external pipeline. Another thread can still be preparing it in the parent
        // (issue #1500), and this runs under the child's service lock, so it is then read when
        // first invoked instead of waited for here.
        var target = Target;
        if (target.PipelineOwner() is { IsResolvePipelineBuilt: false })
        {
            return new TargetPipeline(target);
        }

        return target.ResolvePipeline;
    }

    private sealed class TargetPipeline : IResolvePipeline
    {
        private readonly IComponentRegistration _target;

        public TargetPipeline(IComponentRegistration target)
        {
            _target = target;
        }

        public void Invoke(ResolveRequestContext context) => _target.ResolvePipeline.Invoke(context);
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
