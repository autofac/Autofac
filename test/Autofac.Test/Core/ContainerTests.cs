// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Test.Core;

public class ContainerTests
{
    [Fact]
    public void TryResolveNamed_RegisteredKeyedService()
    {
        var name = "name";

        using var activator = Factory.CreateProvidedInstanceActivator(new object());
        using var r = Factory.CreateSingletonRegistration(
            new Service[] { new KeyedService(name, typeof(string)) },
            activator);

        using var builder = Factory.CreateEmptyComponentRegistryBuilder();
        builder.Register(r);

        var c = new ContainerBuilder(builder).Build();

        Assert.True(c.TryResolveNamed(name, typeof(string), out var o));
        Assert.NotNull(o);

        Assert.False(c.IsRegistered<object>());
    }
}
