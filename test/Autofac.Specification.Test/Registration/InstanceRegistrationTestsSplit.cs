// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Specification.Test.Registration;

public class InstanceRegistrationTestsSplit
{
    private interface IA
    {
    }

    private interface IB
    {
    }

    private class A : IA, IB
    {
    }

    [Fact]
    public void RegisterInstanceAsImplementedInterfaces()
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance(new A()).AsImplementedInterfaces();
        var context = builder.Build();
        var resultA = context.Resolve<IA>();
        var resultB = context.Resolve<IB>();
        Assert.NotNull(resultA);
        Assert.NotNull(resultB);
    }

    [Fact]
    public void RegisterInstanceAsSelf()
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance(new A()).AsSelf();
        var context = builder.Build();

        var result = context.Resolve<A>();
        Assert.NotNull(result);
    }
}
