// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Reflection;
using Autofac.Util.Cache;

namespace Autofac.Test.Util.Cache;

public class ReflectionCacheTupleDictionaryTests
{
    [Fact]
    public void Clear_AllContents()
    {
        var cacheDict = new ReflectionCacheTupleDictionary<Type, bool>();

        cacheDict[(typeof(string), typeof(ContainerBuilder))] = false;

        cacheDict.Clear();

        Assert.Empty(cacheDict);
    }

    [Fact]
    public void Clear_MethodInfoKey()
    {
        var cacheDict = new ReflectionCacheTupleDictionary<MethodInfo, bool>();

        cacheDict[(typeof(string).GetMethod("IsNullOrEmpty")!, typeof(int).GetMethod("GetHashCode")!)] = false;

        cacheDict.Clear((member, assemblies) =>
        {
            var a = Assert.Single(assemblies);
            Assert.Equal(typeof(string).Assembly, a);

            return true;
        });

        Assert.Empty(cacheDict);
    }

    [Fact]
    public void Clear_PredicateMatchesBothTupleItems()
    {
        var cacheDict = new ReflectionCacheTupleDictionary<Type, bool>();

        cacheDict[(typeof(string), typeof(int))] = false;

        cacheDict.Clear((member, assembly) =>
        {
            return member == typeof(int) || member == typeof(string);
        });

        Assert.Empty(cacheDict);
    }

    [Fact]
    public void Clear_PredicateMatchesOneTupleItem()
    {
        var cacheDict = new ReflectionCacheTupleDictionary<Type, bool>();

        cacheDict[(typeof(string), typeof(ContainerBuilder))] = false;

        cacheDict.Clear((member, assembly) =>
        {
            return member == typeof(string);
        });

        Assert.Empty(cacheDict);
    }

    [Fact]
    public void Clear_TypeKey()
    {
        var cacheDict = new ReflectionCacheTupleDictionary<Type, bool>();

        cacheDict[(typeof(string), typeof(int))] = false;

        cacheDict.Clear((member, assemblies) =>
        {
            var a = Assert.Single(assemblies);
            Assert.Equal(typeof(string).Assembly, a);

            return true;
        });

        Assert.Empty(cacheDict);
    }
}
