// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Globalization;
using Autofac.Core;
using Autofac.Features.Metadata;
using Autofac.Test.Features.Metadata.TestTypes;

namespace Autofac.Test.Features.LazyDependencies;

public class LazyWithMetadataRegistrationSourceTests
{
    [Fact]
    public void ResolvingWithInvalidMetadataConstructorThrowsException()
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
                () => container.Resolve<Lazy<object, MyMetaWithInvalidConstructor>>());

            Assert.Equal(message, exception.Message);
        }
    }
}
