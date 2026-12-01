// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Specification.Test.Util;

namespace Autofac.Specification.Test.Disposal;

public class DisposalTestsFromContainerResolutionTests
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
}
