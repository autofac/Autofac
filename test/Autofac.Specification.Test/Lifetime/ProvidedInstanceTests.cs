// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Specification.Test.Util;

namespace Autofac.Specification.Test.Lifetime;

public class ProvidedInstanceTests
{
    [Fact]
    public void ResolvedProvidedInstancesAreDisposedWithLifetimeScope()
    {
        var builder = new ContainerBuilder();
        using var disposable = new DisposeTracker();
        builder.RegisterInstance(disposable);
        var container = builder.Build();
        container.Resolve<DisposeTracker>();

        container.Dispose();

        Assert.True(disposable.IsDisposed);
    }

    [Fact]
    public void ResolvedProvidedInstancesAreDisposedOnceWithLifetimeScope()
    {
        // Issue 383: Disposing a container should only dispose a provided instance one time.
        var builder = new ContainerBuilder();
        var count = 0;
        using var disposable = new DisposeTracker();
        disposable.Disposing += (sender, e) => count++;
        builder.RegisterInstance(disposable);
        var container = builder.Build();
        container.Resolve<DisposeTracker>();

        container.Dispose();

        Assert.Equal(1, count);
    }

    [Fact]
    public void ResolvedProvidedInstancesAreDisposedWithNestedLifetimeScope()
    {
        var builder = new ContainerBuilder();
        using var disposable = new DisposeTracker();
        var container = builder.Build();
        var scope = container.BeginLifetimeScope(b => b.RegisterInstance(disposable));
        scope.Resolve<DisposeTracker>();

        scope.Dispose();

        Assert.True(disposable.IsDisposed);
    }

    [Fact]
    public void ResolvedProvidedInstancesAreDisposedOnceWithNestedLifetimeScope()
    {
        // Issue 383: Disposing a container should only dispose a provided instance one time.
        var builder = new ContainerBuilder();
        var count = 0;
        using var disposable = new DisposeTracker();
        disposable.Disposing += (sender, e) => count++;
        var container = builder.Build();
        var scope = container.BeginLifetimeScope(b => b.RegisterInstance(disposable));
        scope.Resolve<DisposeTracker>();

        scope.Dispose();
        Assert.Equal(1, count);

        container.Dispose();
        Assert.Equal(1, count);
    }

    [Fact]
    public void ResolvedProvidedInstancesNotOwnedByLifetimeScopeAreNeverDisposed()
    {
        var builder = new ContainerBuilder();
        using var disposable = new DisposeTracker();
        builder.RegisterInstance(disposable).ExternallyOwned();
        var container = builder.Build();
        container.Resolve<DisposeTracker>();

        container.Dispose();

        Assert.False(disposable.IsDisposed);
    }

    [Fact]
    public void ResolvedProvidedInstancesNotOwnedByNestedLifetimeScopeAreNeverDisposed()
    {
        var builder = new ContainerBuilder();
        using var disposable = new DisposeTracker();
        var container = builder.Build();
        var scope = container.BeginLifetimeScope(b => b.RegisterInstance(disposable).ExternallyOwned());
        scope.Resolve<DisposeTracker>();

        scope.Dispose();
        Assert.False(disposable.IsDisposed);

        container.Dispose();
        Assert.False(disposable.IsDisposed);
    }

    [Fact]
    public void UnresolvedProvidedInstancesAreDisposedWithLifetimeScope()
    {
        var builder = new ContainerBuilder();
        using var disposable = new DisposeTracker();
        builder.RegisterInstance(disposable);
        var container = builder.Build();

        container.Dispose();

        Assert.True(disposable.IsDisposed);
    }

    [Fact]
    public void UnresolvedProvidedInstancesAreDisposedOnceWithLifetimeScope()
    {
        var builder = new ContainerBuilder();
        var count = 0;
        using var disposable = new DisposeTracker();
        disposable.Disposing += (sender, e) => count++;
        builder.RegisterInstance(disposable);
        var container = builder.Build();

        container.Dispose();

        Assert.Equal(1, count);
    }

    [Fact]
    public void UnresolvedProvidedInstancesAreDisposedWithNestedLifetimeScope()
    {
        var builder = new ContainerBuilder();
        using var disposable = new DisposeTracker();
        var container = builder.Build();
        var scope = container.BeginLifetimeScope(b => b.RegisterInstance(disposable));

        scope.Dispose();

        Assert.True(disposable.IsDisposed);
    }

    [Fact]
    public void UnresolvedProvidedInstancesAreDisposedOnceWithNestedLifetimeScope()
    {
        var builder = new ContainerBuilder();
        var count = 0;
        using var disposable = new DisposeTracker();
        disposable.Disposing += (sender, e) => count++;
        var container = builder.Build();
        var scope = container.BeginLifetimeScope(b => b.RegisterInstance(disposable));

        scope.Dispose();
        Assert.Equal(1, count);

        container.Dispose();
        Assert.Equal(1, count);
    }

    [Fact]
    public void UnresolvedProvidedInstancesNotOwnedByLifetimeScopeAreNeverDisposed()
    {
        var builder = new ContainerBuilder();
        using var disposable = new DisposeTracker();
        builder.RegisterInstance(disposable).ExternallyOwned();
        var container = builder.Build();

        container.Dispose();

        Assert.False(disposable.IsDisposed);
    }

    [Fact]
    public void UnresolvedProvidedInstancesNotOwnedByNestedLifetimeScopeAreNeverDisposed()
    {
        var builder = new ContainerBuilder();
        using var disposable = new DisposeTracker();
        var container = builder.Build();
        var scope = container.BeginLifetimeScope(b => b.RegisterInstance(disposable).ExternallyOwned());

        scope.Dispose();
        Assert.False(disposable.IsDisposed);

        container.Dispose();
        Assert.False(disposable.IsDisposed);
    }
}
