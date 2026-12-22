// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Specification.Test.Util;

namespace Autofac.Specification.Test.Disposal;

public class AsyncDisposeProvidedInstanceTests
{
    [Fact]
    public async Task ResolvedProvidedInstancesAreDisposedOnceWithLifetimeScope()
    {
        // Issue 383: Disposing a container should only dispose a provided instance one time.
        var builder = new ContainerBuilder();
        var count = 0;
        await using var disposable = new AsyncOnlyDisposeTracker();
        disposable.Disposing += (sender, e) => count++;
        builder.RegisterInstance(disposable);
        var container = builder.Build();
        container.Resolve<AsyncOnlyDisposeTracker>();

        await container.DisposeAsync();

        Assert.Equal(1, count);
    }

    [Fact]
    public async Task ResolvedProvidedInstancesAreDisposedOnceWithNestedLifetimeScope()
    {
        // Issue 383: Disposing a container should only dispose a provided instance one time.
        var builder = new ContainerBuilder();
        var count = 0;
        await using var disposable = new AsyncOnlyDisposeTracker();
        disposable.Disposing += (sender, e) => count++;
        var container = builder.Build();
        var scope = container.BeginLifetimeScope(b => b.RegisterInstance(disposable));
        scope.Resolve<AsyncOnlyDisposeTracker>();

        await scope.DisposeAsync();
        Assert.Equal(1, count);

        await container.DisposeAsync();
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task ResolvedProvidedInstancesAreDisposedWithLifetimeScope()
    {
        var builder = new ContainerBuilder();
        await using var disposable = new AsyncOnlyDisposeTracker();
        builder.RegisterInstance(disposable);
        var container = builder.Build();
        container.Resolve<AsyncOnlyDisposeTracker>();

        await container.DisposeAsync();

        Assert.True(disposable.IsAsyncDisposed);
    }

    [Fact]
    public async Task ResolvedProvidedInstancesAreDisposedWithNestedLifetimeScope()
    {
        var builder = new ContainerBuilder();
        await using var disposable = new AsyncOnlyDisposeTracker();
        var container = builder.Build();
        var scope = container.BeginLifetimeScope(b => b.RegisterInstance(disposable));
        scope.Resolve<AsyncOnlyDisposeTracker>();

        await scope.DisposeAsync();

        Assert.True(disposable.IsAsyncDisposed);
    }

    [Fact]
    public async Task ResolvedProvidedInstancesNotOwnedByLifetimeScopeAreNeverDisposed()
    {
        var builder = new ContainerBuilder();
        await using var disposable = new AsyncOnlyDisposeTracker();
        builder.RegisterInstance(disposable).ExternallyOwned();
        var container = builder.Build();
        container.Resolve<AsyncOnlyDisposeTracker>();

        await container.DisposeAsync();

        Assert.False(disposable.IsAsyncDisposed);
    }

    [Fact]
    public async Task ResolvedProvidedInstancesNotOwnedByNestedLifetimeScopeAreNeverDisposed()
    {
        var builder = new ContainerBuilder();
        await using var disposable = new AsyncOnlyDisposeTracker();
        var container = builder.Build();
        var scope = container.BeginLifetimeScope(b => b.RegisterInstance(disposable).ExternallyOwned());
        scope.Resolve<AsyncOnlyDisposeTracker>();

        await scope.DisposeAsync();
        Assert.False(disposable.IsAsyncDisposed);

        await container.DisposeAsync();
        Assert.False(disposable.IsAsyncDisposed);
    }

    [Fact]
    public async Task UnresolvedProvidedAsyncDisposableInstanceIsDisposedAsynchronously()
    {
        var builder = new ContainerBuilder();
        await using var disposable = new AsyncOnlyDisposeTracker(completeAsync: true);
        var container = builder.Build();
        var scope = container.BeginLifetimeScope(b => b.RegisterInstance(disposable));

        await scope.DisposeAsync();
        Assert.True(disposable.IsAsyncDisposed);
    }

    [Fact]
    public async Task UnresolvedProvidedInstancesAreDisposedOnceWithLifetimeScope()
    {
        var builder = new ContainerBuilder();
        var count = 0;
        await using var disposable = new AsyncOnlyDisposeTracker();
        disposable.Disposing += (sender, e) => count++;
        builder.RegisterInstance(disposable);
        var container = builder.Build();

        await container.DisposeAsync();

        Assert.Equal(1, count);
    }

    [Fact]
    public async Task UnresolvedProvidedInstancesAreDisposedOnceWithNestedLifetimeScope()
    {
        var builder = new ContainerBuilder();
        var count = 0;
        await using var disposable = new AsyncOnlyDisposeTracker();
        disposable.Disposing += (sender, e) => count++;
        var container = builder.Build();
        var scope = container.BeginLifetimeScope(b => b.RegisterInstance(disposable));

        await scope.DisposeAsync();
        Assert.Equal(1, count);

        await container.DisposeAsync();
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task UnresolvedProvidedInstancesAreDisposedWithLifetimeScope()
    {
        var builder = new ContainerBuilder();
        await using var disposable = new AsyncOnlyDisposeTracker();
        builder.RegisterInstance(disposable);
        var container = builder.Build();

        await container.DisposeAsync();

        Assert.True(disposable.IsAsyncDisposed);
    }

    [Fact]
    public async Task UnresolvedProvidedInstancesAreDisposedWithNestedLifetimeScope()
    {
        var builder = new ContainerBuilder();
        await using var disposable = new AsyncOnlyDisposeTracker();
        var container = builder.Build();
        var scope = container.BeginLifetimeScope(b => b.RegisterInstance(disposable));

        await scope.DisposeAsync();

        Assert.True(disposable.IsAsyncDisposed);
    }

    [Fact]
    public async Task UnresolvedProvidedInstancesNotOwnedByLifetimeScopeAreNeverDisposed()
    {
        var builder = new ContainerBuilder();
        await using var disposable = new AsyncOnlyDisposeTracker();
        builder.RegisterInstance(disposable).ExternallyOwned();
        var container = builder.Build();

        await container.DisposeAsync();

        Assert.False(disposable.IsAsyncDisposed);
    }

    [Fact]
    public async Task UnresolvedProvidedInstancesNotOwnedByNestedLifetimeScopeAreNeverDisposed()
    {
        var builder = new ContainerBuilder();
        await using var disposable = new AsyncOnlyDisposeTracker();
        var container = builder.Build();
        var scope = container.BeginLifetimeScope(b => b.RegisterInstance(disposable).ExternallyOwned());

        await scope.DisposeAsync();
        Assert.False(disposable.IsAsyncDisposed);

        await container.DisposeAsync();
        Assert.False(disposable.IsAsyncDisposed);
    }
}
