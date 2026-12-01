// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Specification.Test.Features;

public class RegistrationExtensionsAutoActivateTests
{
    private sealed class MyComponent2
    {
    }

    [Fact]
    public void AutoActivate_InvalidLifetimeConflictsWithAutoStart()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<MyComponent2>().InstancePerMatchingLifetimeScope("foo").AutoActivate();
        Assert.Throws<DependencyResolutionException>(() => builder.Build());
    }
}
