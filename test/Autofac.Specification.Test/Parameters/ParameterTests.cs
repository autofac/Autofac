// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Specification.Test.Scenarios.Parameterization;

namespace Autofac.Specification.Test.Parameters;

public class ParameterTests
{
    [Fact]
    public void NamedParametersProvided()
    {
        var cb = new ContainerBuilder();
        cb.RegisterType<WithParam>()
            .WithParameter(new NamedParameter("i", 5))
            .WithParameter(new NamedParameter("j", 10));

        var c = cb.Build();
        var result = c.Resolve<WithParam>();

        Assert.NotNull(result);
        Assert.Equal(15, result.Value);
    }

    private class WithParam
    {
        public WithParam(int i, int j)
        {
            Value = i + j;
        }

        public int Value
        {
            get; private set;
        }
    }

    [Fact]
    public void ResolveWithParametersPassesParametersToConstructor()
    {
        var cb = new ContainerBuilder();
        cb.RegisterType<Parameterized>();
        var container = cb.Build();
        var aVal = "Hello";
        var bVal = 42;
        var result = container.Resolve<Parameterized>(
            new NamedParameter("a", aVal),
            new NamedParameter("b", bVal));
        Assert.NotNull(result);
        Assert.Equal(aVal, result.A);
        Assert.Equal(bVal, result.B);
    }

    [Fact]
    public void ResolveWithParametersPassesParametersToDelegate()
    {
        var cb = new ContainerBuilder();
        cb.Register((c, p) => new Parameterized(p.Named<string>("a"), p.Named<int>("b")));
        var container = cb.Build();
        var aVal = "Hello";
        var bVal = 42;
        var result = container.Resolve<Parameterized>(
            new NamedParameter("a", aVal),
            new NamedParameter("b", bVal));
        Assert.NotNull(result);
        Assert.Equal(aVal, result.A);
        Assert.Equal(bVal, result.B);
    }

    [Fact]
    public void PredicateAndValueParametersArePassedToComponent()
    {
        const string A = "Hello";
        const int B = 42;
        var builder = new ContainerBuilder();

        builder.RegisterType<Parameterized>()
            .WithParameter(
                (pi, c) => pi.Name == "a",
                (pi, c) => A)
            .WithParameter(
                (pi, c) => pi.Name == "b",
                (pi, c) => B);

        var container = builder.Build();
        var result = container.Resolve<Parameterized>();

        Assert.Equal(A, result.A);
        Assert.Equal(B, result.B);
    }
}
