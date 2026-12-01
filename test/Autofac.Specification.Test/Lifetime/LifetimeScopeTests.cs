// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core.Lifetime;

namespace Autofac.Specification.Test.Lifetime;

public class LifetimeScopeTests
{
    [Fact]
    public void LocalRegistration_BindToAncestorTag()
    {
        // #1460: Reproduces the exact memory-leak scenario from the issue.
        // A child scope is created with a local registration whose matching-scope
        // tag refers to an ancestor (the outer scope). Each BeginLifetimeScope call
        // would hoist a fresh instance into the ancestor indefinitely, so we now
        // throw InvalidOperationException at scope-creation time instead.
        var builder = new ContainerBuilder();
        var container = builder.Build();

        using var outer = container.BeginLifetimeScope("outer");

        Assert.Throws<InvalidOperationException>(() =>
            outer.BeginLifetimeScope("inner", b =>
                b.RegisterType<object>().InstancePerMatchingLifetimeScope("outer")));
    }

    [Fact]
    public void LocalRegistration_BindToRootContainerTag()
    {
        // #1460: The container's root tag is also a strict ancestor; binding to it from a
        // scope-local registration should likewise be rejected.
        var builder = new ContainerBuilder();
        var container = builder.Build();

        Assert.Throws<InvalidOperationException>(() =>
            container.BeginLifetimeScope("child", b =>
                b.RegisterType<object>().InstancePerMatchingLifetimeScope(LifetimeScope.RootTag)));
    }

    [Fact]
    public void LocalRegistration_BindToMultipleTagsIncludingAncestor()
    {
        // #1460: When multiple tags are supplied to InstancePerMatchingLifetimeScope and at
        // least one of them refers to an ancestor, it must still throw.
        var builder = new ContainerBuilder();
        var container = builder.Build();

        using var outer = container.BeginLifetimeScope("outer");

        Assert.Throws<InvalidOperationException>(() =>
            outer.BeginLifetimeScope("inner", b =>
                b.RegisterType<object>().InstancePerMatchingLifetimeScope("inner", "outer")));
    }
}
