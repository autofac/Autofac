// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Reflection;
using Autofac.Util.Cache;

namespace Autofac.Test.Util.Cache;

public class ReflectionCacheAssemblyDictionaryTests
{
    [Fact]
    public void Clear_AllContents()
    {
        var cacheDict = new ReflectionCacheAssemblyDictionary<Assembly, bool>();

        cacheDict[typeof(string).Assembly] = false;

        cacheDict.Clear();

        Assert.Empty(cacheDict);
    }

    [Fact]
    public void Clear_PredicateMatchesSomeEntries()
    {
        var cacheDict = new ReflectionCacheAssemblyDictionary<Assembly, bool>();

        cacheDict[typeof(string).Assembly] = false;
        cacheDict[typeof(ContainerBuilder).Assembly] = false;

        cacheDict.Clear((member, assemblies) =>
        {
            Assert.Null(member);

            return assemblies.Contains(typeof(string).Assembly);
        });

        var kvp = Assert.Single(cacheDict);
        Assert.Equal(typeof(ContainerBuilder).Assembly, kvp.Key);
    }
}
