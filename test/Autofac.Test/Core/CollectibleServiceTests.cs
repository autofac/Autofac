// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Test.Core;

public class CollectibleServiceTests
{
    [Fact]
    public void InvolvesCollectibleTypes_ClosedGenericOfDefaultTypes()
    {
        Assert.False(CollectibleService.InvolvesCollectibleTypes(new TypedService(typeof(IEnumerable<string>))));
    }

    [Fact]
    public void InvolvesCollectibleTypes_KeyedService()
    {
        Assert.False(CollectibleService.InvolvesCollectibleTypes(new KeyedService("key", typeof(string))));
    }

    [Fact]
    public void InvolvesCollectibleTypes_ScopeIsolatedService()
    {
        var isolated = new ScopeIsolatedService(new TypedService(typeof(string)));

        Assert.False(CollectibleService.InvolvesCollectibleTypes(isolated));
    }

    [Fact]
    public void TypeInvolvesCollectibleTypes_ArrayAndGenericDefaultTypes()
    {
        Assert.False(CollectibleService.TypeInvolvesCollectibleTypes(typeof(string[])));
        Assert.False(CollectibleService.TypeInvolvesCollectibleTypes(typeof(Dictionary<string, int>)));
    }
}
