// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Specification.Test.Parameters;

public class ParameterFilterTests
{
    [Fact]
    public void NamedFindsCorrectParameter()
    {
        var parameters = new Parameter[]
        {
                new TypedParameter(typeof(int), 5),
                new NamedPropertyParameter("prop", "property"),
                new NamedParameter("value", "named"),
                new PositionalParameter(2, "position"),
        };

        Assert.Equal("named", parameters.Named<string>("value"));
    }

    [Fact]
    public void NamedThrowsWhenNoParameterMatches()
    {
        var parameters = new Parameter[]
        {
                new TypedParameter(typeof(int), 5),
                new NamedPropertyParameter("prop", "property"),
                new NamedParameter("value", "named"),
                new PositionalParameter(2, "position"),
        };

        Assert.Throws<InvalidOperationException>(() => parameters.Named<string>("not-found"));
    }

    [Fact]
    public void PositionalFindsCorrectParameter()
    {
        var parameters = new Parameter[]
        {
                new TypedParameter(typeof(int), 5),
                new NamedPropertyParameter("prop", "property"),
                new NamedParameter("value", "named"),
                new PositionalParameter(2, "position"),
        };

        Assert.Equal("position", parameters.Positional<string>(2));
    }

    [Fact]
    public void PositionalThrowsWhenNoParameterMatches()
    {
        var parameters = new Parameter[]
        {
                new TypedParameter(typeof(int), 5),
                new NamedPropertyParameter("prop", "property"),
                new NamedParameter("value", "named"),
                new PositionalParameter(2, "position"),
        };

        Assert.Throws<InvalidOperationException>(() => parameters.Positional<string>(100));
    }

    [Fact]
    public void TypedAsFindsCorrectParameter()
    {
        var parameters = new Parameter[]
        {
                new TypedParameter(typeof(int), 5),
                new NamedPropertyParameter("prop", "property"),
                new NamedParameter("value", "named"),
                new PositionalParameter(2, "position"),
        };

        Assert.Equal(5, parameters.TypedAs<int>());
    }

    [Fact]
    public void TypedAsThrowsWhenNoParameterMatches()
    {
        var parameters = new Parameter[]
        {
                new TypedParameter(typeof(int), 5),
                new NamedPropertyParameter("prop", "property"),
                new NamedParameter("value", "named"),
                new PositionalParameter(2, "position"),
        };

        Assert.Throws<InvalidOperationException>(() => parameters.TypedAs<DivideByZeroException>());
    }
}
