// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Reflection;

namespace Autofac.Test;

public class NamedParameterTests
{
    private class A
    {
    }

    private class B : A
    {
    }

    private class C
    {
        public C(A a)
        {
        }
    }

    [Fact]
    public void CanSupplyValue_IdenticallyNamedParameter()
    {
        var param = AParamOfCConstructor();

        var namedParam = new NamedParameter("a", new A());

        using var container = Factory.CreateEmptyContainer();
        Assert.True(namedParam.CanSupplyValue(param, container, out _));
    }

    private static ParameterInfo AParamOfCConstructor()
    {
        var param = typeof(C)
            .GetTypeInfo()
            .DeclaredConstructors
            .Single()
            .GetParameters()[0];
        return param;
    }

    [Fact]
    public void CanSupplyValue_DifferentlyNamedParameter()
    {
        var param = AParamOfCConstructor();

        var namedParam = new NamedParameter("b", new B());

        using var container = Factory.CreateEmptyContainer();
        Assert.False(namedParam.CanSupplyValue(param, container, out _));
    }
}
