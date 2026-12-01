// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Specification.Test;

public class ParameterExtensionsTests
{
    [Fact]
    public void NamedRequiresName()
    {
        var parameters = Array.Empty<Parameter>();
        Assert.Throws<ArgumentNullException>(() => parameters.Named<string>(null!));
    }

    [Fact]
    public void NamedRequiresParameterEnumerable()
    {
        IEnumerable<Parameter> parameters = null!;
        Assert.Throws<ArgumentNullException>(() => parameters.Named<string>("value"));
    }

    [Fact]
    public void PositionalRequiresParameterEnumerable()
    {
        IEnumerable<Parameter> parameters = null!;
        Assert.Throws<ArgumentNullException>(() => parameters.Positional<string>(2));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-100)]
    public void PositionalRequiresPosition(int position)
    {
        var parameters = Array.Empty<Parameter>();
        Assert.Throws<ArgumentOutOfRangeException>(() => parameters.Positional<string>(position));
    }

    [Fact]
    public void TypedAsRequiresParameterEnumerable()
    {
        IEnumerable<Parameter> parameters = null!;
        Assert.Throws<ArgumentNullException>(() => parameters.TypedAs<int>());
    }
}
