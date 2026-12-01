// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Specification.Test.Util;

namespace Autofac.Specification.Test.Registration;

public class ProvidedInstanceRegistrationTypeTests
{
    [Fact]
    public void RegisterInstanceDefaultsServiceToStaticTypeOfInstance()
    {
        object instance = "Hello";

        var builder = new ContainerBuilder();
        builder.RegisterInstance(instance);
        var container = builder.Build();
        container.AssertRegistered<object>();
        container.AssertNotRegistered<string>();
    }

    [Fact]
    public void RegisterInstanceExposesInstanceTypeAsImplementationType()
    {
        var cb = new ContainerBuilder();
        cb.RegisterInstance("Hello").As<object>();
        var container = cb.Build();
        Assert.True(container.ComponentRegistry.TryGetRegistration(
            new TypedService(typeof(object)), out var cr));
        Assert.Equal(typeof(string), cr.Activator.LimitType);
    }
}
