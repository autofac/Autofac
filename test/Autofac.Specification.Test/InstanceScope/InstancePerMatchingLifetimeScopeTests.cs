// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Lifetime;

namespace Autofac.Specification.Test.InstanceScope;

public class InstancePerMatchingLifetimeScopeTests
{
    [Fact]
    public void ChildOfNamedScopeGetsSharedInstance()
    {
        var contextName = "ctx";

        var cb = new ContainerBuilder();
        cb.RegisterType<object>().InstancePerMatchingLifetimeScope(contextName);
        var container = cb.Build();

        var ctx1 = container.BeginLifetimeScope(contextName);
        var child = ctx1.BeginLifetimeScope();

        Assert.Equal(ctx1.Resolve<object>(), child.Resolve<object>());
    }

    [Fact]
    public void InstancePerRequestAdditionalLifetimeScopeTagsCanBeProvided()
    {
        var builder = new ContainerBuilder();
        const string Tag1 = "Tag1";
        const string Tag2 = "Tag2";
        builder.Register(c => new object()).InstancePerRequest(Tag1, Tag2);

        var container = builder.Build();

        var scope1 = container.BeginLifetimeScope(Tag1);
        Assert.NotNull(scope1.Resolve<object>());

        var scope2 = container.BeginLifetimeScope(Tag2);
        Assert.NotNull(scope2.Resolve<object>());

        var requestScope = container.BeginLifetimeScope(MatchingScopeLifetimeTags.RequestLifetimeScopeTag);
        Assert.NotNull(requestScope.Resolve<object>());
    }

    [Fact]
    public void InstancePerRequestResolvesOnlyInRequestLifetimeScope()
    {
        var builder = new ContainerBuilder();

        builder.RegisterType(typeof(object)).InstancePerRequest();

        var container = builder.Build();
        Assert.Throws<DependencyResolutionException>(() => container.Resolve<object>());
        Assert.Throws<DependencyResolutionException>(() => container.BeginLifetimeScope().Resolve<object>());

        var apiRequestScope = container.BeginLifetimeScope(MatchingScopeLifetimeTags.RequestLifetimeScopeTag);
        Assert.NotNull(apiRequestScope.Resolve<object>());
    }

    [Fact]
    public void LocalRegistrationMatchingDescendantTagResolvesInDescendant()
    {
        // #1460: A scope-local registration whose MatchingScopeLifetime tag will only be
        // matched by a future descendant scope must NOT throw at registration time —
        // this is the documented, intended usage pattern.
        var builder = new ContainerBuilder();
        var container = builder.Build();

        // "child" does not yet exist in the scope chain → must not throw.
        using var parent = container.BeginLifetimeScope("parent", b =>
            b.RegisterType<object>().InstancePerMatchingLifetimeScope("child"));

        // Creating a named child scope with the matching tag should work and resolve correctly.
        using var child = parent.BeginLifetimeScope("child");
        var instance = child.Resolve<object>();
        Assert.NotNull(instance);
    }

    [Fact]
    public void LocalRegistrationMatchingGrandchildTagResolvesInGrandchild()
    {
        // #1460: a descendant tag more than one level down is still a future descendant,
        // not an ancestor, so it must not throw at scope-creation time.
        var builder = new ContainerBuilder();
        var container = builder.Build();

        using var child = container.BeginLifetimeScope("child", b =>
            b.RegisterType<object>().InstancePerMatchingLifetimeScope("grandchild"));

        using var grandchild = child.BeginLifetimeScope("grandchild");
        Assert.NotNull(grandchild.Resolve<object>());
    }

    [Fact]
    public void LocalRegistrationMatchingScopeOwnTagIsSharedWithinScope()
    {
        // #1460: A scope-local registration whose MatchingScopeLifetime tag matches the
        // NEW scope's own tag is perfectly legal: the component's lifetime exactly
        // matches its reachability, so there is no leak.
        var builder = new ContainerBuilder();
        var container = builder.Build();

        // Must not throw.
        using var scope = container.BeginLifetimeScope("x", b =>
            b.RegisterType<object>().InstancePerMatchingLifetimeScope("x"));

        // The component should be resolvable within the scope.
        var instance = scope.Resolve<object>();
        Assert.NotNull(instance);

        // And it should be shared within the same scope (singleton-within-scope semantics).
        Assert.Same(instance, scope.Resolve<object>());
    }

    [Fact]
    public void MustHaveMatchingScope()
    {
        var cb = new ContainerBuilder();
        cb.RegisterType<object>().InstancePerMatchingLifetimeScope("ctx");
        var container = cb.Build();

        var ctx1 = container.BeginLifetimeScope();
        Assert.Throws<DependencyResolutionException>(() => ctx1.Resolve<object>());
    }

    [Fact]
    public void SharingWithinNamedScope()
    {
        var contextName = "ctx";

        var cb = new ContainerBuilder();
        cb.RegisterType<object>().InstancePerMatchingLifetimeScope(contextName);
        var container = cb.Build();

        var ctx1 = container.BeginLifetimeScope(contextName);
        var ctx2 = container.BeginLifetimeScope(contextName);

        Assert.Equal(ctx1.Resolve<object>(), ctx1.Resolve<object>());
        Assert.NotEqual(ctx1.Resolve<object>(), ctx2.Resolve<object>());
    }
}
