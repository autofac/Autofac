// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Specification.Test.Registration;

public class LambdaRegistrationTests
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
    public void RegisterDelegateExposesReturnTypeAsImplementationType()
    {
        var cb = new ContainerBuilder();
        cb.Register(c => "Hello").As<object>();
        var container = cb.Build();
        Assert.True(container.ComponentRegistry.TryGetRegistration(
            new TypedService(typeof(object)), out var cr));
        Assert.Equal(typeof(string), cr.Activator.LimitType);
    }

    [Fact]
    public void RegisterLambdaAsImplementedInterfaces()
    {
        var builder = new ContainerBuilder();
        builder.Register(c => new A()).AsImplementedInterfaces();
        var context = builder.Build();

        var resultA = context.Resolve<IA>();
        var resultB = context.Resolve<IB>();
        Assert.NotNull(resultA);
        Assert.NotNull(resultB);
    }

    private class MyDep1
    {
    }

    private class MyDep2
    {
    }

    private class MyDep3
    {
    }

    private class MyDep4
    {
    }

    private class MyDep5
    {
    }

    private class MyDep6
    {
    }

    private class MyDep7
    {
    }

    private class MyDep8
    {
    }

    private class MyDep9
    {
    }

    private class MyDep10
    {
    }

    private class MyComponent
    {
        public MyComponent(MyDep1 d1)
        {
        }

        public MyComponent(MyDep1 d1, MyDep2 d2)
        {
        }

        public MyComponent(MyDep1 d1, MyDep2 d2, MyDep3 d3)
        {
        }

        public MyComponent(MyDep1 d1, MyDep2 d2, MyDep3 d3, MyDep4 d4)
        {
        }

        public MyComponent(MyDep1 d1, MyDep2 d2, MyDep3 d3, MyDep4 d4, MyDep5 d5)
        {
        }

        public MyComponent(MyDep1 d1, MyDep2 d2, MyDep3 d3, MyDep4 d4, MyDep5 d5, MyDep6 d6)
        {
        }

        public MyComponent(MyDep1 d1, MyDep2 d2, MyDep3 d3, MyDep4 d4, MyDep5 d5, MyDep6 d6, MyDep7 d7)
        {
        }

        public MyComponent(MyDep1 d1, MyDep2 d2, MyDep3 d3, MyDep4 d4, MyDep5 d5, MyDep6 d6, MyDep7 d7, MyDep8 d8)
        {
        }

        public MyComponent(MyDep1 d1, MyDep2 d2, MyDep3 d3, MyDep4 d4, MyDep5 d5, MyDep6 d6, MyDep7 d7, MyDep8 d8, MyDep9 d9)
        {
        }

        public MyComponent(MyDep1 d1, MyDep2 d2, MyDep3 d3, MyDep4 d4, MyDep5 d5, MyDep6 d6, MyDep7 d7, MyDep8 d8, MyDep9 d9, MyDep10 d10)
        {
        }
    }

    private class MyComponentWithParams
    {
        public MyComponentWithParams(MyDep1 dep1, string arg1, string arg2)
        {
            Arg1 = arg1;
            Arg2 = arg2;
        }

        public string Arg1
        {
            get;
        }

        public string Arg2
        {
            get;
        }
    }

    private static readonly Type[] _allDeps = new[]
    {
        typeof(MyDep1),
        typeof(MyDep2),
        typeof(MyDep3),
        typeof(MyDep4),
        typeof(MyDep5),
        typeof(MyDep6),
        typeof(MyDep7),
        typeof(MyDep8),
        typeof(MyDep9),
        typeof(MyDep10),
    };

    private ContainerBuilder GetBuilderWithDeps()
    {
        var builder = new ContainerBuilder();

        builder.RegisterTypes(_allDeps);

        return builder;
    }

    [Fact]
    public void RegisterLambdaWith10Dependencies()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((
            MyDep1 dep1,
            MyDep2 dep2,
            MyDep3 dep3,
            MyDep4 dep4,
            MyDep5 dep5,
            MyDep6 dep6,
            MyDep7 dep7,
            MyDep8 dep8,
            MyDep9 dep9,
            MyDep10 dep10) => new MyComponent(dep1, dep2, dep3, dep4, dep5, dep6, dep7, dep8, dep9, dep10));

        var context = builder.Build();

        var result = context.Resolve<MyComponent>();
        Assert.NotNull(result);
    }

    [Fact]
    public void RegisterLambdaWith10DependenciesAndContext()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((
            IComponentContext c,
            MyDep1 dep1,
            MyDep2 dep2,
            MyDep3 dep3,
            MyDep4 dep4,
            MyDep5 dep5,
            MyDep6 dep6,
            MyDep7 dep7,
            MyDep8 dep8,
            MyDep9 dep9,
            MyDep10 dep10) => new MyComponent(dep1, dep2, dep3, dep4, dep5, dep6, dep7, dep8, dep9, dep10));

        var context = builder.Build();

        var result = context.Resolve<MyComponent>();
        Assert.NotNull(result);
    }

    [Fact]
    public void RegisterLambdaWith1Dependency()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((MyDep1 dep1) => new MyComponent(dep1));

        var context = builder.Build();

        var result = context.Resolve<MyComponent>();
        Assert.NotNull(result);
    }

    [Fact]
    public void RegisterLambdaWith1DependencyAndContext()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((IComponentContext c, MyDep1 dep1) => new MyComponent(dep1));

        var context = builder.Build();

        var result = context.Resolve<MyComponent>();
        Assert.NotNull(result);
    }

    [Fact]
    public void RegisterLambdaWith2Dependencies()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((MyDep1 dep1, MyDep2 dep2) => new MyComponent(dep1, dep2));

        var context = builder.Build();

        var result = context.Resolve<MyComponent>();
        Assert.NotNull(result);
    }

    [Fact]
    public void RegisterLambdaWith2DependenciesAndContext()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((IComponentContext c, MyDep1 dep1, MyDep2 dep2) => new MyComponent(dep1, dep2));

        var context = builder.Build();

        var result = context.Resolve<MyComponent>();
        Assert.NotNull(result);
    }

    [Fact]
    public void RegisterLambdaWith3Dependencies()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((MyDep1 dep1, MyDep2 dep2, MyDep3 dep3) => new MyComponent(dep1, dep2, dep3));

        var context = builder.Build();

        var result = context.Resolve<MyComponent>();
        Assert.NotNull(result);
    }

    [Fact]
    public void RegisterLambdaWith3DependenciesAndContext()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((IComponentContext c, MyDep1 dep1, MyDep2 dep2, MyDep3 dep3) => new MyComponent(dep1, dep2, dep3));

        var context = builder.Build();

        var result = context.Resolve<MyComponent>();
        Assert.NotNull(result);
    }

    [Fact]
    public void RegisterLambdaWith4Dependencies()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((
            MyDep1 dep1,
            MyDep2 dep2,
            MyDep3 dep3,
            MyDep4 dep4) => new MyComponent(dep1, dep2, dep3, dep4));

        var context = builder.Build();

        var result = context.Resolve<MyComponent>();
        Assert.NotNull(result);
    }

    [Fact]
    public void RegisterLambdaWith4DependenciesAndContext()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((
            IComponentContext c,
            MyDep1 dep1,
            MyDep2 dep2,
            MyDep3 dep3,
            MyDep4 dep4) => new MyComponent(dep1, dep2, dep3, dep4));

        var context = builder.Build();

        var result = context.Resolve<MyComponent>();
        Assert.NotNull(result);
    }

    [Fact]
    public void RegisterLambdaWith5Dependencies()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((
            MyDep1 dep1,
            MyDep2 dep2,
            MyDep3 dep3,
            MyDep4 dep4,
            MyDep5 dep5) => new MyComponent(dep1, dep2, dep3, dep4, dep5));

        var context = builder.Build();

        var result = context.Resolve<MyComponent>();
        Assert.NotNull(result);
    }

    [Fact]
    public void RegisterLambdaWith5DependenciesAndContext()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((
            IComponentContext c,
            MyDep1 dep1,
            MyDep2 dep2,
            MyDep3 dep3,
            MyDep4 dep4,
            MyDep5 dep5) => new MyComponent(dep1, dep2, dep3, dep4, dep5));

        var context = builder.Build();

        var result = context.Resolve<MyComponent>();
        Assert.NotNull(result);
    }

    [Fact]
    public void RegisterLambdaWith6Dependencies()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((
            MyDep1 dep1,
            MyDep2 dep2,
            MyDep3 dep3,
            MyDep4 dep4,
            MyDep5 dep5,
            MyDep6 dep6) => new MyComponent(dep1, dep2, dep3, dep4, dep5, dep6));

        var context = builder.Build();

        var result = context.Resolve<MyComponent>();
        Assert.NotNull(result);
    }

    [Fact]
    public void RegisterLambdaWith6DependenciesAndContext()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((
            IComponentContext c,
            MyDep1 dep1,
            MyDep2 dep2,
            MyDep3 dep3,
            MyDep4 dep4,
            MyDep5 dep5,
            MyDep6 dep6) => new MyComponent(dep1, dep2, dep3, dep4, dep5, dep6));

        var context = builder.Build();

        var result = context.Resolve<MyComponent>();
        Assert.NotNull(result);
    }

    [Fact]
    public void RegisterLambdaWith7Dependencies()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((
            MyDep1 dep1,
            MyDep2 dep2,
            MyDep3 dep3,
            MyDep4 dep4,
            MyDep5 dep5,
            MyDep6 dep6,
            MyDep7 dep7) => new MyComponent(dep1, dep2, dep3, dep4, dep5, dep6, dep7));

        var context = builder.Build();

        var result = context.Resolve<MyComponent>();
        Assert.NotNull(result);
    }

    [Fact]
    public void RegisterLambdaWith7DependenciesAndContext()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((
            IComponentContext c,
            MyDep1 dep1,
            MyDep2 dep2,
            MyDep3 dep3,
            MyDep4 dep4,
            MyDep5 dep5,
            MyDep6 dep6,
            MyDep7 dep7) => new MyComponent(dep1, dep2, dep3, dep4, dep5, dep6, dep7));

        var context = builder.Build();

        var result = context.Resolve<MyComponent>();
        Assert.NotNull(result);
    }

    [Fact]
    public void RegisterLambdaWith8Dependencies()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((
            MyDep1 dep1,
            MyDep2 dep2,
            MyDep3 dep3,
            MyDep4 dep4,
            MyDep5 dep5,
            MyDep6 dep6,
            MyDep7 dep7,
            MyDep8 dep8) => new MyComponent(dep1, dep2, dep3, dep4, dep5, dep6, dep7, dep8));

        var context = builder.Build();

        var result = context.Resolve<MyComponent>();
        Assert.NotNull(result);
    }

    [Fact]
    public void RegisterLambdaWith8DependenciesAndContext()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((
            IComponentContext c,
            MyDep1 dep1,
            MyDep2 dep2,
            MyDep3 dep3,
            MyDep4 dep4,
            MyDep5 dep5,
            MyDep6 dep6,
            MyDep7 dep7,
            MyDep8 dep8) => new MyComponent(dep1, dep2, dep3, dep4, dep5, dep6, dep7, dep8));

        var context = builder.Build();

        var result = context.Resolve<MyComponent>();
        Assert.NotNull(result);
    }

    [Fact]
    public void RegisterLambdaWith9Dependencies()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((
            MyDep1 dep1,
            MyDep2 dep2,
            MyDep3 dep3,
            MyDep4 dep4,
            MyDep5 dep5,
            MyDep6 dep6,
            MyDep7 dep7,
            MyDep8 dep8,
            MyDep9 dep9) => new MyComponent(dep1, dep2, dep3, dep4, dep5, dep6, dep7, dep8, dep9));

        var context = builder.Build();

        var result = context.Resolve<MyComponent>();
        Assert.NotNull(result);
    }

    [Fact]
    public void RegisterLambdaWith9DependenciesAndContext()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((
            IComponentContext c,
            MyDep1 dep1,
            MyDep2 dep2,
            MyDep3 dep3,
            MyDep4 dep4,
            MyDep5 dep5,
            MyDep6 dep6,
            MyDep7 dep7,
            MyDep8 dep8,
            MyDep9 dep9) => new MyComponent(dep1, dep2, dep3, dep4, dep5, dep6, dep7, dep8, dep9));

        var context = builder.Build();

        var result = context.Resolve<MyComponent>();
        Assert.NotNull(result);
    }

    [Fact]
    public void RegisterLambdaWithMissingParameterThrows()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((MyDep1 dep1, string arg) => new MyComponentWithParams(dep1, arg, arg));

        var container = builder.Build();

        Assert.Throws<DependencyResolutionException>(() => container.Resolve<MyComponentWithParams>());
    }

    [Fact]
    public void RegisterLambdaWithNamedParameter()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((MyDep1 dep1, string arg1, string arg2) => new MyComponentWithParams(dep1, arg1, arg2));

        var result = builder.Build().Resolve<MyComponentWithParams>(new NamedParameter("arg2", "b"), new NamedParameter("arg1", "a"));

        Assert.Equal("a", result.Arg1);
        Assert.Equal("b", result.Arg2);
    }

    [Fact]
    public void RegisterLambdaWithTypedParameter()
    {
        var builder = GetBuilderWithDeps();

        builder.Register((MyDep1 dep1, string arg) => new MyComponentWithParams(dep1, arg, arg));

        var result = builder.Build().Resolve<MyComponentWithParams>(TypedParameter.From("a"));

        Assert.Equal("a", result.Arg1);
        Assert.Equal("a", result.Arg2);
    }
}
