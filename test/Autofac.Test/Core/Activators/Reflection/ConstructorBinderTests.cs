// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Reflection;
#if NET
using System.Runtime.CompilerServices;
#endif
using Autofac.Core;
using Autofac.Core.Activators.Reflection;

namespace Autofac.Test.Core.Activators.Reflection;

public class ConstructorBinderTests
{
    private class ThrowsInCtor
    {
        public const string Message = "Message";

        public ThrowsInCtor()
        {
            throw new InvalidOperationException(Message);
        }
    }

    private class ServiceWithInParameter
    {
        public ServiceWithInParameter(in int input)
        {
        }
    }

    private class CtorWithDoubleParam
    {
        public double Value
        {
            get;
        }

        public CtorWithDoubleParam(double value)
        {
            Value = value;
        }
    }

    public enum Foo
    {
        A,
        B,
    }

    private class CtorWithInt
    {
        public int Value
        {
            get;
        }

        public CtorWithInt(int value)
        {
            Value = value;
        }
    }

    private struct Point
    {
        public Point(int x)
        {
            X = x;
        }

        public int X
        {
            get;
        }
    }

    private class CtorWithPoint
    {
        public CtorWithPoint(Point value)
        {
            Value = value;
        }

        public Point Value
        {
            get;
        }
    }

    private class CtorPrivate
    {
        private CtorPrivate(int value)
        {
            Value = value;
        }

        public int Value
        {
            get;
        }
    }

    private abstract class AbstractWithCtor
    {
        protected AbstractWithCtor(int value)
        {
        }
    }

    private class OpenGeneric<T>
    {
        public OpenGeneric(T value)
        {
        }
    }

    private class StaticCtor
    {
        static StaticCtor()
        {
        }
    }

    // Used by one test only, so no other test has already called its invoker.
    private class InstantiatedOnce
    {
    }

    private class Dependency
    {
    }

    private class Missing
    {
    }

    private class CtorWithDependency
    {
        public CtorWithDependency(Dependency dependency)
        {
            Dependency = dependency;
        }

        public Dependency Dependency
        {
            get;
        }
    }

    private class CtorWithDependencyAndMissing
    {
        public CtorWithDependencyAndMissing(Dependency dependency, Missing missing)
        {
        }
    }

    private class CountingAutowiringParameter : AutowiringParameter
    {
        public int Calls
        {
            get; private set;
        }

        public override bool CanSupplyValue(ParameterInfo pi, IComponentContext context, [NotNullWhen(returnValue: true)] out Func<object?>? valueProvider)
        {
            Calls++;
            return base.CanSupplyValue(pi, context, out valueProvider);
        }
    }

    // Breaks the CanSupplyValue contract, which binding has always tolerated until the constructor is invoked.
    private class NullValueProviderParameter : Parameter
    {
        public override bool CanSupplyValue(ParameterInfo pi, IComponentContext context, [NotNullWhen(returnValue: true)] out Func<object?>? valueProvider)
        {
            valueProvider = null!;
            return true;
        }
    }

    [Fact]
    public void Bind_AutowiredArguments()
    {
        var resolved = 0;
        var builder = new ContainerBuilder();
        builder.Register(c =>
        {
            resolved++;
            return new Dependency();
        });
        var container = builder.Build();
        var parameters = new Parameter[] { new AutowiringParameter() };

        var cannotBind = typeof(CtorWithDependencyAndMissing).GetTypeInfo().DeclaredConstructors.Single();
        Assert.False(new ConstructorBinder(cannotBind).Bind(parameters, container).CanInstantiate);
        Assert.Equal(0, resolved);

        var canBind = typeof(CtorWithDependency).GetTypeInfo().DeclaredConstructors.Single();
        var bound = new ConstructorBinder(canBind).Bind(parameters, container);
        Assert.Equal(0, resolved);

        bound.Instantiate();
        Assert.Equal(1, resolved);
    }

    [Fact]
    public void Bind_AutowiringParameterSubclass()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<Dependency>();
        var container = builder.Build();
        var parameter = new CountingAutowiringParameter();
        var ci = typeof(CtorWithDependency).GetTypeInfo().DeclaredConstructors.Single();

        var instance = (CtorWithDependency)new ConstructorBinder(ci).Bind(new Parameter[] { parameter }, container).Instantiate();

        Assert.Equal(1, parameter.Calls);
        Assert.NotNull(instance.Dependency);
    }

    [Fact]
    public void Bind_EnumForIntParameter()
    {
        var ci = typeof(CtorWithInt).GetTypeInfo().DeclaredConstructors.Single();
        var cpb = new ConstructorBinder(ci).Bind(new[] { new PositionalParameter(0, Foo.B), }, new ContainerBuilder().Build());
        var instance = (CtorWithInt)cpb.Instantiate();

        Assert.Equal(1, instance.Value);
    }

    [Fact]
    public void Bind_InParameter() // added for issue 1126
    {
        var constructorInfo = typeof(ServiceWithInParameter).GetTypeInfo().DeclaredConstructors.Single();
        var constructorBinder = new ConstructorBinder(constructorInfo);
        var boundConstructor = constructorBinder.Bind(new[] { new PositionalParameter(0, 111) }, new ContainerBuilder().Build());
        Assert.False(boundConstructor.CanInstantiate);
        Assert.Throws<InvalidOperationException>(() => boundConstructor.Instantiate());
    }

    [Fact]
    public void Bind_NonPublicConstructor()
    {
        var ci = typeof(CtorPrivate).GetTypeInfo().DeclaredConstructors.Single();
        var cpb = new ConstructorBinder(ci).Bind(new[] { new PositionalParameter(0, 7) }, new ContainerBuilder().Build());
        var instance = (CtorPrivate)cpb.Instantiate();

        Assert.Equal(7, instance.Value);
    }

    [Fact]
    public void Bind_NullForPrimitiveParameter()
    {
        var ci = typeof(CtorWithInt).GetTypeInfo().DeclaredConstructors.Single();
        var cpb = new ConstructorBinder(ci).Bind(new[] { new PositionalParameter(0, null) }, new ContainerBuilder().Build());
        var instance = (CtorWithInt)cpb.Instantiate();

        Assert.Equal(0, instance.Value);
    }

    [Fact]
    public void Bind_NullForStructParameter()
    {
        var ci = typeof(CtorWithPoint).GetTypeInfo().DeclaredConstructors.Single();
        var cpb = new ConstructorBinder(ci).Bind(new[] { new PositionalParameter(0, null) }, new ContainerBuilder().Build());
        var instance = (CtorWithPoint)cpb.Instantiate();

        Assert.Equal(0, instance.Value.X);
    }

    [Fact]
    public void Bind_NullValueProvider()
    {
        var ci = typeof(CtorWithInt).GetTypeInfo().DeclaredConstructors.Single();

        var bound = new ConstructorBinder(ci).Bind(new Parameter[] { new NullValueProviderParameter() }, new ContainerBuilder().Build());

        Assert.True(bound.CanInstantiate);
        Assert.Throws<NullReferenceException>(() => bound.Instantiate());
    }

    [Fact]
    public void Bind_ParametersAsList()
    {
        var ci = typeof(CtorWithInt).GetTypeInfo().DeclaredConstructors.Single();
        var parameters = new List<Parameter> { new PositionalParameter(0, 42) };
        var cpb = new ConstructorBinder(ci).Bind(parameters, new ContainerBuilder().Build());
        var instance = (CtorWithInt)cpb.Instantiate();

        Assert.Equal(42, instance.Value);
    }

    [Fact]
    public void Bind_PrimitiveParameterConversion()
    {
        var ci = typeof(CtorWithDoubleParam).GetTypeInfo().DeclaredConstructors.Single();
        var cpb = new ConstructorBinder(ci).Bind(new[] { new PositionalParameter(0, 1), }, new ContainerBuilder().Build());
        var instance = (CtorWithDoubleParam)cpb.Instantiate();

        Assert.Equal(1d, instance.Value);
    }

    [Fact]
    public void Bind_StringForIntParameter()
    {
        var ci = typeof(CtorWithInt).GetTypeInfo().DeclaredConstructors.Single();
        var cpb = new ConstructorBinder(ci).Bind(new[] { new PositionalParameter(0, "5") }, new ContainerBuilder().Build());
        var instance = (CtorWithInt)cpb.Instantiate();

        Assert.Equal(5, instance.Value);
    }

#if NET
    // Constructors the compiled expression rejects must still fail when the binder is created, not on first resolve.
    [Fact]
    public void Ctor_AbstractType()
    {
        var ci = typeof(AbstractWithCtor).GetTypeInfo().DeclaredConstructors.Single();

        Assert.Throws<InvalidOperationException>(() => new ConstructorBinder(ci));
    }

    // Issue #1558: where dynamic code is supported, the invoker is emitted into Autofac's module, so it is compiled on
    // its first call rather than while the container builds. Until then the binder holds a wrapper, so check the cache.
    [Fact]
    public void Ctor_DynamicCodeSupported()
    {
        // Held so the weakly held shared set can't be collected and replaced before the lookup.
        var cacheSet = ReflectionCacheSet.Shared;
        var ci = typeof(CtorWithInt).GetTypeInfo().DeclaredConstructors.Single();
        _ = new ConstructorBinder(ci);

        var invoker = cacheSet.Internal.ConstructorBinderFactory[ci];

        Assert.Equal(RuntimeFeature.IsDynamicCodeSupported, invoker.Method.Module == typeof(ConstructorBinder).Module);
    }

    [Fact]
    public void Ctor_OpenGenericType()
    {
        var ci = typeof(OpenGeneric<>).GetTypeInfo().DeclaredConstructors.Single();

        Assert.Throws<ArgumentException>(() => new ConstructorBinder(ci));
    }

    [Fact]
    public void Ctor_StaticConstructor()
    {
        var ci = typeof(StaticCtor).TypeInitializer;
        Assert.NotNull(ci);

        Assert.Throws<ArgumentException>(() => new ConstructorBinder(ci));
    }

    [Fact]
    public void Ctor_ValueType()
    {
        var ci = typeof(Point).GetTypeInfo().DeclaredConstructors.Single();

        Assert.Throws<ArgumentException>(() => new ConstructorBinder(ci));
    }
#endif

    [Fact]
    public void ForBindSuccess_NullFactory()
    {
        var binder = new ConstructorBinder(typeof(CtorWithInt).GetTypeInfo().DeclaredConstructors.Single());

        var ex = Assert.Throws<ArgumentNullException>(() => BoundConstructor.ForBindSuccess(binder, null!, null!));

        Assert.Equal("factory", ex.ParamName);
    }

    [Fact]
    public void ForBindSuccess_NullValueRetrievers()
    {
        var binder = new ConstructorBinder(typeof(CtorWithInt).GetTypeInfo().DeclaredConstructors.Single());

        Assert.Throws<ArgumentNullException>(() => BoundConstructor.ForBindSuccess(binder, args => new CtorWithInt((int)args[0]!), null!));
    }

    [Fact]
    public void ForBindSuccess_ValueRetrievers()
    {
        var binder = new ConstructorBinder(typeof(CtorWithInt).GetTypeInfo().DeclaredConstructors.Single());
        var bound = BoundConstructor.ForBindSuccess(binder, args => new CtorWithInt((int)args[0]!), new Func<object?>[] { () => 42 });

        var instance = (CtorWithInt)bound.Instantiate();

        Assert.Equal(42, instance.Value);
    }

    [Fact]
    public void Instantiate_ConstructorThrows()
    {
        var ci = typeof(ThrowsInCtor).GetTypeInfo().DeclaredConstructors.Single();
        var cpb = new ConstructorBinder(ci).Bind(Enumerable.Empty<Parameter>(), new ContainerBuilder().Build());
        var dx = Assert.Throws<DependencyResolutionException>(() =>
            cpb.Instantiate());

        Assert.Contains(nameof(ThrowsInCtor), dx.Message, StringComparison.Ordinal);
        Assert.NotNull(dx.InnerException);
        Assert.Equal(ThrowsInCtor.Message, dx.InnerException.Message);
    }

#if NET
    // Issue #1558: the first call replaces the emitted delegate, in the binder and in the cache, with one created once
    // the method was compiled.
    [Fact]
    public void Instantiate_ReplacesEmittedInvoker()
    {
        // Held so the weakly held shared set can't be collected and replaced between lookups.
        var cacheSet = ReflectionCacheSet.Shared;
        var ci = typeof(InstantiatedOnce).GetTypeInfo().DeclaredConstructors.Single();
        var binder = new ConstructorBinder(ci);
        var binderInvoker = binder.GetConstructorInvoker();
        var cachedInvoker = cacheSet.Internal.ConstructorBinderFactory[ci];

        binder.Bind(Array.Empty<Parameter>(), new ContainerBuilder().Build()).Instantiate();

        Assert.Equal(RuntimeFeature.IsDynamicCodeSupported, !ReferenceEquals(binderInvoker, binder.GetConstructorInvoker()));
        Assert.Equal(RuntimeFeature.IsDynamicCodeSupported, !ReferenceEquals(cachedInvoker, cacheSet.Internal.ConstructorBinderFactory[ci]));
    }
#endif
}
