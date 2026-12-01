// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Specification.Test;

public class ContainerBuilderTestsSplit
{
    [Fact]
    public void CtorCreatesDefaultPropertyBag()
    {
        var builder = new ContainerBuilder();
        Assert.NotNull(builder.Properties);
    }

    [Fact]
    public void OnlyAllowBuildOnce()
    {
        var target = new ContainerBuilder();
        target.Build();
        Assert.Throws<InvalidOperationException>(() => target.Build());
    }
}
