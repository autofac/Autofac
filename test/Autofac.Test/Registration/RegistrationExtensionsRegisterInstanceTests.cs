// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Test.Registration;

public class RegistrationExtensionsRegisterInstanceTests
{
    private interface IA
    {
    }

    [Fact]
    public void RegisterInstance_NullInstance()
    {
        var builder = new ContainerBuilder();
        Assert.Throws<ArgumentNullException>(() => builder.RegisterInstance((object)null!));
    }

    [Fact]
    public void RegisterInstance_InstancePerDependency()
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance(new object()).InstancePerDependency();
        Assert.Throws<InvalidOperationException>(() => builder.Build());
    }

    [Fact]
    public void RegisterInstance_InstancePerLifetimeScope()
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance(new object()).InstancePerLifetimeScope();
        Assert.Throws<InvalidOperationException>(() => builder.Build());
    }

    [Fact]
    public void RegisterInstance_UnsupportedService()
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance("hello").As<IA>();
        Assert.Throws<ArgumentException>(() => builder.Build());
    }
}
