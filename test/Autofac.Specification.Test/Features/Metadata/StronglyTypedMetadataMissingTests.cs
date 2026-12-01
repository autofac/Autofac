// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Features.Metadata;
using Autofac.Specification.Test.Features.Metadata.TestTypes;

namespace Autofac.Specification.Test.Features.Metadata;

public class StronglyTypedMetadataMissingTests
{
    private readonly IContainer _container;

    public StronglyTypedMetadataMissingTests()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<object>();
        _container = builder.Build();
    }

    [Fact]
    public void ResolvingStronglyTypedMetadataWithDefaultValueProvidesDefault()
    {
        var m = _container.Resolve<Meta<object, MyMetaWithDefault>>();
        Assert.Equal(42, m.Metadata.TheInt);
    }
}
