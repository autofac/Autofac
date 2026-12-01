// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Specification.Test.Util;

namespace Autofac.Specification.Test.Core.Lifetime;

public class LifetimeScopeResolutionTests
{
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
}
