// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Specification.Test.Features.LazyDependencies;

public class LazyResolutionTests
{
    [Fact]
    public void LazyWorksWithCircularPropertyDependencies()
    {
        var builder = new ContainerBuilder();

        builder.RegisterType<A>()
            .SingleInstance();
        builder.RegisterType<B>()
            .SingleInstance()
            .PropertiesAutowired(PropertyWiringOptions.AllowCircularDependencies);

        var container = builder.Build();
        Assert.NotNull(container.Resolve<A>());
    }

    private static IContainer GetContainerWithLazyObject()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<object>();
        return builder.Build();
    }

    [Fact]
    public void WhenLazyIsResolvedValueIsNotYetCreated()
    {
        var container = GetContainerWithLazyObject();
        var lazy = container.Resolve<Lazy<object>>();
        Assert.False(lazy.IsValueCreated);
    }

    [Fact]
    public void WhenLazyIsResolvedValueProvided()
    {
        var container = GetContainerWithLazyObject();
        var lazy = container.Resolve<Lazy<object>>();
        Assert.IsType<object>(lazy.Value);
    }

    [Fact]
    public void WhenTIsRegisteredByNameCanResolveLazyTByName()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<object>().Named<object>("foo");
        var container = builder.Build();
        Assert.True(container.IsRegisteredWithName<Lazy<object>>("foo"));
    }

    [Fact]
    public void WhenTIsRegisteredCanResolveLazyT()
    {
        var container = GetContainerWithLazyObject();
        Assert.True(container.IsRegistered<Lazy<object>>());
    }

    private class A
    {
        public A(Lazy<B> b)
        {
        }
    }

    private class B
    {
        public A? A
        {
            get; set;
        }
    }
}
