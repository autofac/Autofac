// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Specification.Test.Util;

namespace Autofac.Specification.Test.Disposal;

public class DisposalTests
{
    [Fact]
    public async Task AsyncContainerDisposeTriggersAsyncServiceDispose()
    {
        var builder = new ContainerBuilder();
        builder.Register(c => new AsyncDisposeTracker()).SingleInstance();

        AsyncDisposeTracker tracker;

        await using (var container = builder.Build())
        {
            tracker = container.Resolve<AsyncDisposeTracker>();

            Assert.False(tracker.IsSyncDisposed);
            Assert.False(tracker.IsAsyncDisposed);
        }

        Assert.False(tracker.IsSyncDisposed);
        Assert.True(tracker.IsAsyncDisposed);
    }

    [Fact]
    public async Task AsyncDisposeLifetimeScopeDisposesRegistrationsAsync()
    {
        var cb = new ContainerBuilder();

        cb.RegisterType<DisposeTracker>().InstancePerLifetimeScope().AsSelf();
        cb.RegisterType<AsyncDisposeTracker>().InstancePerLifetimeScope().AsSelf();
        cb.RegisterType<AsyncOnlyDisposeTracker>().InstancePerLifetimeScope().AsSelf();

        var container = cb.Build();

        DisposeTracker tracker;
        AsyncDisposeTracker asyncTracker;
        AsyncOnlyDisposeTracker asyncOnlyTracker;

        await using (var scope = container.BeginLifetimeScope())
        {
            tracker = scope.Resolve<DisposeTracker>();
            asyncTracker = scope.Resolve<AsyncDisposeTracker>();
            asyncOnlyTracker = scope.Resolve<AsyncOnlyDisposeTracker>();

            Assert.False(tracker.IsDisposed);
            Assert.False(asyncTracker.IsSyncDisposed);
            Assert.False(asyncTracker.IsAsyncDisposed);
            Assert.False(asyncOnlyTracker.IsAsyncDisposed);
        }

        Assert.True(tracker.IsDisposed);
        Assert.True(asyncTracker.IsAsyncDisposed);
        Assert.True(asyncOnlyTracker.IsAsyncDisposed);
        Assert.False(asyncTracker.IsSyncDisposed);
    }

    [Fact]
    public void ComponentsAreDisposedEvenIfCurrentScopeEndingThrowsException()
    {
        var rootScope = new ContainerBuilder().Build();

        var nestedScope = rootScope.BeginLifetimeScope(cb => cb.RegisterType<DisposeTracker>().SingleInstance());

        nestedScope.CurrentScopeEnding += (sender, args) => throw new DivideByZeroException();

        var dt = nestedScope.Resolve<DisposeTracker>();

        try
        {
            nestedScope.Dispose();
        }
        catch (DivideByZeroException)
        {
            // Expected exception - testing disposal behavior when component throws.
        }

        Assert.True(dt.IsDisposed);
    }

    [Fact]
    public void ComponentsResolvedFromContainerAreDisposedInReverseDependencyOrder()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<A>().SingleInstance();
        builder.RegisterType<B>().SingleInstance();
        var container = builder.Build();

        var a = container.Resolve<A>();
        var b = container.Resolve<B>();

        var disposeOrder = new Queue<object>();

        a.Disposing += (s, e) => disposeOrder.Enqueue(a);
        b.Disposing += (s, e) => disposeOrder.Enqueue(b);

        container.Dispose();

        // B1 depends on A1, therefore B1 should be disposed first
        Assert.Equal(2, disposeOrder.Count);
        Assert.Same(b, disposeOrder.Dequeue());
        Assert.Same(a, disposeOrder.Dequeue());
    }

    [Fact]
    public void ComponentsResolvedFromContainerInReverseOrderAreDisposedInReverseDependencyOrder()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<A>().SingleInstance();
        builder.RegisterType<B>().SingleInstance();
        var container = builder.Build();

        var b = container.Resolve<B>();
        var a = container.Resolve<A>();

        var disposeOrder = new Queue<object>();
        a.Disposing += (s, e) => disposeOrder.Enqueue(a);
        b.Disposing += (s, e) => disposeOrder.Enqueue(b);

        container.Dispose();

        // B1 depends on A1, therefore B1 should be disposed first
        Assert.Equal(2, disposeOrder.Count);
        Assert.Same(b, disposeOrder.Dequeue());
        Assert.Same(a, disposeOrder.Dequeue());
    }

    [Fact]
    public void DisposalOfContainerPreventsResolveInLifetimeScope()
    {
        var containerBuilder = new ContainerBuilder();
        containerBuilder.Register(c => 1);

        var container = containerBuilder.Build();

        var scope = container.BeginLifetimeScope();

        container.Dispose();

        Assert.Throws<ObjectDisposedException>(() =>
        {
            scope.Resolve<int>();
        });
    }

    [Fact]
    public void DisposalOfContainerPreventsResolveInNestedScope()
    {
        var containerBuilder = new ContainerBuilder();
        containerBuilder.Register(c => 1);

        var container = containerBuilder.Build();

        var outerScope = container.BeginLifetimeScope();
        var innerScope = outerScope.BeginLifetimeScope();

        container.Dispose();

        Assert.Throws<ObjectDisposedException>(() =>
        {
            innerScope.Resolve<int>();
        });
    }

    [Fact]
    public void DisposalOfParentScopePreventsResolveInNestedScope()
    {
        var containerBuilder = new ContainerBuilder();
        containerBuilder.Register(c => 1);

        var container = containerBuilder.Build();

        var outerScope = container.BeginLifetimeScope();
        var innerScope = outerScope.BeginLifetimeScope();

        outerScope.Dispose();

        Assert.Throws<ObjectDisposedException>(() =>
        {
            innerScope.Resolve<int>();
        });
    }

    [Fact]
    public void DisposeLifetimeScopeDisposesRegistrationsThatAreAsyncAndSyncDispose()
    {
        var cb = new ContainerBuilder();

        cb.RegisterType<DisposeTracker>().InstancePerLifetimeScope().AsSelf();
        cb.RegisterType<AsyncDisposeTracker>().InstancePerLifetimeScope().AsSelf();

        var container = cb.Build();

        DisposeTracker tracker;
        AsyncDisposeTracker asyncTracker;

        using (var scope = container.BeginLifetimeScope())
        {
            tracker = scope.Resolve<DisposeTracker>();
            asyncTracker = scope.Resolve<AsyncDisposeTracker>();

            Assert.False(tracker.IsDisposed);
            Assert.False(asyncTracker.IsSyncDisposed);
            Assert.False(asyncTracker.IsAsyncDisposed);
        }

        Assert.True(tracker.IsDisposed);
        Assert.False(asyncTracker.IsAsyncDisposed);
        Assert.True(asyncTracker.IsSyncDisposed);
    }

    private class A : DisposeTracker
    {
    }

    private class B : DisposeTracker
    {
        public B(A a)
        {
            A = a;
        }

        public A A
        {
            get; private set;
        }
    }

    // Issue #960
    [Fact]
    public void DisposingInnerLayerOfTwoExternalRegistrationLayersLeavesOuterLayer()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<DisposeTracker>().InstancePerLifetimeScope();

        // Root has the main registration.
        var root = builder.Build();
        var rootInstance = root.Resolve<DisposeTracker>();

        // Middle has ExternalRegistration pointing upwards.
        var middle = root.BeginLifetimeScope(cb => cb.Register(_ => new object()));
        var middleInstance = middle.Resolve<DisposeTracker>();

        // Child has ExternalRegistration pointing upwards.
        var child = middle.BeginLifetimeScope(cb => cb.Register(_ => new object()));
        var childInstance = child.Resolve<DisposeTracker>();

        Assert.NotSame(rootInstance, middleInstance);
        Assert.NotSame(middleInstance, childInstance);
        Assert.NotSame(rootInstance, childInstance);

        // This should only dispose the registration in child, not the one in middle or root.
        child.Dispose();
        Assert.True(childInstance.IsDisposed);
        Assert.False(middleInstance.IsDisposed);
        Assert.False(rootInstance.IsDisposed);

        // We check by trying to use the registration in middle.
        // If too much got disposed, this will throw ObjectDisposedException.
        Assert.Same(middleInstance, middle.Resolve<DisposeTracker>());
        Assert.Same(rootInstance, root.Resolve<DisposeTracker>());

        // Middle and child should now be disposed.
        middle.Dispose();
        Assert.True(childInstance.IsDisposed);
        Assert.True(middleInstance.IsDisposed);
        Assert.False(rootInstance.IsDisposed);

        // Now all should be disposed.
        root.Dispose();
        Assert.True(childInstance.IsDisposed);
        Assert.True(middleInstance.IsDisposed);
        Assert.True(rootInstance.IsDisposed);
    }

    [Fact]
    public void InstancesRegisteredInParentScopeButResolvedInChildAreDisposedWithChild()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<DisposeTracker>();
        var parent = builder.Build();
        var child = parent.BeginLifetimeScope(b => { });
        var dt = child.Resolve<DisposeTracker>();
        child.Dispose();
        Assert.True(dt.IsDisposed);
    }

    [Fact]
    public void ResolvingFromAnEndedLifetimeProducesObjectDisposedException()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<object>();
        var container = builder.Build();
        var lifetime = container.BeginLifetimeScope();
        lifetime.Dispose();
        Assert.Throws<ObjectDisposedException>(() => lifetime.Resolve<object>());
    }

    [Fact]
    public void RootInstancesNotDisposedOnContainerDisposal()
    {
        var cb = new ContainerBuilder();
        cb.RegisterType<A>().ExternallyOwned();
        var c = cb.Build();
        var a1 = c.Resolve<A>();
        var a2 = c.Resolve<A>();
        c.Dispose();

        Assert.False(a1.IsDisposed);
        Assert.False(a2.IsDisposed);
    }
}
