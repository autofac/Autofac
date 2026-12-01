// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Specification.Test.Registration;

public class ModuleRegistrationExtensionsTests
{
    internal class ObjectModule : Module
    {
        public bool ConfigureCalled
        {
            get; private set;
        }

        protected override void Load(ContainerBuilder builder)
        {
            if (builder == null)
            {
                throw new ArgumentNullException(nameof(builder));
            }

            ConfigureCalled = true;
            builder.RegisterType<object>().SingleInstance();
        }
    }

    [Fact]
    public void OnlyIf_RequiresPredicate()
    {
        var mod = new ObjectModule();
        var builder = new ContainerBuilder();
        Assert.Throws<ArgumentNullException>(() => builder.RegisterModule(mod).OnlyIf(null!));
    }

    [Fact]
    public void OnlyIf_RequiresRegistrar()
    {
        _ = new ObjectModule();
        _ = new ContainerBuilder();
        Assert.Throws<ArgumentNullException>(() => ModuleRegistrationExtensions.OnlyIf(null!, reg => true));
    }

    [Fact]
    public void IfNotRegistered_RequiresRegistrar()
    {
        _ = new ObjectModule();
        _ = new ContainerBuilder();
        Assert.Throws<ArgumentNullException>(() => ModuleRegistrationExtensions.IfNotRegistered(null!, typeof(object)));
    }

    [Fact]
    public void IfNotRegistered_RequiresType()
    {
        var mod = new ObjectModule();
        var builder = new ContainerBuilder();
        Assert.Throws<ArgumentNullException>(() => builder.RegisterModule(mod).IfNotRegistered(null!));
    }
}
