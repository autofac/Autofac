// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Test.Core;

public class ParameterExtensionsTests
{
    [Fact]
    public void KeyedServiceKey_Found()
    {
        var result = new Parameter[] { new KeyedServiceKeyParameter("expected") }
            .KeyedServiceKey<string>();

        Assert.Equal("expected", result);
    }

    [Fact]
    public void KeyedServiceKey_NotFound()
    {
        Assert.Throws<InvalidOperationException>(
            () => Array.Empty<Parameter>().KeyedServiceKey<string>());
    }

    [Fact]
    public void Named_NullName()
    {
        var parameters = Array.Empty<Parameter>();
        Assert.Throws<ArgumentNullException>(() => parameters.Named<string>(null!));
    }

    [Fact]
    public void Named_NullParameters()
    {
        IEnumerable<Parameter> parameters = null!;
        Assert.Throws<ArgumentNullException>(() => parameters.Named<string>("value"));
    }

    [Fact]
    public void Positional_NullParameters()
    {
        IEnumerable<Parameter> parameters = null!;
        Assert.Throws<ArgumentNullException>(() => parameters.Positional<string>(2));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(-100)]
    public void Positional_PositionOutOfRange(int position)
    {
        var parameters = Array.Empty<Parameter>();
        Assert.Throws<ArgumentOutOfRangeException>(() => parameters.Positional<string>(position));
    }

    [Fact]
    public void TryGetKeyedServiceKey_Found()
    {
        var parameters = new Parameter[] { new KeyedServiceKeyParameter("expected") };

        var result = parameters.TryGetKeyedServiceKey(out string value);

        Assert.True(result);
        Assert.Equal("expected", value);
    }

    [Fact]
    public void TryGetKeyedServiceKey_NotFound()
    {
        var parameters = Array.Empty<Parameter>();

        var result = parameters.TryGetKeyedServiceKey(out string value);

        Assert.False(result);
        Assert.Null(value);
    }

    [Fact]
    public void TypedAs_NullParameters()
    {
        IEnumerable<Parameter> parameters = null!;
        Assert.Throws<ArgumentNullException>(() => parameters.TypedAs<int>());
    }
}
