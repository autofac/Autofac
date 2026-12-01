// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;

namespace Autofac.Specification.Test.Registration;

public class RegistrationExtensionsOnlyIfTests
{
    private interface IService
    {
    }

    private interface IService<T>
    {
    }

    private class Decorator<T> : IService<T>
    {
        public Decorator(IService<T> decorated)
        {
            Decorated = decorated;
        }

        public IService<T> Decorated
        {
            get;
        }
    }

    private class Decorator : IService
    {
        public Decorator(IService decorated)
        {
            Decorated = decorated;
        }

        public IService Decorated
        {
            get;
        }
    }

    private interface IService2
    {
    }

    private interface IService2<T>
    {
    }

    [Fact]
    public void OnlyIf_NullPredicate()
    {
        var builder = new ContainerBuilder();
        var rb = builder.RegisterType<object>();
        Assert.Throws<ArgumentNullException>(() => rb.OnlyIf(null!));
    }

    [Fact]
    public void OnlyIf_NullRegistration()
    {
        Assert.Throws<ArgumentNullException>(() => RegistrationExtensions.OnlyIf<object, ConcreteReflectionActivatorData, SingleRegistrationStyle>(null!, reg => true));
    }

    [Fact]
    public void OnlyIf_StandaloneBuilder()
    {
        var rb = RegistrationBuilder.ForType(typeof(object));
        Assert.Throws<NotSupportedException>(() => rb.OnlyIf(reg => true));
    }
}
