// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Specification.Test.KeyedServices;

public class KeyedServiceTestsFromContainerResolutionTests
{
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
    public void ResolveNamedReturnsNamedRegistration()
    {
        var myName = "Something";
        var cb = new ContainerBuilder();
        cb.RegisterType<object>().Named<object>(myName);
        var container = cb.Build();
        var o = container.ResolveNamed<object>(myName);
        Assert.NotNull(o);
    }
}
