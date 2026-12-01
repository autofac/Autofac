// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Features.Decorators;

namespace Autofac.Test.Features.Decorators;

public class DecoratorServiceTests
{
    [Fact]
    public void Ctor_NullServiceType()
    {
        var exception = Assert.Throws<ArgumentNullException>(() => new DecoratorService(null!));
        Assert.Equal("serviceType", exception.ParamName);
    }

    [Fact]
    public void Condition_NotProvided()
    {
        var service = new DecoratorService(typeof(string));

        var context = DecoratorContext.Create(Factory.CreateEmptyContext(), typeof(string), typeof(string), "A");

        Assert.True(service.Condition(context));
    }

    [Fact]
    public void Equals_SameServiceType()
    {
        var service1 = new DecoratorService(typeof(string));
        var service2 = new DecoratorService(typeof(string));

        Assert.Equal(service1, service2);
    }

    [Fact]
    public void GetHashCode_SameServiceType()
    {
        var service1 = new DecoratorService(typeof(string));
        var service2 = new DecoratorService(typeof(string));

        Assert.Equal(service1.GetHashCode(), service2.GetHashCode());
    }

    [Fact]
    public void Equals_DifferentConditions()
    {
        var service1 = new DecoratorService(typeof(string), ctx => (string)ctx.CurrentInstance == "A");
        var service2 = new DecoratorService(typeof(string), ctx => (string)ctx.CurrentInstance == "B");

        Assert.Equal(service1, service2);
    }
}
