// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Registration;
using Autofac.Specification.Test.Scenarios.Parameterization;
using Autofac.Specification.Test.Scenarios.WithProperty;

namespace Autofac.Specification.Test;

public class ServiceResolutionTests
{
    [Fact]
    public void ResolvingUnregisteredServiceDescribesTheServiceInTheException()
    {
        using var target = Factory.CreateEmptyContainer();
        var ex = Assert.Throws<ComponentNotRegisteredException>(() => target.Resolve<object>());
        Assert.Contains("System.Object", ex.Message, StringComparison.Ordinal);
    }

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
    public void PredicateAndValueParametersArePassedToComponent()
    {
        const string A = "Hello";
        const int B = 42;
        var builder = new ContainerBuilder();

        builder.RegisterType<Parameterized>()
            .WithParameter(
                (pi, c) => pi.Name == "a",
                (pi, c) => A)
            .WithParameter(
                (pi, c) => pi.Name == "b",
                (pi, c) => B);

        var container = builder.Build();
        var result = container.Resolve<Parameterized>();

        Assert.Equal(A, result.A);
        Assert.Equal(B, result.B);
    }

    [Fact]
    public void WithPropertyExpressionSetsProperties()
    {
        const string A = "Hello";
        const bool B = true;
        var builder = new ContainerBuilder();

        builder.RegisterType<WithProps>()
            .WithProperty(x => x.A, A)
            .WithProperty(x => x.B, B);

        var container = builder.Build();
        var result = container.Resolve<WithProps>();

        Assert.Equal(A, result.A);
        Assert.Equal(B, result.B);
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
    public void TryResolveNamedReturnsFalseWhenServiceNotRegistered()
    {
        using var container = Factory.CreateEmptyContainer();

        Assert.False(container.TryResolveNamed<object>("name", out var o));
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
    public void TryResolveKeyedReturnsFalseWhenServiceNotRegistered()
    {
        using var container = Factory.CreateEmptyContainer();

        Assert.False(container.TryResolveKeyed<object>("name", out var o));
        Assert.Null(o);
    }

    [Fact]
    public void ResolveKeyedWithAnyKeyReturnsEveryKeyedRegistration()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<AnyKeyService>().Keyed<AnyKeyService>("first");
        builder.RegisterType<AnyKeyService>().Keyed<AnyKeyService>("second");
        using var container = builder.Build();

        var services = container.ResolveKeyed<IEnumerable<AnyKeyService>>(KeyedService.AnyKey).ToList();

        Assert.Equal(2, services.Count);
    }

    [Fact]
    public void TryResolveKeyedWithAnyKeyReturnsKeyedRegistrations()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<AnyKeyService>().Keyed<AnyKeyService>("only");
        using var container = builder.Build();

        var result = container.TryResolveKeyed<IEnumerable<AnyKeyService>>(KeyedService.AnyKey, out var services);

        Assert.True(result);
        Assert.NotNull(services);
        Assert.Single(services);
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
    public void TryResolveReturnsFalseWhenNotRegistered()
    {
        using var container = Factory.CreateEmptyContainer();

        Assert.False(container.TryResolve<string>(out var instance));
        Assert.Null(instance);
    }

    private sealed class AnyKeyService
    {
    }
}
