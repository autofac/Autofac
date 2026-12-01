// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Specification.Test.Scenarios.WithProperty;

namespace Autofac.Specification.Test.PropertyInjection;

public class PropertyInjectionTestsFromServiceResolutionTests
{
    [Fact]
    public void WithPropertyExpressionSetsProperties()
    {
        const string A = "Hello";
        const bool B = true;
        var builder = new ContainerBuilder();

        builder.RegisterType<WithProps>()
            .WithProperty(x => x.A, A)
            .WithProperty(x => x.B, B);

        var container = builder.Build();
        var result = container.Resolve<WithProps>();

        Assert.Equal(A, result.A);
        Assert.Equal(B, result.B);
    }
}
