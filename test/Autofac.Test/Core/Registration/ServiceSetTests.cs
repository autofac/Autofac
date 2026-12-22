// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Registration;

namespace Autofac.Test.Core.Registration;

public sealed class ServiceSetTests
{
    [Fact]
    public void Equals_BoxedSameServices()
    {
        object other = Set(typeof(string), typeof(object));

        Assert.True(Set(typeof(string), typeof(object)).Equals(other));
    }

    [Fact]
    public void Equals_DifferentCount()
    {
        Assert.False(Set(typeof(string)).Equals(Set(typeof(string), typeof(object))));
    }

    [Fact]
    public void Equals_DifferentOrder()
    {
        Assert.False(Set(typeof(string), typeof(object)).Equals(Set(typeof(object), typeof(string))));
    }

    [Fact]
    public void Equals_ObjectOfAnotherType()
    {
        Assert.False(Set(typeof(string)).Equals(new TypedService(typeof(string))));
    }

    [Fact]
    public void Equals_SameServices()
    {
        var first = Set(typeof(string), typeof(object));
        var second = Set(typeof(string), typeof(object));

        Assert.True(first.Equals(second));
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
    }

    private static ServiceSet Set(params Type[] types)
        => new(Array.ConvertAll(types, static type => (Service)new TypedService(type)));
}
