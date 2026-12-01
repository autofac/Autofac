// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Specification.Test.Util;

namespace Autofac.Specification.Test.Resolution;

public class ContainerResolutionTests
{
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
    public void ContainerRegistersLifetimeScopeAndComponentContext()
    {
        using var container = Factory.CreateEmptyContainer();
        Assert.True(container.IsRegistered<ILifetimeScope>());
        Assert.True(container.IsRegistered<IComponentContext>());
    }

    [Fact]
    public void ResolvingComponentContextReturnsCurrentScope()
    {
        using var c = Factory.CreateEmptyContainer();
        var l = c.BeginLifetimeScope();
        Assert.Same(l, l.Resolve<IComponentContext>());
    }

    [Fact]
    public void ResolvingLifetimeScopeReturnsCurrentScope()
    {
        using var c = Factory.CreateEmptyContainer();
        var l = c.BeginLifetimeScope();
        Assert.Same(l, l.Resolve<ILifetimeScope>());
    }
}
