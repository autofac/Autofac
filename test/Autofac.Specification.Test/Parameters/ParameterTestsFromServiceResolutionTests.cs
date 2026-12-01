// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Specification.Test.Scenarios.Parameterization;

namespace Autofac.Specification.Test.Parameters;

public class ParameterTestsFromServiceResolutionTests
{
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
