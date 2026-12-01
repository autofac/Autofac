// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Registration;
using Autofac.Core.Resolving.Pipeline;

namespace Autofac.Specification.Test.LifetimeEvents;

public class LifetimeEventTestsFromContainerResolutionTests
{
    private class ReplaceInstanceModule : Module
    {
        protected override void AttachToComponentRegistration(IComponentRegistryBuilder componentRegistry, IComponentRegistration registration)
        {
            registration.ConfigurePipeline(builder => builder.Use(PipelinePhase.Activation, (context, next) =>
            {
                context.Instance = new ReplaceableComponent { IsReplaced = true };
            }));
        }
    }

    private class ReplaceableComponent
    {
        public bool IsReplaced
        {
            get; set;
        }
    }

    [Fact]
    public void ReplaceInstanceInModuleActivatingHandlerProvidesResultToRelease()
    {
        var builder = new ContainerBuilder();
        builder.RegisterModule<ReplaceInstanceModule>();
        builder.RegisterType<ReplaceableComponent>()
            .OnRelease(c => Assert.True(c.IsReplaced));

        using (var container = builder.Build())
        {
            container.Resolve<ReplaceableComponent>();
        }
    }

    [Fact]
    public void ReplaceInstanceInRegistrationActivatingHandlerProvidesResultToRelease()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ReplaceableComponent>()
            .OnActivating(c => c.ReplaceInstance(new ReplaceableComponent { IsReplaced = true }))
            .OnRelease(c => Assert.True(c.IsReplaced));

        using (var container = builder.Build())
        {
            container.Resolve<ReplaceableComponent>();
        }
    }

    [Fact]
    public void ReplacingAnInstanceInActivatingHandlerSubstitutesForResult()
    {
        var supplied = new object();

        var cb = new ContainerBuilder();
        cb.RegisterType<object>().OnActivating(e => e.ReplaceInstance(supplied));
        var c = cb.Build();

        var resolved = c.Resolve<object>();

        Assert.Same(supplied, resolved);
    }
}
