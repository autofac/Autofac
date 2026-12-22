// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Specification.Test.ConstructorSelection;

// Constructor arguments must bind against the registrations visible where the component is resolved, every time. A
// binding cache that kept more than the argument type would break these.
public class ConstructorBindingTests
{
    private interface IDependency
    {
    }

    [Fact]
    public void SiblingScopesEachBindTheirOwnDefault()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<Consumer>();
        builder.RegisterType<Dependency1>().As<IDependency>();
        using var container = builder.Build();

        Assert.IsType<Dependency1>(container.Resolve<Consumer>().Dependency);

        using var scope1 = container.BeginLifetimeScope(b => b.RegisterType<Dependency2>().As<IDependency>());
        using var scope2 = container.BeginLifetimeScope(b => b.RegisterType<Dependency3>().As<IDependency>());

        Assert.IsType<Dependency2>(scope1.Resolve<Consumer>().Dependency);
        Assert.IsType<Dependency3>(scope2.Resolve<Consumer>().Dependency);
        Assert.IsType<Dependency1>(container.Resolve<Consumer>().Dependency);
    }

    private class Consumer
    {
        public Consumer(IDependency dependency)
        {
            Dependency = dependency;
        }

        public IDependency Dependency
        {
            get;
        }
    }

    private class Dependency1 : IDependency
    {
    }

    private class Dependency2 : IDependency
    {
    }

    private class Dependency3 : IDependency
    {
    }

#if NET5_0_OR_GREATER
    private record Component(IOtherService Service, IOtherService2 Service2);

    [Fact]
    public void CanResolveARecord()
    {
        var builder = new ContainerBuilder();

        builder.RegisterType<OtherComponent>().As<IOtherService>();
        builder.RegisterType<OtherComponent2>().As<IOtherService2>();

        builder.RegisterType<Component>();

        var container = builder.Build();

        var record = container.Resolve<Component>();

        Assert.IsType<OtherComponent>(record.Service);
    }

    private interface IOtherService
    {
    }

    private class OtherComponent : IOtherService
    {
    }

    private interface IOtherService2
    {
    }

    private class OtherComponent2 : IOtherService2
    {
    }
#endif
}
