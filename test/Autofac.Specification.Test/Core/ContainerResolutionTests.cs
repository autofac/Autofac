// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Registration;
using Autofac.Core.Resolving.Pipeline;
using Autofac.Specification.Test.Scenarios.Parameterization;
using Autofac.Specification.Test.Util;

namespace Autofac.Specification.Test.Core;

public class ContainerResolutionTests
{
    [Fact]
    public void ResolveWithParametersPassesParametersToDelegate()
    {
        var cb = new ContainerBuilder();
        cb.Register((c, p) => new Parameterized(p.Named<string>("a"), p.Named<int>("b")));
        var container = cb.Build();
        var aVal = "Hello";
        var bVal = 42;
        var result = container.Resolve<Parameterized>(
            new NamedParameter("a", aVal),
            new NamedParameter("b", bVal));
        Assert.NotNull(result);
        Assert.Equal(aVal, result.A);
        Assert.Equal(bVal, result.B);
    }

    [Fact]
    public void ResolveWithParametersPassesParametersToConstructor()
    {
        var cb = new ContainerBuilder();
        cb.RegisterType<Parameterized>();
        var container = cb.Build();
        var aVal = "Hello";
        var bVal = 42;
        var result = container.Resolve<Parameterized>(
            new NamedParameter("a", aVal),
            new NamedParameter("b", bVal));
        Assert.NotNull(result);
        Assert.Equal(aVal, result.A);
        Assert.Equal(bVal, result.B);
    }

    [Fact]
    public void ContainerImplementsServiceProvider()
    {
        var cb = new ContainerBuilder();
        cb.RegisterType<object>();
        var container = cb.Build();
        var sp = (IServiceProvider)container;
        var o = sp.GetService(typeof(object));
        Assert.NotNull(o);
        var s = sp.GetService(typeof(string));
        Assert.Null(s);
    }

    [Fact]
    public void ResolveNamedReturnsNamedRegistration()
    {
        var myName = "Something";
        var cb = new ContainerBuilder();
        cb.RegisterType<object>().Named<object>(myName);
        var container = cb.Build();
        var o = container.ResolveNamed<object>(myName);
        Assert.NotNull(o);
    }

    [Fact]
    public void ResolveKeyedReturnsKeyedRegistration()
    {
        var myKey = new object();
        var component = new object();

        var cb = new ContainerBuilder();
        cb.Register(c => component).Keyed<object>(myKey);
        var container = cb.Build();

        var o = container.ResolveKeyed<object>(myKey);
        Assert.Same(component, o);
    }

    [Fact]
    public void ResolveKeyedWithServiceTypeReturnsKeyedRegistration()
    {
        var myKey = new object();
        var component = new object();

        var cb = new ContainerBuilder();
        cb.Register(c => component).Keyed<object>(myKey);
        var container = cb.Build();

        var o = container.ResolveKeyed(myKey, typeof(object));
        Assert.Same(component, o);
    }

    [Fact]
    public void ContainerRegistersLifetimeScopeAndComponentContext()
    {
        using var container = Factory.CreateEmptyContainer();
        Assert.True(container.IsRegistered<ILifetimeScope>());
        Assert.True(container.IsRegistered<IComponentContext>());
    }

    [Fact]
    public void ResolvingLifetimeScopeReturnsCurrentScope()
    {
        using var c = Factory.CreateEmptyContainer();
        var l = c.BeginLifetimeScope();
        Assert.Same(l, l.Resolve<ILifetimeScope>());
    }

    [Fact]
    public void ResolvingComponentContextReturnsCurrentScope()
    {
        using var c = Factory.CreateEmptyContainer();
        var l = c.BeginLifetimeScope();
        Assert.Same(l, l.Resolve<IComponentContext>());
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
    public async Task AsyncContainerDisposeTriggersAsyncServiceDispose()
    {
        var builder = new ContainerBuilder();
        builder.Register(c => new AsyncDisposeTracker()).SingleInstance();

        AsyncDisposeTracker tracker;

        await using (var container = builder.Build())
        {
            tracker = container.Resolve<AsyncDisposeTracker>();

            Assert.False(tracker.IsSyncDisposed);
            Assert.False(tracker.IsAsyncDisposed);
        }

        Assert.False(tracker.IsSyncDisposed);
        Assert.True(tracker.IsAsyncDisposed);
    }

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
}
