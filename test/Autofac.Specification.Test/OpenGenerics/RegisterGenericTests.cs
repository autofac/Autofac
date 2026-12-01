// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Specification.Test.OpenGenerics.Scenarios.GenericConstraints;
using Autofac.Specification.Test.Util;

namespace Autofac.Specification.Test.OpenGenerics;

public class RegisterGenericTests
{
    private interface IG<T>
    {
    }

    private class G<T> : IG<T>
    {
        public G()
        {
        }

        public G(int i)
        {
            I = i;
        }

        public int I
        {
            get; private set;
        }
    }

    [Fact]
    public void AsImplementedInterfacesOnOpenGeneric()
    {
        var builder = new ContainerBuilder();
        builder.RegisterGeneric(typeof(SelfComponent<>)).AsImplementedInterfaces();
        var context = builder.Build();
        var result = context.Resolve<IImplementedInterface<object>>();
        Assert.NotNull(result);
    }

    [Fact]
    public void AsSelfOnOpenGeneric()
    {
        var builder = new ContainerBuilder();
        builder.RegisterGeneric(typeof(SelfComponent<>)).AsSelf();
        var context = builder.Build();
        var result = context.Resolve<SelfComponent<object>>();
        Assert.NotNull(result);
    }

    [Fact]
    public void BuildGenericRegistration()
    {
        var componentType = typeof(G<>);
        var serviceType = typeof(IG<>);
        var concreteServiceType = typeof(IG<int>);

        var cb = new ContainerBuilder();
        cb.RegisterGeneric(componentType)
            .As(serviceType);
        var c = cb.Build();

        var g1 = c.Resolve(concreteServiceType);
        var g2 = c.Resolve(concreteServiceType);

        Assert.NotNull(g1);
        Assert.NotNull(g2);
        Assert.NotSame(g1, g2);
        Assert.True(g1.GetType().GetGenericTypeDefinition() == componentType);
    }

    [Fact]
    public void ExposesImplementationType()
    {
        var cb = new ContainerBuilder();
        cb.RegisterGeneric(typeof(G<>)).As(typeof(IG<>));
        var container = cb.Build();
        Assert.True(container.ComponentRegistry.TryGetRegistration(
            new TypedService(typeof(IG<int>)), out var cr));
        Assert.Equal(typeof(G<int>), cr.Activator.LimitType);
    }

    [Fact]
    public void FiresPreparing()
    {
        var preparingFired = 0;
        var cb = new ContainerBuilder();
        cb.RegisterGeneric(typeof(G<>))
            .As(typeof(IG<>))
            .OnPreparing(e => ++preparingFired);
        var container = cb.Build();
        container.Resolve<IG<int>>();
        Assert.Equal(1, preparingFired);
    }

    [Fact]
    public void MultipleTypeParametersAreMatched()
    {
        var cb = new ContainerBuilder();
        cb.RegisterGeneric(typeof(TwoParams<,>)).As(typeof(ITwoParams<,>));
        var c = cb.Build();
        var result = c.Resolve<ITwoParams<int, string>>();
        Assert.NotNull(result);
    }

    private interface ITwoParams<T, TU>
    {
    }

    private class TwoParams<T, TU> : ITwoParams<T, TU>
    {
    }

    // Issue #1315: Class services fail to resolve if the names on the type
    // arguments are changed. We should be able to handle a deep inheritance chain.
    [Fact]
    public void ResolveClassTwoLevelsDownWithRenamedTypeArguments()
    {
        var containerBuilder = new ContainerBuilder();
        containerBuilder.RegisterGeneric(typeof(TwoLevelsDerivedRepository<,>)).As(typeof(BaseRepository<,>));

        var container = containerBuilder.Build();
        var resolved = container.Resolve<BaseRepository<string, int>>();
        Assert.IsType<TwoLevelsDerivedRepository<int, string>>(resolved);
    }

    // Issue #1315: Class services fail to resolve if the names on the type
    // arguments are changed.
    [Fact]
    public void ResolveClassWithRenamedTypeArguments()
    {
        var containerBuilder = new ContainerBuilder();
        containerBuilder.RegisterGeneric(typeof(DerivedRepository<,>)).As(typeof(BaseRepository<,>));

        var container = containerBuilder.Build();
        var resolved = container.Resolve<BaseRepository<string, int>>();
        Assert.IsType<DerivedRepository<int, string>>(resolved);
    }

    [Fact]
    public void ResolveWithMultipleCandidatesLimitedByGenericConstraintsShouldSucceed()
    {
        var containerBuilder = new ContainerBuilder();
        containerBuilder.RegisterType<A>().As<IA>();
        containerBuilder.RegisterGeneric(typeof(Unrelated<>)).As(typeof(IB<>));
        containerBuilder.RegisterType<Required>().As<IB<ClassWithParameterlessButNotPublicConstructor>>();

        var container = containerBuilder.Build();
        var resolved = container.Resolve<IA>();
        Assert.NotNull(resolved);
    }

    [Fact]
    public void SuppliesParameterToConcreteComponent()
    {
        var cb = new ContainerBuilder();
        cb.RegisterGeneric(typeof(G<>)).WithParameter(new NamedParameter("i", 42));
        var c = cb.Build();
        var g = c.Resolve<G<string>>();
        Assert.Equal(42, g.I);
    }

    private interface IImplementedInterface<T>
    {
    }

    [Fact]
    public void WhenAnOpenGenericIsRegisteredItProvidesOnlyOneImplementation()
    {
        var cb = new ContainerBuilder();
        cb.RegisterGeneric(typeof(G<>)).As(typeof(IG<>));
        var c = cb.Build();
        Assert.Single(c.Resolve<IEnumerable<IG<int>>>());
    }

    [Fact]
    public void WhenAnOpenGenericIsRegisteredWithANameItCannotBeResolvedWithoutOne()
    {
        var cb = new ContainerBuilder();
        cb.RegisterGeneric(typeof(G<>)).Named("n", typeof(IG<>));
        var c = cb.Build();
        Assert.Empty(c.Resolve<IEnumerable<IG<int>>>());
    }

    [Fact]
    public void WhenAnOpenGenericIsRegisteredWithANameItProvidesOnlyOneImplementation()
    {
        var cb = new ContainerBuilder();
        cb.RegisterGeneric(typeof(G<>)).Named("n", typeof(IG<>));
        var c = cb.Build();
        Assert.Single(c.ResolveNamed<IEnumerable<IG<int>>>("n"));
    }

    [Fact]
    public void WhenNoServicesExplicitlySpecifiedGenericComponentTypeIsService()
    {
        var cb = new ContainerBuilder();
        cb.RegisterGeneric(typeof(G<>));
        var c = cb.Build();
        c.AssertRegistered<G<int>>();
    }

    [Fact]
    public void WhenRegistrationNamedGenericRegistrationsSuppliedViaName()
    {
        const string Name = "n";
        var cb = new ContainerBuilder();
        cb.RegisterGeneric(typeof(G<>))
            .Named(Name, typeof(IG<>));
        var c = cb.Build();
        Assert.True(c.IsRegisteredWithName<IG<int>>(Name));
        Assert.True(c.IsRegisteredWithName<IG<string>>(Name));
    }

    private class SelfComponent<T> : IImplementedInterface<T>
    {
    }

    private class BaseRepository<T1, T2>
    {
    }

    // Issue #1315: Class services fail to resolve if the names on the type
    // arguments are changed.
    private class DerivedRepository<TSecond, TFirst> : BaseRepository<TFirst, TSecond>
    {
    }

    private class TwoLevelsDerivedRepository<TA, TB> : DerivedRepository<TA, TB>
    {
    }
}
