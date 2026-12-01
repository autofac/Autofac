// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Specification.Test.CircularDependencies;

public class CircularDependencyDetectorTests
{
    [Fact]
    public void CircularDependencyMessageDescribesCycle()
    {
        var builder = new ContainerBuilder();
        builder.Register(c => c.Resolve<object>());

        var target = builder.Build();
        var de = Assert.Throws<DependencyResolutionException>(() => target.Resolve<object>());
        Assert.Contains("λ:System.Object -> λ:System.Object", de.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("λ:System.Object -> λ:System.Object -> λ:System.Object", de.Message, StringComparison.Ordinal);
    }
}
