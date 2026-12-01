// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Specification.Test.Features;

public class AutoActivateTestsFromStartableTests
{
    private interface IMyService
    {
    }

    private sealed class MyComponent : IMyService
    {
    }

    private sealed class MyComponent2
    {
    }

    [Fact]
    public void AutoActivateActivatesRegisteredInstanceWhenDefaultServiceOverloaded()
    {
        var instanceCount = 0;
        var builder = new ContainerBuilder();
        builder.RegisterInstance(new MyComponent2()).As<object>().OnActivated(_ => instanceCount++);
        builder.RegisterType<object>();
        builder.Build();
        Assert.Equal(1, instanceCount);
    }

    [Fact]
    public void AutoActivateInChildScopeActivatesComponent()
    {
        // Issue #567
        var singletonCount = 0;
        var container = new ContainerBuilder().Build();
        using (var scope = container.BeginLifetimeScope(b => b.RegisterType<MyComponent>().As<IMyService>().SingleInstance().AutoActivate().OnActivated(e => singletonCount++)))
        {
            Assert.Equal(1, singletonCount);
        }
    }

    [Fact]
    public void AutoActivateKeepsDefaultSelfService()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<MyComponent2>().AutoActivate();
        using var container = builder.Build();
        Assert.True(container.IsRegistered<MyComponent2>());
    }

    [Fact]
    public void AutoActivateResolvesComponentsWhenContainerBuilt()
    {
        var singletonCount = 0;
        var instanceCount = 0;
        var builder = new ContainerBuilder();
        builder.RegisterType<MyComponent>().As<IMyService>().SingleInstance().AutoActivate().OnActivated(e => singletonCount++);
        builder.RegisterType<MyComponent2>().AutoActivate().OnActivated(e => instanceCount++);
        builder.Build();
        Assert.Equal(1, singletonCount);
        Assert.Equal(1, instanceCount);
    }

    [Fact]
    public void ChildScopeRegistrationsDoNotReactivateParentAutoActivate()
    {
        // Issue #567
        var parentCount = 0;
        var childCount = 0;
        var builder = new ContainerBuilder();
        builder.RegisterType<MyComponent2>().AutoActivate().OnActivated(e => parentCount++);
        var container = builder.Build();
        using (var scope = container.BeginLifetimeScope(b => b.RegisterType<MyComponent>().AutoActivate().OnActivated(e => childCount++)))
        {
            using (var scope2 = scope.BeginLifetimeScope(b => b.RegisterInstance("x")))
            {
                Assert.Equal(1, childCount);
                Assert.Equal(1, parentCount);
            }
        }
    }

    [Fact]
    public void MultipleAutoActivateFlagsStartComponentOnce()
    {
        var instanceCount = 0;
        var builder = new ContainerBuilder();
        builder.RegisterType<MyComponent2>().AutoActivate().AutoActivate().AutoActivate().OnActivated(e => instanceCount++);
        builder.Build();
        Assert.Equal(1, instanceCount);
    }
}
