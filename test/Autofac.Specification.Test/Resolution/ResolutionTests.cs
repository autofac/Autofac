// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Specification.Test.Scenarios.Parameterization;
using Autofac.Specification.Test.Util;

namespace Autofac.Specification.Test.Resolution;

public class ResolutionTests
{
    [Fact]
    public void ResolveOptionalReturnsNullWhenServiceNotRegistered()
    {
        using var target = Factory.CreateEmptyContainer();
        var inst = target.ResolveOptional<string>();
        Assert.Null(inst);
    }

    [Fact]
    public void ResolveOptionalSuppliesParametersToComponent()
    {
        var cb = new ContainerBuilder();
        cb.RegisterType<Parameterized>();
        var container = cb.Build();
        const string Param1 = "Hello";
        const int Param2 = 42;
        var result = container.ResolveOptional<Parameterized>(
            new NamedParameter("a", Param1),
            new NamedParameter("b", Param2));
        Assert.NotNull(result);
        Assert.Equal(Param1, result.A);
        Assert.Equal(Param2, result.B);
    }

    [Fact]
    public void TryResolveKeyedReturnsFalseWhenServiceNotRegistered()
    {
        using var container = Factory.CreateEmptyContainer();

        Assert.False(container.TryResolveKeyed<object>("name", out var o));
        Assert.Null(o);
    }

    [Fact]
    public void TryResolveKeyedReturnsTrueWhenServiceRegistered()
    {
        var key = new object();

        var cb = new ContainerBuilder();
        cb.RegisterType<object>().Keyed<object>(key);

        var container = cb.Build();

        Assert.True(container.TryResolveKeyed<object>(key, out var o));
        Assert.NotNull(o);
    }

    [Fact]
    public void TryResolveNamedReturnsFalseWhenServiceNotRegistered()
    {
        using var container = Factory.CreateEmptyContainer();

        Assert.False(container.TryResolveNamed<object>("name", out var o));
        Assert.Null(o);
    }

    [Fact]
    public void TryResolveNamedReturnsTrueWhenServiceRegistered()
    {
        const string Name = "name";

        var cb = new ContainerBuilder();
        cb.RegisterType<object>().Named<object>(Name);

        var container = cb.Build();

        Assert.True(container.TryResolveNamed<object>(Name, out var o));
        Assert.NotNull(o);
    }

    [Fact]
    public void TryResolveReturnsFalseWhenNotRegistered()
    {
        using var container = Factory.CreateEmptyContainer();

        Assert.False(container.TryResolve<string>(out var instance));
        Assert.Null(instance);
    }

    [Fact]
    public void TryResolveReturnsInstanceWhenRegistered()
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance("Hello");
        using var container = builder.Build();

        Assert.True(container.TryResolve<string>(out var instance));
        Assert.Equal("Hello", instance);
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
