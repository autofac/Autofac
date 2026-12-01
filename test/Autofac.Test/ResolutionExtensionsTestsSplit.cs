// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Activators.ProvidedInstance;
using Autofac.Test.Scenarios.WithProperty;

namespace Autofac.Test;

public class ResolutionExtensionsTestsSplit
{
    [Fact]
    public void WhenComponentIsRegistered_IsRegisteredReturnsTrueForAllServices()
    {
        using var activator = Factory.CreateProvidedInstanceActivator("Hello");
        using var registration = Factory.CreateSingletonRegistration(
            new[] { new TypedService(typeof(object)), new TypedService(typeof(string)) },
            activator);

        using var builder = Factory.CreateEmptyComponentRegistryBuilder();
        builder.Register(registration);
        var target = new ContainerBuilder(builder).Build();

        Assert.True(target.IsRegistered<object>());
        Assert.True(target.IsRegistered<string>());
    }

    [Fact]
    public void WhenServiceIsRegistered_ResolveOptionalReturnsAnInstance()
    {
        using var activator = new ProvidedInstanceActivator("Hello");
        using var builder = Factory.CreateEmptyComponentRegistryBuilder();
        using var registration = Factory.CreateSingletonRegistration(
            new[] { new TypedService(typeof(string)) },
            activator);
        builder.Register(registration);

        var target = new ContainerBuilder(builder).Build();

        var inst = target.ResolveOptional<string>();

        Assert.Equal("Hello", inst);
    }

    [Fact]
    public void RegisterPropertyWithExpressionFieldExceptions()
    {
        const string A = "Hello";
        var builder = new ContainerBuilder();

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            builder.RegisterType<WithProps>().WithProperty(x => x._field, A));
    }

    [Fact]
    public void ResolveKeyed_AnyKeyNonCollection()
    {
        using var container = Factory.CreateEmptyContainer();

        Assert.Throws<DependencyResolutionException>(
            () => container.ResolveKeyed<object>(KeyedService.AnyKey));
    }

    [Fact]
    public void TryResolveKeyed_AnyKeyNonCollection()
    {
        using var container = Factory.CreateEmptyContainer();

        Assert.Throws<DependencyResolutionException>(
            () => container.TryResolveKeyed(KeyedService.AnyKey, typeof(object), out _));
    }
}
