// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Specification.Test.Core.Lifetime;

public class ConcurrencyTestsFromLifetimeScopeResolutionTests
{
    private interface IDecoratedService
    {
    }

    private sealed class DecoratedServiceImplementation : IDecoratedService
    {
    }

    private sealed class DecoratedServiceDecorator : IDecoratedService
    {
        public DecoratedServiceDecorator(IDecoratedService decorated)
        {
            Decorated = decorated;
        }

        public IDecoratedService Decorated
        {
            get;
        }
    }

    [Fact]
    public async Task ConcurrentResolveOfDecoratedSharedInstanceCreatesOneInstance()
    {
        // #1508: the qualified store is created on first use under _synchRoot, so threads racing to create it must
        // still share one instance.
        const int ThreadCount = 8;
        var created = 0;
        var builder = new ContainerBuilder();
        builder.Register(_ =>
        {
            Interlocked.Increment(ref created);
            return new DecoratedServiceImplementation();
        }).As<IDecoratedService>().InstancePerLifetimeScope();
        builder.RegisterDecorator<DecoratedServiceDecorator, IDecoratedService>();
        using var container = builder.Build();

        for (var iteration = 0; iteration < 200; iteration++)
        {
            created = 0;
            using var scope = container.BeginLifetimeScope();
            using var barrier = new Barrier(ThreadCount);

            // Each resolve blocks on the barrier, so each gets its own thread rather than waiting for the thread pool,
            // whose minimum is the processor count, to add threads.
            var resolves = Enumerable.Range(0, ThreadCount).Select(_ => Task.Factory.StartNew(
                () =>
                {
                    barrier.SignalAndWait();
                    return scope.Resolve<IDecoratedService>();
                },
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default)).ToArray();

            var results = await Task.WhenAll(resolves);

            Assert.Equal(1, created);
            Assert.IsType<DecoratedServiceDecorator>(results[0]);
            Assert.All(results, result => Assert.Same(results[0], result));
        }
    }
}
