// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Test.Core;

public class TypedServiceTests
{
    [Fact]
    public void Equals_SameType()
    {
        Assert.True(new TypedService(typeof(object)).Equals(new TypedService(typeof(object))));
    }

    [Fact]
    public void Ctor_NullType()
    {
        Assert.Throws<ArgumentNullException>(() => new TypedService(null!));
    }

    [Fact]
    public void Equals_DifferentTypes()
    {
        Assert.False(new TypedService(typeof(object)).Equals(new TypedService(typeof(string))));
    }

    [Fact]
    public void Equals_OtherServiceType()
    {
        Assert.False(new TypedService(typeof(object)).Equals(new KeyedService("name", typeof(object))));
    }

    [Fact]
    public void Equals_Null()
    {
        Assert.False(new TypedService(typeof(object)).Equals(null));
    }

    [Fact]
    public void ChangeType_NewType()
    {
        var nt = typeof(string);
        var ts = new TypedService(typeof(object));
        var n = ts.ChangeType(nt);
        Assert.Equal(new TypedService(nt), n);
    }
}
