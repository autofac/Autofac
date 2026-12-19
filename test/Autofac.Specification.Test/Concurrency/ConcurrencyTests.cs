// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Collections.Concurrent;
using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Registration;
using Autofac.Features.Metadata;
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

        // Raised before the component's pipeline is built. Child scopes inherit the handler, so only
        // the first call, made by the container, starts the race.
        builder.ComponentRegistryBuilder.Registered += (sender, e) =>
        {
            if (childThread is not null || e.ComponentRegistration.Activator.LimitType != typeof(BothServices<int>))
            {
                return;
            }

            childThread = new Thread(() => childError = Record.Exception(() => scope!.Resolve<ISecondService<int>>()));
            childThread.Start();
            WaitUntilBlockedOrDone(childThread);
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
        // Issue #1500: when a source answers both services with the same components, a thread
        // initializing the second service gets every one the first thread got, in the same order.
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
        // Issue #1500: a thread initializing the second service while the first is resolved gets the
        // first service's component.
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
    public async Task ConcurrentFirstResolveOfThreeServicesSharesOneComponent()
    {
        // Issue #1500: three threads each initializing one service of a three-service component.
        for (var i = 0; i < 50; i++)
        {
            var builder = new ContainerBuilder();
            builder
                .RegisterGeneric(typeof(ThreeServices<>))
                .As(typeof(IFirstService<>))
                .As(typeof(ISecondService<>))
                .As(typeof(IThirdService<>))
                .SingleInstance();
            using var container = builder.Build();

            using var start = new Barrier(3);
            var resolved = await Task.WhenAll(
                Task.Run(() => Resolve<IFirstService<int>>(container, start)),
                Task.Run(() => Resolve<ISecondService<int>>(container, start)),
                Task.Run(() => Resolve<IThirdService<int>>(container, start)));

            Assert.Single(resolved.Distinct());
            Assert.Single(container.ComponentRegistry.Registrations, r => r.Activator.LimitType == typeof(ThreeServices<int>));
        }

        static object Resolve<T>(IContainer container, Barrier start)
            where T : notnull
        {
            start.SignalAndWait();
            return container.Resolve<T>();
        }
    }

    [Fact]
    public async Task ConcurrentFirstResolveThroughChildScopesSharesTheRootComponent()
    {
        // Issue #1500: two child scopes and the container each initialize a different service of a
        // root single instance at once.
        for (var i = 0; i < 50; i++)
        {
            var builder = new ContainerBuilder();
            builder
                .RegisterGeneric(typeof(ThreeServices<>))
                .As(typeof(IFirstService<>))
                .As(typeof(ISecondService<>))
                .As(typeof(IThirdService<>))
                .SingleInstance();
            using var container = builder.Build();
            using var first = container.BeginLifetimeScope(b => b.RegisterInstance(new object()));
            using var second = container.BeginLifetimeScope(b => b.RegisterInstance(new object()));

            using var start = new Barrier(3);
            var resolved = await Task.WhenAll(
                Task.Run(() => Resolve<IFirstService<int>>(first, start)),
                Task.Run(() => Resolve<ISecondService<int>>(second, start)),
                Task.Run(() => Resolve<IThirdService<int>>(container, start)));

            Assert.Single(resolved.Distinct());
            Assert.Same(resolved[0], first.Resolve<IThirdService<int>>());
        }

        static object Resolve<T>(ILifetimeScope scope, Barrier start)
            where T : notnull
        {
            start.SignalAndWait();
            return scope.Resolve<T>();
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
    public void DeadlockAmongManyLookupsThrowsOnOne()
    {
        // Issue #1500: each lookup holds its service while a source looks up the next one, in a ring.
        // A ring longer than any fixed limit must still be found.
        const int Count = 300;
        using var barrier = new Barrier(Count);
        var builder = new ContainerBuilder();
        builder.RegisterSource(new RingSource(Count, barrier));
        using var container = builder.Build();

        var errors = new Exception?[Count];
        var threads = Enumerable.Range(0, Count)
            .Select(key => new Thread(() => errors[key] = Record.Exception(() => container.IsRegisteredWithKey<A>(key))) { IsBackground = true })
            .ToArray();
        foreach (var thread in threads)
        {
            thread.Start();
        }

        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
        Assert.All(threads, thread => Assert.True(thread.Join(Max(deadline - DateTime.UtcNow, TimeSpan.Zero))));
        Assert.Single(errors, error => error is DependencyResolutionException);
    }

    [Fact]
    public void DeadlockBetweenTwoRegisteredHandlersThrowsOnOneOfThem()
    {
        // Issue #1500: two handlers that each look up a service of the component the other is
        // registering would wait for each other forever.
        using var bothInHandlers = new Barrier(2);
        IContainer? container = null;

        var builder = new ContainerBuilder();
        builder
            .RegisterGeneric(typeof(BothServices<>))
            .As(typeof(IFirstService<>))
            .As(typeof(ISecondService<>))
            .SingleInstance();
        builder.ComponentRegistryBuilder.Registered += (sender, e) =>
        {
            var type = e.ComponentRegistration.Activator.LimitType;
            if (type == typeof(BothServices<int>))
            {
                bothInHandlers.SignalAndWait(TimeSpan.FromSeconds(30));
                container!.IsRegistered<ISecondService<string>>();
            }
            else if (type == typeof(BothServices<string>))
            {
                bothInHandlers.SignalAndWait(TimeSpan.FromSeconds(30));
                container!.IsRegistered<ISecondService<int>>();
            }
        };

        container = builder.Build();
        using var disposeContainer = container;

        Exception? firstError = null;
        Exception? secondError = null;
        var firstThread = new Thread(() => firstError = Record.Exception(() => container.IsRegistered<IFirstService<int>>())) { IsBackground = true };
        var secondThread = new Thread(() => secondError = Record.Exception(() => container.IsRegistered<IFirstService<string>>())) { IsBackground = true };
        firstThread.Start();
        secondThread.Start();

        Assert.True(firstThread.Join(TimeSpan.FromSeconds(30)));
        Assert.True(secondThread.Join(TimeSpan.FromSeconds(30)));
        Assert.Single(new[] { firstError, secondError }, error => error is DependencyResolutionException);
        Assert.Single(container.ComponentRegistry.RegistrationsFor(new TypedService(typeof(IFirstService<int>))));
        Assert.Single(container.ComponentRegistry.RegistrationsFor(new TypedService(typeof(IFirstService<string>))));
    }

    [Fact]
    public void DeadlockInsideAResolveFromASourceLeavesTheSourceToBeAskedAgain()
    {
        // Issue #1500: a deadlock met while a source resolves a component reaches the source wrapped
        // in activation exceptions, and must still leave the source to be asked again.
        var gate = new DeadlockGate();
        var source = new ResolvingSource(gate);
        var builder = new ContainerBuilder();
        builder.RegisterInstance(gate);
        builder.RegisterType<LooksUpA>().SingleInstance();
        builder.RegisterType<B>().SingleInstance();
        builder.RegisterType<DependsOnB>();
        builder.RegisterSource(source);
        using var container = builder.Build();
        source.Container = container;
        container.IsRegistered<B>();
        container.IsRegistered<DependsOnB>();

        // The source's thread is created first, so it has the lower ID and is the one chosen to throw.
        var sourceThread = new Thread(() => Record.Exception(() => container.IsRegistered<A>())) { IsBackground = true };
        var singletonThread = new Thread(() => Record.Exception(() => container.Resolve<LooksUpA>())) { IsBackground = true };
        sourceThread.Start();
        singletonThread.Start();

        Assert.True(sourceThread.Join(TimeSpan.FromSeconds(30)));
        Assert.True(singletonThread.Join(TimeSpan.FromSeconds(30)));
        Assert.True(container.IsRegistered<A>());
    }

    [Fact]
    public void DeadlockInterruptingALazyCollectionFromASourceLeavesTheServiceRegistered()
    {
        // Issue #1500: a source can return a collection that does its work when enumerated, so a
        // deadlock there must leave the source to be asked again, as one inside the source does.
        using var barrier = new Barrier(2);
        var builder = new ContainerBuilder();
        builder.RegisterSource(new LazyCollectionSource(barrier));
        using var container = builder.Build();

        var firstThread = new Thread(() => Record.Exception(() => container.IsRegistered<A>())) { IsBackground = true };
        var secondThread = new Thread(() => Record.Exception(() => container.IsRegistered<B>())) { IsBackground = true };
        firstThread.Start();
        secondThread.Start();

        Assert.True(firstThread.Join(TimeSpan.FromSeconds(30)));
        Assert.True(secondThread.Join(TimeSpan.FromSeconds(30)));
        Assert.True(container.IsRegistered<A>());
        Assert.True(container.IsRegistered<B>());
    }

    [Fact]
    public void DeadlockInterruptingASourceThatHadReturnedRegistrationsKeepsThemAll()
    {
        // Issue #1500: a source returning registrations one at a time, stopped by a deadlock partway
        // through, is asked again rather than leaving the service with only those it had returned.
        using var barrier = new Barrier(2);
        var builder = new ContainerBuilder();
        builder.RegisterSource(new PartwayLookupSource(barrier));
        using var container = builder.Build();

        var firstThread = new Thread(() => Record.Exception(() => container.IsRegistered<A>())) { IsBackground = true };
        var secondThread = new Thread(() => Record.Exception(() => container.IsRegistered<B>())) { IsBackground = true };
        firstThread.Start();
        secondThread.Start();

        Assert.True(firstThread.Join(TimeSpan.FromSeconds(30)));
        Assert.True(secondThread.Join(TimeSpan.FromSeconds(30)));
        Assert.Equal(2, container.Resolve<IEnumerable<A>>().Count());
        Assert.Equal(2, container.Resolve<IEnumerable<B>>().Count());
    }

    [Fact]
    public void DeadlockInterruptingASourceThatQueriedItsOwnServiceLeavesTheServiceRegistered()
    {
        // Issue #1500: a source that looks up its own service first, then deadlocks looking up
        // another, is queried again by the next lookup rather than skipped.
        using var barrier = new Barrier(2);
        var source = new CrossLookupSource(barrier);
        var builder = new ContainerBuilder();
        builder.RegisterSource(source);
        using var container = builder.Build();

        var firstThread = new Thread(() => Record.Exception(() => container.IsRegistered<A>())) { IsBackground = true };
        var secondThread = new Thread(() => Record.Exception(() => container.IsRegistered<DependsOnSecond>())) { IsBackground = true };
        firstThread.Start();
        secondThread.Start();

        Assert.True(firstThread.Join(TimeSpan.FromSeconds(30)));
        Assert.True(secondThread.Join(TimeSpan.FromSeconds(30)));
        Assert.True(container.IsRegistered<A>());
        Assert.True(container.IsRegistered<DependsOnSecond>());
    }

#if NET5_0_OR_GREATER
    [Fact]
    public void DeadlockStoppingALoadContextScopeLookupLeavesTheContainerRegistrationsIntact()
    {
        // Issue #1500: a load-context scope's first lookup initializes the container's service. If it
        // is stopped by a deadlock, the container's own lookup continues that service rather than
        // starting it again, which would add registrations twice, and queries the per-scope source
        // the scope's lookup skipped.
        using var barrier = new Barrier(2);
        IContainer? container = null;
        var handled = 0;
        var builder = new ContainerBuilder();
        builder.RegisterSource(new IsolatedLookupSource(barrier));
        builder.RegisterSource(new PerScopeSource());

        // The container's thread waits inside a handler, so the scope's thread is the one chosen to throw.
        builder.ComponentRegistryBuilder.Registered += (sender, e) =>
        {
            if (e.ComponentRegistration.Activator.LimitType == typeof(B) && Interlocked.Increment(ref handled) == 1)
            {
                barrier.SignalAndWait(TimeSpan.FromSeconds(30));
                container!.IsRegistered<A>();
            }
        };
        container = builder.Build();
        using var disposeContainer = container;
        var context = new System.Runtime.Loader.AssemblyLoadContext(nameof(DeadlockStoppingALoadContextScopeLookupLeavesTheContainerRegistrationsIntact), isCollectible: true);
        using var scope = container.BeginLoadContextLifetimeScope(context, b => b.RegisterType<string>());

        var scopeThread = new Thread(() => Record.Exception(() => scope.IsRegistered<A>())) { IsBackground = true };
        var containerThread = new Thread(() => Record.Exception(() => container.IsRegistered<B>())) { IsBackground = true };
        scopeThread.Start();
        containerThread.Start();

        Assert.True(scopeThread.Join(TimeSpan.FromSeconds(30)));
        Assert.True(containerThread.Join(TimeSpan.FromSeconds(30)));
        Assert.Equal(3, container.Resolve<IEnumerable<A>>().Count());
        Assert.Equal(3, container.ComponentRegistry.RegistrationsFor(new TypedService(typeof(A))).Count());
    }
#endif

    [Fact]
    public void DeadlockWithARegisteredHandlerOverALazyThrowsOutsideTheHandler()
    {
        // Issue #1500: a thread creating a Lazy<T> holds that service while it waits for the handler,
        // so a handler looking it up would wait forever.
        Thread? otherThread = null;
        Exception? otherError = null;
        IContainer? container = null;

        var builder = new ContainerBuilder();
        builder
            .RegisterGeneric(typeof(BothServices<>))
            .As(typeof(IFirstService<>))
            .As(typeof(ISecondService<>))
            .SingleInstance();
        builder.ComponentRegistryBuilder.Registered += (sender, e) =>
        {
            if (otherThread is not null || e.ComponentRegistration.Activator.LimitType != typeof(BothServices<int>))
            {
                return;
            }

            otherThread = new Thread(() => otherError = Record.Exception(() => container!.Resolve<Lazy<ISecondService<int>>>())) { IsBackground = true };
            otherThread.Start();
            WaitUntilBlockedOrDone(otherThread);
            container!.Resolve<Lazy<ISecondService<int>>>();
        };

        container = builder.Build();
        using var disposeContainer = container;

        object? first = null;
        var firstThread = new Thread(() => first = container.Resolve<IFirstService<int>>()) { IsBackground = true };
        firstThread.Start();

        Assert.True(firstThread.Join(TimeSpan.FromSeconds(30)));
        Assert.True(otherThread!.Join(TimeSpan.FromSeconds(30)));
        Assert.IsAssignableFrom<DependencyResolutionException>(otherError);
        Assert.Same(first, container.Resolve<Lazy<ISecondService<int>>>().Value);
    }

    [Fact]
    public void DeadlockWithARegisteredHandlerOverASingletonThrowsOutsideTheHandler()
    {
        // Issue #1500: a thread creating a singleton holds the scope's lock for single instances while
        // it waits for the handler, so a handler creating another would wait forever.
        Thread? otherThread = null;
        Exception? otherError = null;
        IContainer? container = null;

        var builder = new ContainerBuilder();
        builder
            .RegisterGeneric(typeof(BothServices<>))
            .As(typeof(IFirstService<>))
            .As(typeof(ISecondService<>))
            .SingleInstance();
        builder.RegisterType<A>().SingleInstance();
        builder.RegisterType<DependsOnSecond>().SingleInstance();
        builder.ComponentRegistryBuilder.Registered += (sender, e) =>
        {
            if (otherThread is not null || e.ComponentRegistration.Activator.LimitType != typeof(BothServices<int>))
            {
                return;
            }

            otherThread = new Thread(() => otherError = Record.Exception(() => container!.Resolve<DependsOnSecond>())) { IsBackground = true };
            otherThread.Start();
            WaitUntilBlockedOrDone(otherThread);
            container!.Resolve<A>();
        };

        container = builder.Build();
        using var disposeContainer = container;

        object? first = null;
        var firstThread = new Thread(() => first = container.Resolve<IFirstService<int>>()) { IsBackground = true };
        firstThread.Start();

        Assert.True(firstThread.Join(TimeSpan.FromSeconds(30)));
        Assert.True(otherThread!.Join(TimeSpan.FromSeconds(30)));
        Assert.IsAssignableFrom<DependencyResolutionException>(otherError);
        Assert.Same(first, container.Resolve<DependsOnSecond>().Second);
    }

    [Fact]
    public void FirstResolveDuringRegisteredHandlerWaitsForThePipeline()
    {
        // Issue #1500: the second service can be initialized while the thread that added the
        // component for the first is still raising Registered; resolving it must wait for the
        // pipeline rather than fail, and get the same component.
        Thread? otherThread = null;
        Exception? otherError = null;
        object? other = null;
        var otherWaitedForHandler = false;
        IContainer? container = null;

        var builder = new ContainerBuilder();
        builder
            .RegisterGeneric(typeof(BothServices<>))
            .As(typeof(IFirstService<>))
            .As(typeof(ISecondService<>))
            .SingleInstance();
        builder.ComponentRegistryBuilder.Registered += (sender, e) =>
        {
            if (otherThread is not null || e.ComponentRegistration.Activator.LimitType != typeof(BothServices<int>))
            {
                return;
            }

            otherThread = new Thread(() => otherError = Record.Exception(() => other = container!.Resolve<ISecondService<int>>()));
            otherThread.Start();
            WaitUntilBlockedOrDone(otherThread);
            otherWaitedForHandler = otherThread.IsAlive;
        };

        container = builder.Build();
        using var disposeContainer = container;

        var first = container.Resolve<IFirstService<int>>();
        otherThread!.Join();

        Assert.True(otherWaitedForHandler);
        Assert.Null(otherError);
        Assert.Same(first, other);
    }

    [Fact]
    public void MetadataAddedByRegisteredHandlerIsSeenByAnotherService()
    {
        // Issue #1500: strongly typed metadata is read before the component is resolved, so it must
        // wait for another thread still raising Registered, whose handler can add metadata.
        Thread? otherThread = null;
        Exception? otherError = null;
        Meta<ISecondService<int>, NamedMetadata>? other = null;
        IContainer? container = null;

        var builder = new ContainerBuilder();
        builder
            .RegisterGeneric(typeof(BothServices<>))
            .As(typeof(IFirstService<>))
            .As(typeof(ISecondService<>))
            .SingleInstance();
        builder.ComponentRegistryBuilder.Registered += (sender, e) =>
        {
            if (otherThread is not null || e.ComponentRegistration.Activator.LimitType != typeof(BothServices<int>))
            {
                return;
            }

            otherThread = new Thread(() => otherError = Record.Exception(() => other = container!.Resolve<Meta<ISecondService<int>, NamedMetadata>>()));
            otherThread.Start();
            WaitUntilBlockedOrDone(otherThread);
            e.ComponentRegistration.Metadata[nameof(NamedMetadata.Name)] = "added";
        };

        container = builder.Build();
        using var disposeContainer = container;

        container.Resolve<IFirstService<int>>();
        otherThread!.Join();

        Assert.Null(otherError);
        Assert.Equal("added", other!.Metadata.Name);
    }

    [Fact]
    public void MetadataAddedByRegisteredHandlerIsSeenThroughANestedScope()
    {
        // Issue #1500: a grandchild scope reaches the component through two scope wrappers, and must
        // still wait for the container's handler rather than read metadata it has not added yet.
        Thread? otherThread = null;
        Exception? otherError = null;
        Lazy<ISecondService<int>, NamedMetadata>? other = null;
        ILifetimeScope? grandchild = null;

        var builder = new ContainerBuilder();
        builder
            .RegisterGeneric(typeof(BothServices<>))
            .As(typeof(IFirstService<>))
            .As(typeof(ISecondService<>))
            .SingleInstance();
        builder.ComponentRegistryBuilder.Registered += (sender, e) =>
        {
            if (otherThread is not null || e.ComponentRegistration.Activator.LimitType != typeof(BothServices<int>))
            {
                return;
            }

            otherThread = new Thread(() => otherError = Record.Exception(() => other = grandchild!.Resolve<Lazy<ISecondService<int>, NamedMetadata>>()));
            otherThread.Start();
            WaitUntilBlockedOrDone(otherThread);
            e.ComponentRegistration.Metadata[nameof(NamedMetadata.Name)] = "added";
        };

        using var container = builder.Build();
        using var child = container.BeginLifetimeScope(b => b.RegisterInstance(new object()));
        grandchild = child.BeginLifetimeScope(b => b.RegisterInstance(new A()));
        using var disposeGrandchild = grandchild;

        container.Resolve<IFirstService<int>>();
        otherThread!.Join();

        Assert.Null(otherError);
        Assert.Equal("added", other!.Metadata.Name);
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
    public void RegisteredHandlerCanResolveASingletonWhileAnotherServiceWaits()
    {
        // Issue #1500: a thread waiting for the handler must not hold the lock single instances are
        // created under, or the handler cannot resolve one.
        Thread? otherThread = null;
        Exception? otherError = null;
        object? other = null;
        IContainer? container = null;

        var builder = new ContainerBuilder();
        builder
            .RegisterGeneric(typeof(BothServices<>))
            .As(typeof(IFirstService<>))
            .As(typeof(ISecondService<>))
            .SingleInstance();
        builder.RegisterType<A>().SingleInstance();
        builder.ComponentRegistryBuilder.Registered += (sender, e) =>
        {
            if (otherThread is not null || e.ComponentRegistration.Activator.LimitType != typeof(BothServices<int>))
            {
                return;
            }

            otherThread = new Thread(() => otherError = Record.Exception(() => other = container!.Resolve<ISecondService<int>>())) { IsBackground = true };
            otherThread.Start();
            WaitUntilBlockedOrDone(otherThread);
            container!.Resolve<A>();
        };

        container = builder.Build();
        using var disposeContainer = container;

        object? first = null;
        var firstThread = new Thread(() => first = container.Resolve<IFirstService<int>>()) { IsBackground = true };
        firstThread.Start();

        Assert.True(firstThread.Join(TimeSpan.FromSeconds(30)));
        Assert.True(otherThread!.Join(TimeSpan.FromSeconds(30)));
        Assert.Null(otherError);
        Assert.Same(first, other);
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

    [Fact]
    public void ScopeConfiguredSingleInstanceIsSharedByEveryServiceFromASource()
    {
        // Issue #1500: a child scope restricts a single instance its own sources provide to the
        // scope, and every service of the component must get that one instance.
        var builder = new ContainerBuilder();
        using var container = builder.Build();
        using var scope = container.BeginLifetimeScope(b => b
            .RegisterGeneric(typeof(BothServices<>))
            .As(typeof(IFirstService<>))
            .As(typeof(ISecondService<>))
            .SingleInstance());
        using var nested = scope.BeginLifetimeScope();

        var first = scope.Resolve<IFirstService<int>>();

        Assert.Same(first, scope.Resolve<ISecondService<int>>());
        Assert.Same(first, nested.Resolve<ISecondService<int>>());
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

    private sealed class B
    {
    }

    private sealed class DependsOnB
    {
        public DependsOnB(B b)
        {
        }
    }

    private sealed class DeadlockGate
    {
        private int _constructions;

        public Barrier Barrier { get; } = new(2);

        public bool IsFirstConstruction() => Interlocked.Increment(ref _constructions) == 1;
    }

    /// <summary>
    /// The first one created looks up <see cref="A"/> while holding the container's lock for creating
    /// shared instances.
    /// </summary>
    private sealed class LooksUpA
    {
        public LooksUpA(ILifetimeScope scope, DeadlockGate gate)
        {
            if (gate.IsFirstConstruction())
            {
                gate.Barrier.SignalAndWait(TimeSpan.FromSeconds(30));
                scope.IsRegistered<A>();
            }
        }
    }

    private sealed class DependsOnSecond
    {
        public DependsOnSecond(ISecondService<int> second) => Second = second;

        public ISecondService<int> Second
        {
            get;
        }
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

    private sealed class NamedMetadata
    {
        public string? Name
        {
            get; set;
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

    private interface IThirdService<T>
    {
    }

    private class SecondOnly<T> : ISecondService<T>
    {
    }

    private class ThreeServices<T> : IFirstService<T>, ISecondService<T>, IThirdService<T>
    {
    }

    private class OtherBothServices<T> : IFirstService<T>, ISecondService<T>
    {
    }

    /// <summary>
    /// Answers both services with the same two shared components exposing both, and holds its first
    /// query for the second service open until released.
    /// </summary>
    private sealed class TwoComponentSource : IRegistrationSource, IDisposable
    {
        private static readonly Service _first = new TypedService(typeof(IFirstService<int>));

        private static readonly Service _second = new TypedService(typeof(ISecondService<int>));

        private readonly IComponentRegistration[] _registrations =
        {
            RegistrationBuilder.ForType<BothServices<int>>().As(_first, _second).SingleInstance().CreateRegistration(),
            RegistrationBuilder.ForType<OtherBothServices<int>>().As(_first, _second).SingleInstance().CreateRegistration(),
        };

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

            return _registrations;
        }

        public void Dispose()
        {
            Entered.Dispose();
            Release.Dispose();
        }
    }

    /// <summary>
    /// Provides <see cref="A"/> for the scope it is registered in, but not for lookups from a
    /// load-context scope.
    /// </summary>
    private sealed class PerScopeSource : IRegistrationSource, IPerScopeRegistrationSource
    {
        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is TypedService { ServiceType: var type } && type == typeof(A))
            {
                yield return RegistrationBuilder.ForType<A>().CreateRegistration();
            }
        }
    }

    /// <summary>
    /// Provides <see cref="A"/>. The first query resolves <see cref="DependsOnB"/>, whose shared
    /// <see cref="B"/> waits for the container's lock for creating shared instances.
    /// </summary>
    private sealed class ResolvingSource : IRegistrationSource
    {
        private readonly DeadlockGate _gate;

        private int _queries;

        public ResolvingSource(DeadlockGate gate) => _gate = gate;

        public IContainer? Container
        {
            get; set;
        }

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is not TypedService { ServiceType: var type } || type != typeof(A))
            {
                return Array.Empty<IComponentRegistration>();
            }

            if (Interlocked.Increment(ref _queries) == 1)
            {
                _gate.Barrier.SignalAndWait(TimeSpan.FromSeconds(30));
                Container!.Resolve<DependsOnB>();
            }

            return new[] { RegistrationBuilder.ForType<A>().CreateRegistration() };
        }
    }

    /// <summary>
    /// Provides <see cref="B"/>, and two registrations of <see cref="A"/> with a lookup of
    /// <see cref="B"/> between them the first time.
    /// </summary>
    private sealed class IsolatedLookupSource : IRegistrationSource
    {
        private readonly Barrier _barrier;

        private int _queriesForA;

        public IsolatedLookupSource(Barrier barrier) => _barrier = barrier;

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is not TypedService { ServiceType: var type })
            {
                yield break;
            }

            if (type == typeof(B))
            {
                yield return RegistrationBuilder.ForType<B>().CreateRegistration();
            }
            else if (type == typeof(A))
            {
                var first = Interlocked.Increment(ref _queriesForA) == 1;
                yield return RegistrationBuilder.ForType<A>().CreateRegistration();
                if (first)
                {
                    _barrier.SignalAndWait(TimeSpan.FromSeconds(30));
                    _ = registrationAccessor(new TypedService(typeof(B))).ToArray();
                }

                yield return RegistrationBuilder.ForType<A>().CreateRegistration();
            }
        }
    }

    /// <summary>
    /// Provides <see cref="A"/> and <see cref="B"/> in collections that, the first time each is
    /// enumerated, look up the other while both are being initialized.
    /// </summary>
    private sealed class LazyCollectionSource : IRegistrationSource
    {
        private readonly Barrier _barrier;

        private int _queriesForA;

        private int _queriesForB;

        public LazyCollectionSource(Barrier barrier) => _barrier = barrier;

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is not TypedService { ServiceType: var type } || (type != typeof(A) && type != typeof(B)))
            {
                return Array.Empty<IComponentRegistration>();
            }

            var isA = type == typeof(A);
            var registration = RegistrationBuilder.ForDelegate(type, (c, p) => isA ? new A() : new B()).CreateRegistration();
            return new LazyCollection(registration, () =>
            {
                if (Interlocked.Increment(ref isA ? ref _queriesForA : ref _queriesForB) == 1)
                {
                    _barrier.SignalAndWait(TimeSpan.FromSeconds(30));
                    _ = registrationAccessor(new TypedService(isA ? typeof(B) : typeof(A))).ToArray();
                }
            });
        }

        private sealed class LazyCollection : ICollection<IComponentRegistration>
        {
            private readonly IComponentRegistration _registration;

            private readonly Action _beforeFirst;

            public LazyCollection(IComponentRegistration registration, Action beforeFirst)
            {
                _registration = registration;
                _beforeFirst = beforeFirst;
            }

            public int Count => 1;

            public bool IsReadOnly => true;

            public void Add(IComponentRegistration item) => throw new NotSupportedException();

            public void Clear() => throw new NotSupportedException();

            public bool Contains(IComponentRegistration item) => ReferenceEquals(item, _registration);

            public void CopyTo(IComponentRegistration[] array, int arrayIndex)
            {
                _beforeFirst();
                array[arrayIndex] = _registration;
            }

            public IEnumerator<IComponentRegistration> GetEnumerator()
            {
                _beforeFirst();
                yield return _registration;
            }

            public bool Remove(IComponentRegistration item) => throw new NotSupportedException();

            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
        }
    }

    /// <summary>
    /// Provides two registrations each of <see cref="A"/> and <see cref="B"/>, one at a time. The first
    /// query for each looks up the other between the two, while both are being initialized.
    /// </summary>
    private sealed class PartwayLookupSource : IRegistrationSource
    {
        private readonly Barrier _barrier;

        private int _queriesForA;

        private int _queriesForB;

        public PartwayLookupSource(Barrier barrier) => _barrier = barrier;

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is not TypedService { ServiceType: var type } || (type != typeof(A) && type != typeof(B)))
            {
                yield break;
            }

            yield return RegistrationBuilder.ForDelegate(type, (c, p) => type == typeof(A) ? new A() : new B()).CreateRegistration();

            var isA = type == typeof(A);
            if (Interlocked.Increment(ref isA ? ref _queriesForA : ref _queriesForB) == 1)
            {
                _barrier.SignalAndWait(TimeSpan.FromSeconds(30));
                _ = registrationAccessor(new TypedService(isA ? typeof(B) : typeof(A))).ToArray();
            }

            yield return RegistrationBuilder.ForDelegate(type, (c, p) => type == typeof(A) ? new A() : new B()).CreateRegistration();
        }
    }

    /// <summary>
    /// Provides keyed <see cref="A"/> registrations, each looking up the next key while its own is
    /// being initialized, so every lookup waits for the next.
    /// </summary>
    private sealed class RingSource : IRegistrationSource
    {
        private readonly int _count;

        private readonly Barrier _barrier;

        private readonly int[] _calls;

        public RingSource(int count, Barrier barrier)
        {
            _count = count;
            _barrier = barrier;
            _calls = new int[count];
        }

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is KeyedService { ServiceType: var type, ServiceKey: int key } && type == typeof(A) && Interlocked.Increment(ref _calls[key]) == 1)
            {
                _barrier.SignalAndWait(TimeSpan.FromSeconds(30));
                _ = registrationAccessor(new KeyedService((key + 1) % _count, typeof(A))).ToArray();
            }

            return Array.Empty<IComponentRegistration>();
        }
    }

    /// <summary>
    /// Provides <see cref="A"/> and <see cref="DependsOnSecond"/>. The first query for each looks up
    /// the other while both are being initialized, and the one for <see cref="A"/> looks up
    /// <see cref="A"/> itself first.
    /// </summary>
    private sealed class CrossLookupSource : IRegistrationSource
    {
        private readonly Barrier _barrier;

        private int _queriesForA;

        private int _queriesForOther;

        public CrossLookupSource(Barrier barrier) => _barrier = barrier;

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is not TypedService { ServiceType: var type } || (type != typeof(A) && type != typeof(DependsOnSecond)))
            {
                return Array.Empty<IComponentRegistration>();
            }

            var isA = type == typeof(A);
            if (Interlocked.Increment(ref isA ? ref _queriesForA : ref _queriesForOther) == 1)
            {
                if (isA)
                {
                    _ = registrationAccessor(service).ToArray();
                }

                _barrier.SignalAndWait(TimeSpan.FromSeconds(30));
                _ = registrationAccessor(new TypedService(isA ? typeof(DependsOnSecond) : typeof(A))).ToArray();
            }

            return new[] { isA ? RegistrationBuilder.ForType<A>().CreateRegistration() : RegistrationBuilder.ForType<DependsOnSecond>().CreateRegistration() };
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

    private static TimeSpan Max(TimeSpan first, TimeSpan second) => first > second ? first : second;

    private static void WaitUntilBlockedOrDone(Thread thread)
    {
        // The other thread blocks waiting for this one, or finishes because it didn't need to.
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
        while (thread.IsAlive && (thread.ThreadState & ThreadState.WaitSleepJoin) == 0 && DateTime.UtcNow < deadline)
        {
            Thread.Sleep(1);
        }
    }
}
