// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Test;

public class ContainerBuilderTests
{
    [Fact]
    public void RegisterBuildCallbackReturnsBuilderInstance()
    {
        var builder = new ContainerBuilder();
        Assert.Same(builder, builder.RegisterBuildCallback(c => { }));
    }

    [Fact]
    public void RegisterBuildCallbackThrowsWhenProvidedNullCallback()
    {
        var builder = new ContainerBuilder();
        var exception = Assert.Throws<ArgumentNullException>(() => builder.RegisterBuildCallback(null!));
        Assert.Equal("buildCallback", exception.ParamName);
    }
}
