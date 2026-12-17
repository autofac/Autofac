// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Collections.Concurrent;
using Autofac.Core;
using Autofac.Features.ResolveAnything;

namespace Autofac.Specification.Test.Concurrency;

public sealed class ConcurrencyTests
{
    [Fact]
    public void ChildScopeRecoversFromParentRegistrationSeenBeforeItsPipelineIsBuilt()
    {
        // Issue #1500: a multi-service component is visible under its other services before its
        // pipeline is built. A child scope that takes it over in that window must not keep failing
        // once the parent has finished.
        Thread? childThread = null;
        ILifetimeScope? scope = null;

        var builder = new ContainerBuilder();
        builder
            .RegisterGeneric(typeof(BothServices<>))
            .As(typeof(IFirstService<>))
            .As(typeof(ISecondService<>));

        // Raised after the component is published and before its pipeline is built. Child scopes
        // inherit the handler, so only the first call, made by the container, starts the race.
        builder.ComponentRegistryBuilder.Registered += (sender, e) =>
        {
            if (childThread is not null || e.ComponentRegistration.Activator.LimitType != typeof(BothServices<int>))
            {
                return;
            }

            // Resolving this early fails, which is the part of issue #1500 that is still open.
            childThread = new Thread(() => Record.Exception(() => scope!.Resolve<IEnumerable<ISecondService<int>>>()));
            childThread.Start();
            childThread.Join(TimeSpan.FromSeconds(2));
        };

        using var container = builder.Build();
        scope = container.BeginLifetimeScope(b => b.RegisterInstance(new object()));

        container.Resolve<IFirstService<int>>();
        childThread!.Join();

        Assert.Single(scope.Resolve<IEnumerable<ISecondService<int>>>());
        Assert.NotNull(scope.Resolve<ISecondService<int>>());
    }

    [Fact]
    public async Task ConcurrentFirstResolveOfBothServicesDoesNotDeadlock()
    {
        // Issue #1465: two threads resolving two services of one component each hold the service
        // info monitor the other would need, so holding an implementation must never block on the
        // other service's info, and must never rebuild a queue another thread is enumerating.
        // Losing this race can still fail the resolve - see issue #1500 - so only completion is
        // asserted here.
        for (var i = 0; i < 50; i++)
        {
            var builder = new ContainerBuilder();
            builder
                .RegisterGeneric(typeof(BothServices<>))
                .As(typeof(IFirstService<>))
                .As(typeof(ISecondService<>));

            using var container = builder.Build();

            var first = Task.Run(() => ResolveIgnoringLostRace(() => container.Resolve<IFirstService<int>>()));
            var second = Task.Run(() => ResolveIgnoringLostRace(() => container.Resolve<ISecondService<int>>()));
            var completion = Task.WhenAll(first, second);

            Assert.Same(completion, await Task.WhenAny(completion, Task.Delay(TimeSpan.FromSeconds(30))));
            await completion;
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

    [Fact]
    public async Task ConcurrentResolvesFromDifferentContainersDoNotThrow()
    {
        var task1 = Task.Factory.StartNew(ResolveObjectInstanceLoop, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        var task2 = Task.Factory.StartNew(ResolveObjectInstanceLoop, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        await Task.WhenAll(task1, task2);
        Assert.Equal(TaskStatus.RanToCompletion, task1.Status);
        Assert.Equal(TaskStatus.RanToCompletion, task2.Status);
    }

    [Fact]
    public void ConcurrentResolvesOfNonSharedInstancesFromDifferentLifetimesDoNotBlock()
    {
        using var evt = new ManualResetEvent(false);

        var builder = new ContainerBuilder();
        builder.Register((c, p) =>
        {
            if (p.TypedAs<bool>())
            {
                evt.WaitOne();
            }

            return new object();
        });

        var container = builder.Build();
        var unblocked = 0;
        var blockedScope = container.BeginLifetimeScope();
        var blockedThread = new Thread(() =>
        {
            blockedScope.Resolve<object>(TypedParameter.From(true));
            Interlocked.Increment(ref unblocked);
        });
        blockedThread.Start();
        Thread.Sleep(500);

        container.Resolve<object>(TypedParameter.From(false));
        container.BeginLifetimeScope().Resolve<object>(TypedParameter.From(false));

        Interlocked.MemoryBarrier();
        Assert.Equal(0, unblocked);
        evt.Set();
        blockedThread.Join();
    }

    [Fact]
    public void NoLockWhenResolvingExistingSingleInstance()
    {
        var builder = new ContainerBuilder();
        var containerProvider = default(Func<IContainer>);
        builder.Register(c => default(int)).SingleInstance();
        builder.Register(c =>
        {
            using (var resetEvent = new ManualResetEventSlim())
            {
                ThreadPool.QueueUserWorkItem(state =>
                {
                    containerProvider!().Resolve<int>();
                    resetEvent.Set();
                });
                resetEvent.Wait(1250);
            }

            return new object();
        });

        var container = builder.Build();
        containerProvider = () => container;
        _ = container.Resolve<int>();
        var objResult = container.Resolve<object>();
        Assert.NotNull(objResult);
    }

    [Fact]
    public async Task ResolveWhileScopeIsDisposingThrowsOnlyObjectDisposedException()
    {
        for (var i = 0; i < 100; i++)
        {
            await ResolveWhileTheScopeIsDisposing_ObjectDisposedExceptionThrownOnly();
        }

        // Assert that the loop completed successfully without throwing unexpected exceptions
        Assert.True(true);
    }

    private static void ResolveObjectInstanceLoop()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<object>();
        var container = builder.Build();

        for (var index = 0; index < 100; index++)
        {
            container.Resolve<object>();
        }
    }

    private static async Task ResolveWhileTheScopeIsDisposing_ObjectDisposedExceptionThrownOnly()
    {
        var cb = new ContainerBuilder();
        var container = cb.Build();

        var scope = container.BeginLifetimeScope(builder => builder.RegisterType<A>());

        var t = Task.Run(
            () =>
            {
                try
                {
                    while (true)
                    {
                        scope.Resolve<A>();
                    }
                }
                catch (ObjectDisposedException)
                {
                    // Expected exception - testing concurrent disposal behavior.
                }
            });
        await Task.Delay(5);

        scope.Dispose();

        await t;
    }

    private sealed class A
    {
    }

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
    public void SeveralThreadsResolvingUnregisteredTypeDoNotThrow()
    {
        for (var i = 0; i < 20_000; i++)
        {
            var builder = new ContainerBuilder();
            builder.RegisterSource(new AnyConcreteTypeNotAlreadyRegisteredSource());
            var container = builder.Build();
            A? result1 = null;
            A? result2 = null;
            Parallel.Invoke(
                () => result1 = container.Resolve<A>(),
                () => result2 = container.Resolve<A>());
            Assert.NotNull(result1);
            Assert.NotNull(result2);
        }
    }

    private interface IFirstService<T>
    {
    }

    private interface ISecondService<T>
    {
    }

    private class BothServices<T> : IFirstService<T>, ISecondService<T>
    {
    }

    [Fact]
    public void TwoThreadsInitializingSharedInstanceViaChildLifetimeActivateItOnce()
    {
        var activationCount = 0;
        var results = new ConcurrentBag<object>();
        var exceptions = new ConcurrentBag<Exception>();

        var builder = new ContainerBuilder();
        builder.Register(c =>
        {
            Interlocked.Increment(ref activationCount);
            Thread.Sleep(500);
            return new object();
        })
            .SingleInstance();

        var container = builder.Build();

        void Work()
        {
            try
            {
                var o = container.BeginLifetimeScope().Resolve<object>();
                results.Add(o);
            }
            catch (Exception ex)
            {
                exceptions.Add(ex);
            }
        }

        var t1 = new Thread(Work);
        var t2 = new Thread(Work);
        t1.Start();
        t2.Start();
        t1.Join();
        t2.Join();

        Assert.Equal(1, activationCount);
        Assert.Empty(exceptions);
        Assert.Single(results.Distinct());
    }

    private static void ResolveIgnoringLostRace(Func<object> resolve)
    {
        try
        {
            resolve();
        }
        catch (DependencyResolutionException)
        {
            // Issue #1500: the two threads can each query the source, which fails the resolve. A
            // deadlock would instead hang, which is what the caller's timeout catches.
        }
    }
}
