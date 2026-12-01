// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Globalization;
using Autofac.Core;
using Autofac.Features.Metadata;
using Autofac.Test.Features.Metadata.TestTypes;

namespace Autofac.Test.Features.Metadata;

public class MetadataViewProviderTests
{
    [Fact]
    public void MetadataViewFactoryIsCompiledOncePerMetadataType()
    {
        var factories = ReflectionCacheSet.Shared.Internal.MetadataViewFactories;

        MetadataViewProvider.GetMetadataViewProvider<MyMeta>();
        var factory = factories[typeof(MyMeta)].Factory;
        MetadataViewProvider.GetMetadataViewProvider<MyMeta>();
        MetadataViewProvider.GetMetadataViewProvider<MyMetaWithDefault>();

        Assert.Same(factory, factories[typeof(MyMeta)].Factory);
        Assert.NotSame(factory, factories[typeof(MyMetaWithDefault)].Factory);
    }

    [Fact]
    public void MetadataViewFactoryCacheIsClearedByReflectionCacheSetClear()
    {
        // Uses a fresh ReflectionCacheSet instance to avoid mutating process-global shared state.
        var set = new ReflectionCacheSet();
        var cache = set.Internal.MetadataViewFactories;
        cache[typeof(MyMeta)] = default;

        set.Clear();

        Assert.Empty(cache);
    }

    [Fact]
    public void MetadataViewFactoryCacheIsClearedByReflectionCacheSetPredicateClear()
    {
        // Uses a fresh ReflectionCacheSet instance to avoid mutating process-global shared state.
        var set = new ReflectionCacheSet();
        var cache = set.Internal.MetadataViewFactories;
        cache[typeof(MyMeta)] = default;
        cache[typeof(MyMetaWithDefault)] = default;

        set.Clear((member, _) => member == typeof(MyMeta));

        Assert.False(cache.ContainsKey(typeof(MyMeta)));
        Assert.True(cache.ContainsKey(typeof(MyMetaWithDefault)));
    }

    [Fact]
    public void ResolvingStronglyTypedMetadataWithInvalidConstructorThrowsException()
    {
        var typeName = typeof(MyMetaWithInvalidConstructor).Name;
        var message = string.Format(CultureInfo.InvariantCulture, MetadataViewProviderResources.InvalidViewImplementation, typeName);

        // A second container throws the same exception, so a failed view factory isn't cached.
        for (var i = 0; i < 2; i++)
        {
            var builder = new ContainerBuilder();
            builder.RegisterType<object>();
            using var container = builder.Build();

            var exception = Assert.Throws<DependencyResolutionException>(
                () => container.Resolve<Meta<object, MyMetaWithInvalidConstructor>>());

            Assert.Equal(message, exception.Message);
        }
    }
}
