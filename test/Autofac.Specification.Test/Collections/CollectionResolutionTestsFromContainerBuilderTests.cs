// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;

namespace Autofac.Specification.Test.Collections;

public class CollectionResolutionTestsFromContainerBuilderTests
{
    [Fact]
    public void DefaultModulesCanBeExcluded()
    {
        var builder = new ContainerBuilder();
        var container = builder.Build(ContainerBuildOptions.ExcludeDefaultModules);
        Assert.False(container.IsRegistered<IEnumerable<object>>());
    }
}
