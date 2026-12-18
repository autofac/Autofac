// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Runtime.CompilerServices;
using Autofac.Core;

namespace Autofac.Specification.Test.Decorators;

public class OpenGenericDecoratorChainTests
{
    private interface IService<T>
    {
        IService<T> Decorated
        {
            get;
        }
    }

    private interface IOtherService<T>
    {
    }

    private interface IPairFirst<T, TU>
    {
    }

    private interface IPairSecond<T, TU>
    {
    }

    private interface IPairThird<T, TU>
    {
    }

    private interface IPairFourth<T, TU>
    {
    }

    private class ImplementorA<T> : IService<T>
    {
        public IService<T> Decorated
        {
            get
            {
                return this;
            }
        }
    }

    private class ImplementorB<T> : IService<T>
    {
        public IService<T> Decorated
        {
            get
            {
                return this;
            }
        }
    }

    private class StringImplementor : IService<string>
    {
        public IService<string> Decorated
        {
            get
            {
                return this;
            }
        }
    }

    private class IntAndStringImplementor : IService<int>, IService<string>
    {
        IService<int> IService<int>.Decorated => this;

        IService<string> IService<string>.Decorated => this;
    }

    private class PairImplementor : IPairFirst<int, string>, IPairSecond<string, int>
    {
    }

    private class PairDecorator<T, TU> : IPairFirst<T, TU>, IPairThird<T, TU>, IPairSecond<TU, T>, IPairFourth<TU, T>
    {
        public PairDecorator(IPairFirst<T, TU> decorated)
        {
        }
    }

    private abstract class Decorator<T> : IService<T>
    {
        protected Decorator(IService<T> decorated)
        {
            Decorated = decorated;
        }

        public IService<T> Decorated
        {
            get;
        }
    }

    private class DecoratorA<T> : Decorator<T>
    {
        public DecoratorA(IService<T> decorated)
            : base(decorated)
        {
        }
    }

    private class DecoratorWithOtherService<T> : Decorator<T>, IOtherService<T>
    {
        public DecoratorWithOtherService(IService<T> decorated)
            : base(decorated)
        {
        }
    }

    private class DecoratorB<T> : Decorator<T>
    {
        public DecoratorB(IService<T> decorated, string parameter)
            : base(decorated)
        {
            Parameter = parameter;
        }

        public string Parameter
        {
            get;
        }
    }

    private const string ParameterValue = "Abc";

    private readonly IContainer _container;

    public OpenGenericDecoratorChainTests()
    {
        // Order is:
        //    A -> B(p) -> ImplementorA
        //    A -> B(p) -> ImplementorB
        //    A -> B(p) -> StringImplementor (string only)
        var builder = new ContainerBuilder();

        builder.RegisterType<StringImplementor>()
            .Named<IService<string>>("implementor");

        builder.RegisterGeneric(typeof(ImplementorA<>))
            .Named("implementor", typeof(IService<>));

        builder.RegisterGeneric(typeof(ImplementorB<>))
            .Named("implementor", typeof(IService<>));

        builder.RegisterGenericDecorator(typeof(DecoratorB<>), typeof(IService<>), fromKey: "implementor", toKey: "b")
            .WithParameter("parameter", ParameterValue);

        builder.RegisterGenericDecorator(typeof(DecoratorA<>), typeof(IService<>), fromKey: "b");

        _container = builder.Build();
    }

    [Fact]
    public void AllGenericImplemetationsAreDecorated()
    {
        Assert.Equal(2, _container.Resolve<IEnumerable<IService<int>>>().Count());
    }

    [Fact]
    public void CanResolveDecoratorService()
    {
        Assert.NotNull(_container.Resolve<IService<int>>());
    }

    [Fact]
    public void DecoratorClosedForEachServiceOfOneComponentIsKeptApart()
    {
        // Issue #1500: one component decorated as two closed services gets a decorator for each.
        var builder = new ContainerBuilder();
        builder.RegisterType<IntAndStringImplementor>()
            .Named<IService<int>>("implementor")
            .Named<IService<string>>("implementor");
        builder.RegisterGenericDecorator(typeof(DecoratorWithOtherService<>), typeof(IService<>), fromKey: "implementor")
            .As(typeof(IService<>))
            .As(typeof(IOtherService<>));
        using var container = builder.Build();

        Assert.IsType<DecoratorWithOtherService<int>>(container.Resolve<IService<int>>());
        Assert.IsType<DecoratorWithOtherService<string>>(container.Resolve<IService<string>>());
    }

    [Fact]
    public void DecoratorClosedInDifferentArgumentOrdersIsRegisteredForEach()
    {
        // Issue #1500: one closed decorator type can expose different service sets, depending on
        // which service closed it.
        var builder = new ContainerBuilder();
        builder.RegisterType<PairImplementor>()
            .Named("implementor", typeof(IPairFirst<int, string>))
            .Named("implementor", typeof(IPairSecond<string, int>));
        builder.RegisterGenericDecorator(typeof(PairDecorator<,>), typeof(IPairFirst<,>), fromKey: "implementor")
            .As(typeof(IPairFirst<,>), typeof(IPairThird<,>), typeof(IPairSecond<,>), typeof(IPairFourth<,>));
        using var container = builder.Build();

        Assert.IsType<PairDecorator<int, string>>(container.Resolve<IPairFirst<int, string>>());
        Assert.IsType<PairDecorator<int, string>>(container.Resolve<IPairSecond<string, int>>());
    }

    [Fact]
    public void DecoratorExposingAnotherServiceIsSharedWithIt()
    {
        // Issue #1500: each service is queried separately, and either one may be resolved first.
        var builder = new ContainerBuilder();
        builder.RegisterGeneric(typeof(ImplementorA<>)).Named("implementor", typeof(IService<>));
        builder.RegisterGenericDecorator(typeof(DecoratorWithOtherService<>), typeof(IService<>), fromKey: "implementor")
            .As(typeof(IService<>))
            .As(typeof(IOtherService<>))
            .SingleInstance();
        using var container = builder.Build();

        var other = container.Resolve<IOtherService<int>>();

        Assert.Same(other, container.Resolve<IService<int>>());
        Assert.IsType<ImplementorA<int>>(((DecoratorWithOtherService<int>)other).Decorated);
    }

    [Fact]
    public void DecoratorSharedInAChildScopeIsReleasedWithTheScope()
    {
        // Issue #1500: the container's decorator source keeps the decorator it made for each
        // decorated component, and must not keep a disposed scope's components alive.
        var builder = new ContainerBuilder();
        builder.RegisterGenericDecorator(typeof(DecoratorWithOtherService<>), typeof(IService<>), fromKey: "implementor")
            .As(typeof(IService<>))
            .As(typeof(IOtherService<>));
        using var container = builder.Build();

        var decorated = ResolveInChildScope(container);

        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(5);
        while (decorated.IsAlive && DateTime.UtcNow < deadline)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.False(decorated.IsAlive);
    }

    [Fact]
    public void ParametersArePassedToB()
    {
        Assert.Equal(ParameterValue, ((DecoratorB<int>)_container.Resolve<IService<int>>().Decorated).Parameter);
    }

    [Fact]
    public void TheDefaultImplementorIsTheLastRegistered()
    {
        var defaultChain = _container.Resolve<IService<int>>();
        Assert.IsType<ImplementorB<int>>(defaultChain.Decorated.Decorated);
    }

    [Fact]
    public void TheFirstDecoratorIsA()
    {
        Assert.IsType<DecoratorA<int>>(_container.Resolve<IService<int>>());
    }

    [Fact]
    public void TheSecondDecoratorIsB()
    {
        Assert.IsType<DecoratorB<int>>(_container.Resolve<IService<int>>().Decorated);
    }

    [Fact]
    public void ThereAreTwoBLevelDecoratorsOfInt()
    {
        Assert.Equal(2, _container.ResolveNamed<IEnumerable<IService<int>>>("b").Count());
    }

    [Fact]
    public void ThereAreTwoImplementorsOfInt()
    {
        Assert.Equal(2, _container.ResolveNamed<IEnumerable<IService<int>>>("implementor").Count());
    }

    [Fact]
    public void WhenClosedImplementationsAreAvailableTheyAreDecorated()
    {
        Assert.Equal(3, _container.Resolve<IEnumerable<IService<string>>>().Count());
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference ResolveInChildScope(IContainer container)
    {
        using var scope = container.BeginLifetimeScope(b => b.RegisterGeneric(typeof(ImplementorA<>)).Named("implementor", typeof(IService<>)));
        scope.Resolve<IService<int>>();
        scope.Resolve<IOtherService<int>>();
        return new WeakReference(scope.ComponentRegistry.RegistrationsFor(new KeyedService("implementor", typeof(IService<int>))).Single());
    }
}
