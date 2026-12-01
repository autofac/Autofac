// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Specification.Test.Registration;

public class ReflectiveRegistrationLimitTypeTests
{
    private class A1
    {
    }

    [Fact]
    public void RegisterTypeExposesTypeAsImplementationType()
    {
        var cb = new ContainerBuilder();
        cb.RegisterType(typeof(A1)).As<object>();
        var container = cb.Build();
        Assert.True(container.ComponentRegistry.TryGetRegistration(new TypedService(typeof(object)), out var cr));
        Assert.Equal(typeof(A1), cr.Activator.LimitType);
    }
}
