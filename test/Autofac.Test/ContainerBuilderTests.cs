// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Test;

public class ContainerBuilderTests
{
    [Fact]
    public void Build_CalledTwice()
    {
        var target = new ContainerBuilder();
        target.Build();
        Assert.Throws<InvalidOperationException>(() => target.Build());
    }

    [Fact]
    public void Ctor_Default()
    {
        var builder = new ContainerBuilder();
        Assert.NotNull(builder.Properties);
    }

    [Fact]
    public void RegisterBuildCallback_NullCallback()
    {
        var builder = new ContainerBuilder();
        var exception = Assert.Throws<ArgumentNullException>(() => builder.RegisterBuildCallback(null!));
        Assert.Equal("buildCallback", exception.ParamName);
    }

    [Fact]
    public void RegisterBuildCallback_ValidCallback()
    {
        var builder = new ContainerBuilder();
        Assert.Same(builder, builder.RegisterBuildCallback(c => { }));
    }
}
