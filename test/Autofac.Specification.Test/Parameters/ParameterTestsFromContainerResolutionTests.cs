// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Specification.Test.Scenarios.Parameterization;

namespace Autofac.Specification.Test.Parameters;

public class ParameterTestsFromContainerResolutionTests
{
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
}
