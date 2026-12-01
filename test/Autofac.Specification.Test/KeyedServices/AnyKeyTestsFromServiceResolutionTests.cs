// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Specification.Test.KeyedServices;

public class AnyKeyTestsFromServiceResolutionTests
{
    private sealed class AnyKeyService
    {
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
}
