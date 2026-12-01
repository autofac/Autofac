// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Specification.Test.Registration;

public class RegistrationExtensionsRegisterTypeTests
{
    private interface IA
    {
    }

    private interface IB
    {
    }

    private interface IMyService
    {
    }

    public delegate void MyDelegateType();

    private abstract class MyAbstractClass
    {
    }

    private class MyOpenGeneric<T>
    {
    }

    private struct MyValueType
    {
        public MyValueType(IMyService service)
        {
            Service = service;
        }

        public IMyService Service
        {
            get;
        }
    }

    private class A : IA
    {
    }

    private sealed class MyComponent : IMyService
    {
    }

    [Fact]
    public void RegisterTypeAsSupportedAndUnsupportedService()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<A>().As<IA, IB>();
        Assert.Throws<ArgumentException>(() => builder.Build());
    }

    [Fact]
    public void RegisterTypeAsUnsupportedService()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<string>().As<IA>();
        Assert.Throws<ArgumentException>(() => builder.Build());
    }

    [Fact]
    public void RegisterTypeMustBeConcrete_Generic()
    {
        var builder = new ContainerBuilder();
        Assert.Throws<ArgumentException>(() => builder.RegisterType<IMyService>());
        Assert.Throws<ArgumentException>(() => builder.RegisterType<MyDelegateType>());
        Assert.Throws<ArgumentException>(() => builder.RegisterType<MyAbstractClass>());
        Assert.Throws<ArgumentException>(() => builder.RegisterType<MyValueType>());
    }

    [Theory]
    [InlineData(typeof(MyDelegateType))]
    [InlineData(typeof(IMyService))]
    [InlineData(typeof(MyAbstractClass))]
    [InlineData(typeof(MyOpenGeneric<>))]
    [InlineData(typeof(MyValueType))]
    public void RegisterTypeMustBeConcrete_Parameter(Type type)
    {
        var builder = new ContainerBuilder();
        Assert.Throws<ArgumentException>(() => builder.RegisterType(type));
    }

    [Fact]
    public void RegisterTypesIgnoresNullValues()
    {
        var container = new ContainerBuilder().Build().BeginLifetimeScope(b =>
            b.RegisterTypes(null!, typeof(MyComponent), null!));

        Assert.Single(container.ComponentRegistry.Registrations);
        Assert.True(container.TryResolve(typeof(MyComponent), out var _));
    }
}
