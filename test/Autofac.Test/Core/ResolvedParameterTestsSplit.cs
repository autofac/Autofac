// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Reflection;
using Autofac.Core;

namespace Autofac.Test.Core;

public class ResolvedParameterTestsSplit
{
    private static ParameterInfo GetCharParameter()
    {
        return typeof(string)
            .GetConstructor(new[] { typeof(char), typeof(int) })!
            .GetParameters()[0];
    }

    [Fact]
    public void AResolvedParameterForAKeyedServiceMatchesParametersOfTheServiceTypeWhenTheKeyedServiceIsAvailable()
    {
        var k = new object();
        var builder = new ContainerBuilder();
        builder.RegisterInstance((object)'a').Keyed<char>(k);
        var container = builder.Build();
        var rp = ResolvedParameter.ForKeyed<char>(k);
        var cp = GetCharParameter();
        Assert.True(rp.CanSupplyValue(cp, container, out _));
    }

    [Fact]
    public void AResolvedParameterForAKeyedServiceDoesNotMatchParametersOfTheServiceTypeWhenTheKeyedServiceIsUnavailable()
    {
        var rp = ResolvedParameter.ForKeyed<char>(new object());
        var cp = GetCharParameter();
        var canSupply = rp.CanSupplyValue(cp, new ContainerBuilder().Build(), out _);
        Assert.False(canSupply);
    }
}
