// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Lifetime;
#if NET5_0_OR_GREATER
using System.Reflection;
using System.Runtime.Loader;
using Autofac.Features.ResolveAnything;
#endif

namespace Autofac.Test.Core.Lifetime;

public class LifetimeScopeTests
{
    [Fact]
    public void CreateSharedInstance_BeyondInitialCapacity()
    {
        // #1508: the stores now have one lock and the default capacity, so they must keep every instance as they grow.
        using var container = new ContainerBuilder().Build();
        using var scope = container.BeginLifetimeScope();
        var sharingScope = (ISharingLifetimeScope)scope;
        var ids = Enumerable.Range(0, 100).Select(_ => Guid.NewGuid()).ToArray();
        var qualifyingId = Guid.NewGuid();

        foreach (var id in ids)
        {
            sharingScope.CreateSharedInstance(id, () => id);
            sharingScope.CreateSharedInstance(id, qualifyingId, () => id);
        }

        foreach (var id in ids)
        {
            Assert.True(sharingScope.TryGetSharedInstance(id, out var instance));
            Assert.Equal(id, instance);
            Assert.True(sharingScope.TryGetSharedInstance(id, qualifyingId, out var qualifiedInstance));
            Assert.Equal(id, qualifiedInstance);
        }
    }

    [Fact]
    public void CreateSharedInstance_QualifiedSelfConstructing()
    {
        // #1508: the self-constructing check relies on the nested call using the same qualified store, which is now
        // created on first use.
        using var container = new ContainerBuilder().Build();
        using var scope = container.BeginLifetimeScope();
        var sharingScope = (ISharingLifetimeScope)scope;
        var primaryId = Guid.NewGuid();
        var qualifyingId = Guid.NewGuid();

        Assert.Throws<DependencyResolutionException>(() =>
            sharingScope.CreateSharedInstance(primaryId, qualifyingId, () => sharingScope.CreateSharedInstance(primaryId, qualifyingId, () => new object())));
    }

    [Fact]
    public void CreateSharedInstance_SelfConstructing()
    {
        // #1508: the same check for the unqualified store, which now has one lock.
        using var container = new ContainerBuilder().Build();
        using var scope = container.BeginLifetimeScope();
        var sharingScope = (ISharingLifetimeScope)scope;
        var id = Guid.NewGuid();

        Assert.Throws<DependencyResolutionException>(() =>
            sharingScope.CreateSharedInstance(id, () => sharingScope.CreateSharedInstance(id, () => new object())));
    }

    [Fact]
    public void TryGetSharedInstance_QualifiedBeforeCreation()
    {
        // #1508: the qualified store is created on first use, so a lookup before then must find nothing.
        using var container = new ContainerBuilder().Build();
        using var scope = container.BeginLifetimeScope();
        var sharingScope = (ISharingLifetimeScope)scope;
        var primaryId = Guid.NewGuid();
        var qualifyingId = Guid.NewGuid();
        var instance = new object();

        // No qualified instance has been created in this scope yet.
        Assert.False(sharingScope.TryGetSharedInstance(primaryId, qualifyingId, out _));

        Assert.Same(instance, sharingScope.CreateSharedInstance(primaryId, qualifyingId, () => instance));
        Assert.Same(instance, sharingScope.CreateSharedInstance(primaryId, qualifyingId, () => new object()));

        Assert.True(sharingScope.TryGetSharedInstance(primaryId, qualifyingId, out var found));
        Assert.Same(instance, found);
        Assert.False(sharingScope.TryGetSharedInstance(primaryId, out _));
    }

    [Fact]
    public void Dispose_NestedRegistration()
    {
        var builder = new ContainerBuilder();
        var container = builder.Build();
        using var nestedRegistration = Mocks.GetComponentRegistration();
        var child = container.BeginLifetimeScope(b => b.RegisterComponent(nestedRegistration));
        child.Dispose();
        Assert.True(nestedRegistration.IsDisposed);
    }

    [Fact]
    public void Dispose_NestedRegistrationAddedLater()
    {
        var builder = new ContainerBuilder();
        var container = builder.Build();
        using var nestedRegistration = Mocks.GetComponentRegistration();
        var child = container.BeginLifetimeScope(x => x.ComponentRegistryBuilder.Register(nestedRegistration));
        child.Dispose();
        Assert.True(nestedRegistration.IsDisposed);
    }

    [Fact]
    public void ComponentRegistry_NestedScopeLimitType()
    {
        // Issue #365
        var cb = new ContainerBuilder();
        cb.RegisterType<Person>();
        var container = cb.Build();
        var service = new TypedService(typeof(Person));
        using (var unconfigured = container.BeginLifetimeScope())
        {
            Assert.True(unconfigured.ComponentRegistry.TryGetRegistration(service, out var reg), "The registration should have been found in the unconfigured scope.");
            Assert.Equal(typeof(Person), reg.Activator.LimitType);
        }

        using (var configured = container.BeginLifetimeScope(b => { }))
        {
            Assert.True(configured.ComponentRegistry.TryGetRegistration(service, out var reg), "The registration should have been found in the configured scope.");
            Assert.Equal(typeof(Person), reg.Activator.LimitType);
        }
    }

    [Fact]
    public void Resolve_CachedSharedInstanceAllocations()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<Test>().As<ITest>().SingleInstance();
        builder.RegisterType<Person>().InstancePerLifetimeScope();
        using var container = builder.Build();
        using var scope = container.BeginLifetimeScope();

        // Warm up so the instances are cached and first-run allocations happen before we measure.
        var singleton = container.Resolve<ITest>();
        var scoped = scope.Resolve<Person>();
        Assert.Same(singleton, scope.Resolve<ITest>());

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            container.Resolve<ITest>();
            scope.Resolve<ITest>();
            scope.Resolve<Person>();
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);
        Assert.Same(scoped, scope.Resolve<Person>());
    }

    [Fact]
    public void Resolve_CachedInstanceFromNestedScopeAllocations()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<Test>().As<ITest>().InstancePerMatchingLifetimeScope("request");
        using var container = builder.Build();
        using var request = container.BeginLifetimeScope("request");
        using var nested = request.BeginLifetimeScope();
        using var configured = container.BeginLifetimeScope(b => b.RegisterType<Person>().SingleInstance());
        using var configuredNested = configured.BeginLifetimeScope();

        // Warm up so the instances are cached and first-run allocations happen before we measure.
        var perRequest = request.Resolve<ITest>();
        var configuredSingleton = configured.Resolve<Person>();
        Assert.Same(perRequest, nested.Resolve<ITest>());
        Assert.Same(configuredSingleton, configuredNested.Resolve<Person>());

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++)
        {
            nested.Resolve<ITest>();
            configuredNested.Resolve<Person>();
        }

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        Assert.Equal(0, allocated);

        using var otherRequest = container.BeginLifetimeScope("request");
        using var otherNested = otherRequest.BeginLifetimeScope();
        Assert.NotSame(perRequest, otherNested.Resolve<ITest>());

        using var unmatched = container.BeginLifetimeScope();
        Assert.Throws<DependencyResolutionException>(() => unmatched.Resolve<ITest>());
    }

    private interface ITest
    {
    }

    private class Test : ITest
    {
    }

    private class Person
    {
    }

    [Fact]
    public void BeginLifetimeScope_LocalRegistrationMatchingAncestorTag()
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
    public void BeginLifetimeScope_LocalRegistrationMatchingRootTag()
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
    public void BeginLifetimeScope_LocalRegistrationMatchingMultipleTagsIncludingAncestor()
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

#if NET5_0_OR_GREATER
    [Fact]
    public void BeginLoadContextLifetimeScope_DefaultLoadContext()
    {
        var container = new ContainerBuilder().Build();

        Assert.Throws<InvalidOperationException>(() => container.BeginLoadContextLifetimeScope(AssemblyLoadContext.Default, _ => { }));
    }
#endif

    [Fact]
    public void BeginLifetimeScope_DuplicateTag()
    {
        var rootScope = new ContainerBuilder().Build();
        const string DuplicateTagName = "ABC";
        var taggedScope = rootScope.BeginLifetimeScope(DuplicateTagName);
        var differentTaggedScope = taggedScope.BeginLifetimeScope("DEF");

        Assert.Throws<InvalidOperationException>(() => differentTaggedScope.BeginLifetimeScope(DuplicateTagName));
        Assert.Throws<InvalidOperationException>(() => differentTaggedScope.BeginLifetimeScope(DuplicateTagName, builder => builder.RegisterType<object>()));
    }
}
