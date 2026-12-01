// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Specification.Test.Registration;

public class DelegateRegistrationLimitTypeTests
{
    [Fact]
    public void RegisterDelegateExposesReturnTypeAsImplementationType()
    {
        var cb = new ContainerBuilder();
        cb.Register(c => "Hello").As<object>();
        var container = cb.Build();
        Assert.True(container.ComponentRegistry.TryGetRegistration(
            new TypedService(typeof(object)), out var cr));
        Assert.Equal(typeof(string), cr.Activator.LimitType);
    }
}
