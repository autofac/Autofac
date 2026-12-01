// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Specification.Test.LifetimeScopes;

public class LifetimeScopeTestsFromLifetimeScopeTagTests
{
    public enum Tag
    {
        None,
        Outer,
        Middle,
        Inner,
    }

    [Fact]
    public void InnerRegistrationNotAccessibleToOuter()
    {
        var builder = new ContainerBuilder();

        builder.Register(c => "")
            .InstancePerMatchingLifetimeScope(Tag.Middle);

        var outer = builder.Build();

        Assert.True(outer.IsRegistered<string>());
        Assert.Throws<DependencyResolutionException>(() => outer.Resolve<string>());
    }
}
