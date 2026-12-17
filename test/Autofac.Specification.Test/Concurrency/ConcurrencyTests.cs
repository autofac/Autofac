// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Collections.Concurrent;
using Autofac.Builder;
using Autofac.Core;
using Autofac.Features.ResolveAnything;

namespace Autofac.Specification.Test.Concurrency;

public sealed class ConcurrencyTests
{
    // How long a test holds a thread inside the window issue #1500 describes. With the window
    // closed, the other thread waits this long for it.
    private static readonly TimeSpan _pauseTimeout = TimeSpan.FromMilliseconds(250);

    [Fact]
    public void ChildScopeResolveDuringParentFirstResolveReturnsParentComponent()
    {
        // Issue #1500, found in pull request #1538: a child scope that looked a multi-service
        // component up while its parent was still registering it failed, and kept failing.
        Thread? childThread = null;
        Exception? childError = null;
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

            childThread = new Thread(() => childError = Record.Exception(() => scope!.Resolve<ISecondService<int>>()));
            childThread.Start();
            childThread.Join(_pauseTimeout);
        };

        using var container = builder.Build();
        scope = container.BeginLifetimeScope(b => b.RegisterInstance(new object()));

        container.Resolve<IFirstService<int>>();
        childThread!.Join();

        Assert.Null(childError);
        Assert.Single(scope.Resolve<IEnumerable<ISecondService<int>>>());
    }

    [Fact]
    public async Task ConcurrentFirstResolveOfBothServicesDoesNotDeadlock()
    {
        // Issue #1465: two threads resolving two services of one component must not deadlock.
        for (var i = 0; i < 50; i++)
        {
            var builder = new ContainerBuilder();
            builder
                .RegisterGeneric(typeof(BothServices<>))
                .As(typeof(IFirstService<>))
                .As(typeof(ISecondService<>));

            using var container = builder.Build();

            var first = Task.Run(() => container.Resolve<IFirstService<int>>());
            var second = Task.Run(() => container.Resolve<ISecondService<int>>());
            var completion = Task.WhenAll(first, second);

            Assert.Same(completion, await Task.WhenAny(completion, Task.Delay(TimeSpan.FromSeconds(30))));
            await completion;
        }
    }

    [Fact]
    public async Task ConcurrentFirstResolveOfBothServicesKeepsLaterOverride()
    {
        // Issue #1500: the component must reach the second service in source order, behind the
        // later registration that overrides it, even while another thread initializes that service.
        using var pause = new PausingSource(new TypedService(typeof(ISecondService<int>)));
        var builder = new ContainerBuilder();
        builder
            .RegisterGeneric(typeof(BothServices<>))
            .As(typeof(IFirstService<>))
            .As(typeof(ISecondService<>));
        builder.RegisterGeneric(typeof(SecondOnly<>)).As(typeof(ISecondService<>));
        builder.RegisterSource(pause);
        using var container = builder.Build();

        var second = Task.Run(() => container.Resolve<ISecondService<int>>());
        Assert.True(pause.Entered.Wait(TimeSpan.FromSeconds(30)));
        var first = container.Resolve<IFirstService<int>>();
        pause.Release.Set();

        Assert.IsType<BothServices<int>>(first);
        Assert.IsType<SecondOnly<int>>(await second);
    }

    [Fact]
    public async Task ConcurrentFirstResolveOfBothServicesSharesEveryComponentFromASource()
    {
        // Issue #1500: when a source answers with several components that each expose both services,
        // a thread initializing the second service must take every one the first thread got.
        using var source = new TwoComponentSource();
        var builder = new ContainerBuilder();
        builder.RegisterSource(source);
        using var container = builder.Build();

        var second = Task.Run(() => container.Resolve<IEnumerable<ISecondService<int>>>().ToArray());
        Assert.True(source.Entered.Wait(TimeSpan.FromSeconds(30)));
        var first = container.Resolve<IEnumerable<IFirstService<int>>>().ToArray();
        source.Release.Set();

        Assert.Equal(first.Cast<object>(), (await second).Cast<object>());
    }

    [Fact]
    public async Task ConcurrentFirstResolveOfBothServicesSharesOneComponent()
    {
        // Issue #1500: a thread initializing the second service while the first is resolved must
        // take the first service's component rather than ask the source for one of its own.
        using var pause = new PausingSource(new TypedService(typeof(ISecondService<int>)));
        var builder = new ContainerBuilder();
        builder
            .RegisterGeneric(typeof(BothServices<>))
            .As(typeof(IFirstService<>))
            .As(typeof(ISecondService<>))
            .SingleInstance();
        builder.RegisterSource(pause);
        using var container = builder.Build();

        var second = Task.Run(() => container.Resolve<ISecondService<int>>());
        Assert.True(pause.Entered.Wait(TimeSpan.FromSeconds(30)));
        var first = container.Resolve<IFirstService<int>>();
        pause.Release.Set();

        Assert.Same(first, await second);
        Assert.Single(container.Resolve<IEnumerable<IFirstService<int>>>());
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

    private class SecondOnly<T> : ISecondService<T>
    {
    }

    private class OtherBothServices<T> : IFirstService<T>, ISecondService<T>
    {
    }

    /// <summary>
    /// Answers both services with two shared components exposing both, and holds its first query for
    /// the second service open until released.
    /// </summary>
    private sealed class TwoComponentSource : IRegistrationSource, IDisposable
    {
        private static readonly Service _first = new TypedService(typeof(IFirstService<int>));

        private static readonly Service _second = new TypedService(typeof(ISecondService<int>));

        private int _paused;

        public ManualResetEventSlim Entered { get; } = new();

        public ManualResetEventSlim Release { get; } = new();

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (!service.Equals(_first) && !service.Equals(_second))
            {
                return Array.Empty<IComponentRegistration>();
            }

            if (service.Equals(_second) && Interlocked.Exchange(ref _paused, 1) == 0)
            {
                Entered.Set();
                Release.Wait(_pauseTimeout);
            }

            return new[]
            {
                RegistrationBuilder.ForType<BothServices<int>>().As(_first, _second).SingleInstance().CreateRegistration(),
                RegistrationBuilder.ForType<OtherBothServices<int>>().As(_first, _second).SingleInstance().CreateRegistration(),
            };
        }

        public void Dispose()
        {
            Entered.Dispose();
            Release.Dispose();
        }
    }

    /// <summary>
    /// Holds the first query for one service open until released, keeping that service initializing
    /// on the querying thread. It gives up after <see cref="_pauseTimeout"/>, so code that correctly
    /// waits for the paused thread finishes rather than deadlocking.
    /// </summary>
    private sealed class PausingSource : IRegistrationSource, IDisposable
    {
        private readonly Service _pauseFor;
        private int _paused;

        public PausingSource(Service pauseFor)
        {
            _pauseFor = pauseFor;
        }

        public ManualResetEventSlim Entered { get; } = new();

        public ManualResetEventSlim Release { get; } = new();

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service.Equals(_pauseFor) && Interlocked.Exchange(ref _paused, 1) == 0)
            {
                Entered.Set();
                Release.Wait(_pauseTimeout);
            }

            return Array.Empty<IComponentRegistration>();
        }

        public void Dispose()
        {
            Entered.Dispose();
            Release.Dispose();
        }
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
}
