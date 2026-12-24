// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Collections.Concurrent;
using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Registration;
using Autofac.Diagnostics;
using Autofac.Features.Metadata;
using Autofac.Features.ResolveAnything;

namespace Autofac.Specification.Test.Concurrency;

public sealed class DeadlockTests
{
    [Fact]
    public void DeadlockAddingAnyKeyFallbacksLeavesEveryFallbackRegistered()
    {
        // Issue #1500: the any-key source is queried again after a deadlock stops it partway, and must
        // add the rest of its fallbacks rather than take the ones it added for specific registrations.
        using var barrier = new Barrier(2);
        IContainer? container = null;
        var handled = new int[2];
        var builder = new ContainerBuilder();
        builder.Register(c => new A()).Keyed<A>(KeyedService.AnyKey);
        builder.Register(c => new A()).Keyed<A>(KeyedService.AnyKey);
        builder.ComponentRegistryBuilder.Registered += (sender, e) =>
        {
            var key = e.ComponentRegistration.Services.OfType<KeyedService>().Select(s => s.ServiceKey).OfType<string>().FirstOrDefault();
            if ((key == "left" || key == "right") && Interlocked.Increment(ref handled[key == "left" ? 0 : 1]) == 1)
            {
                barrier.SignalAndWait(TimeSpan.FromSeconds(30));
                _ = container!.ComponentRegistry.RegistrationsFor(new KeyedService(key == "left" ? "right" : "left", typeof(A))).ToArray();
            }
        };
        container = builder.Build();
        using var disposeContainer = container;

        var leftThread = new Thread(() => Record.Exception(() => container.IsRegisteredWithKey<A>("left"))) { IsBackground = true };
        var rightThread = new Thread(() => Record.Exception(() => container.IsRegisteredWithKey<A>("right"))) { IsBackground = true };
        leftThread.Start();
        rightThread.Start();

        Assert.True(leftThread.Join(TimeSpan.FromSeconds(30)));
        Assert.True(rightThread.Join(TimeSpan.FromSeconds(30)));
        Assert.Equal(2, container.ComponentRegistry.RegistrationsFor(new KeyedService("left", typeof(A))).Count());
        Assert.Equal(2, container.ComponentRegistry.RegistrationsFor(new KeyedService("right", typeof(A))).Count());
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
    public void DeadlockDescribingAKeyThatTakesALockStillThrows()
    {
        // Issue #1500: the message is made while the thread holds its locks, so it names a key without
        // calling its ToString, which is application code that can wait for another thread in the cycle.
        using var barrier = new Barrier(2);
        var key = new LockingKey();
        var builder = new ContainerBuilder();
        builder.RegisterSource(new LockingKeySource(key, barrier));
        using var container = builder.Build();

        var (keyedError, _) = RunChosenFirst(() => container.IsRegisteredWithKey<A>(key), () => container.IsRegistered<B>());

        Assert.Contains(nameof(LockingKey), Assert.IsAssignableFrom<DependencyResolutionException>(keyedError).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DeadlockDescribingAKeyThatTakesALockStillThrowsWhenTraced()
    {
        // Issue #1500: a diagnostic tracer formats the exception while an enclosing source still holds
        // its lock, so the message mustn't run a key's ToString either.
        using var barrier = new Barrier(2);
        var key = new LockingKey();
        IContainer? container = null;
        var source = new ResolvingKeyedSource(key, barrier);
        var builder = new ContainerBuilder();
        builder.Register(c =>
        {
            lock (key.Gate)
            {
                barrier.SignalAndWait(TimeSpan.FromSeconds(30));
                container!.IsRegisteredWithKey<A>(key);
            }

            return new B();
        }).SingleInstance();
        builder.RegisterSource(source);
        container = builder.Build();
        using var disposeContainer = container;
        source.Container = container;
        container.IsRegistered<B>();
        container.SubscribeToDiagnostics(new DefaultDiagnosticTracer());

        var (keyedError, _) = RunChosenFirst(() => container.IsRegisteredWithKey<A>(key), () => container.Resolve<B>());

        Assert.IsAssignableFrom<DependencyResolutionException>(keyedError);
    }

    [Fact]
    public void DeadlockDescribingASharedRegistrationWithAKeyThatTakesALockStillThrows()
    {
        // Issue #1500: a registration's own description names its services' keys, so the message names
        // a registration several services share by its type alone.
        using var barrier = new Barrier(2);
        var key = new LockingKey();
        IContainer? container = null;
        var builder = new ContainerBuilder();
        builder
            .RegisterGeneric(typeof(BothServices<>))
            .As(typeof(IFirstService<>))
            .Keyed(key, typeof(ISecondService<>));
        builder.ComponentRegistryBuilder.Registered += (sender, e) =>
        {
            var type = e.ComponentRegistration.Activator.LimitType;
            if (type == typeof(BothServices<int>))
            {
                barrier.SignalAndWait(TimeSpan.FromSeconds(30));
                container!.IsRegisteredWithKey<ISecondService<string>>(key);
            }
            else if (type == typeof(BothServices<string>))
            {
                lock (key.Gate)
                {
                    barrier.SignalAndWait(TimeSpan.FromSeconds(30));
                    container!.IsRegisteredWithKey<ISecondService<int>>(key);
                }
            }
        };
        container = builder.Build();
        using var disposeContainer = container;

        var (chosenError, _) = RunChosenFirst(() => container.IsRegistered<IFirstService<int>>(), () => container.IsRegistered<IFirstService<string>>());

        Assert.IsAssignableFrom<DependencyResolutionException>(chosenError);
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

        var (sourceError, _) = RunChosenFirst(() => container.IsRegistered<A>(), () => container.Resolve<LooksUpA>());

        Assert.IsAssignableFrom<DependencyResolutionException>(sourceError);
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
        // starting it again, which would add registrations twice. The service is in the default load
        // context, so the scope asks the container as an ordinary child would.
        using var barrier = new Barrier(2);
        IContainer? container = null;
        var handled = 0;
        var builder = new ContainerBuilder();
        builder.RegisterSource(new LookUpBetweenRegistrationsSource(barrier));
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

    [Fact]
    public void DeadlockThenAFailedLoadContextScopeLookupKeepsWhatTheContainerAdded()
    {
        // Issue #1500: a source stopped by a deadlock partway is asked again by the container's next
        // lookup, which skips what it had added. A failed load-context scope lookup must not disturb that.
        using var barrier = new Barrier(2);
        IContainer? container = null;
        var perScope = new PartwayPerScopeSource(barrier);
        var cross = new SingletonLookupSource(barrier);
        var builder = new ContainerBuilder();
        builder.Register(c =>
        {
            container!.IsRegistered<A>();
            return new DependsOnB(new B());
        }).SingleInstance();
        builder.RegisterType<B>().SingleInstance();
        builder.RegisterSource(new ThrowOnceSource());
        builder.RegisterSource(cross);
        builder.RegisterSource(perScope);
        container = builder.Build();
        using var disposeContainer = container;
        cross.Container = container;
        container.IsRegistered<DependsOnB>();
        container.IsRegistered<B>();

        var (singletonError, _) = RunChosenFirst(() => container.Resolve<DependsOnB>(), () => container.IsRegistered<LooksUpA>());
        Assert.IsAssignableFrom<DependencyResolutionException>(singletonError);

        var context = new System.Runtime.Loader.AssemblyLoadContext(nameof(DeadlockThenAFailedLoadContextScopeLookupKeepsWhatTheContainerAdded), isCollectible: true);
        using (var scope = container.BeginLoadContextLifetimeScope(context, b => b.RegisterType<string>()))
        {
            Assert.Throws<InvalidOperationException>(() => scope.IsRegistered<A>());
        }

        Assert.Equal(perScope.Registrations, container.ComponentRegistry.RegistrationsFor(new TypedService(typeof(A))));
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

    private static TimeSpan Max(TimeSpan first, TimeSpan second) => first > second ? first : second;

    /// <summary>
    /// Runs two actions on two threads, giving the first to the thread with the lower ID, which is the
    /// one the deadlock detector chooses to throw when neither is preparing a registration.
    /// </summary>
    private static (Exception? First, Exception? Second) RunChosenFirst(Action first, Action second)
    {
        var errors = new Exception?[2];
        var actions = new Action[2];
        var threads = new Thread[2];
        using var assigned = new ManualResetEventSlim();
        for (var i = 0; i < 2; i++)
        {
            var slot = i;
            threads[i] = new Thread(() =>
            {
                assigned.Wait();
                errors[slot] = Record.Exception(actions[slot]);
            })
            {
                IsBackground = true,
            };
        }

        var firstSlot = threads[0].ManagedThreadId < threads[1].ManagedThreadId ? 0 : 1;
        actions[firstSlot] = first;
        actions[1 - firstSlot] = second;
        assigned.Set();
        foreach (var thread in threads)
        {
            thread.Start();
        }

        foreach (var thread in threads)
        {
            Assert.True(thread.Join(TimeSpan.FromSeconds(30)));
        }

        return (errors[firstSlot], errors[1 - firstSlot]);
    }

    private static void WaitUntilBlockedOrDone(Thread thread)
    {
        // The other thread blocks waiting for this one, or finishes because it didn't need to.
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(30);
        while (thread.IsAlive && (thread.ThreadState & ThreadState.WaitSleepJoin) == 0 && DateTime.UtcNow < deadline)
        {
            Thread.Sleep(1);
        }
    }

    private sealed class A
    {
    }

    private sealed class B
    {
    }

    private class BothServices<T> : IFirstService<T>, ISecondService<T>
    {
    }

    private interface IFirstService<T>
    {
    }

    private interface ISecondService<T>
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

    /// <summary>
    /// A key whose <see cref="ToString"/> takes a lock that <see cref="LockingKeySource"/> holds while
    /// it waits.
    /// </summary>
    private sealed class LockingKey
    {
        public object Gate { get; } = new();

        public override string ToString()
        {
            lock (Gate)
            {
                return nameof(LockingKey);
            }
        }
    }

    /// <summary>
    /// The first query for <see cref="A"/> keyed with the key looks up <see cref="B"/>, and the first
    /// for <see cref="B"/> holds the key's lock while it looks up <see cref="A"/> with the key.
    /// </summary>
    private sealed class LockingKeySource : IRegistrationSource
    {
        private readonly LockingKey _key;

        private readonly Barrier _barrier;

        private int _keyedQueries;

        private int _otherQueries;

        public LockingKeySource(LockingKey key, Barrier barrier)
        {
            _key = key;
            _barrier = barrier;
        }

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is KeyedService { ServiceType: var type, ServiceKey: var key } && type == typeof(A) && ReferenceEquals(key, _key))
            {
                if (Interlocked.Increment(ref _keyedQueries) == 1)
                {
                    _barrier.SignalAndWait(TimeSpan.FromSeconds(30));
                    _ = registrationAccessor(new TypedService(typeof(B))).ToArray();
                }

                return new[] { RegistrationBuilder.ForType<A>().Keyed<A>(_key).CreateRegistration() };
            }

            if (service is TypedService { ServiceType: var other } && other == typeof(B) && Interlocked.Increment(ref _otherQueries) == 1)
            {
                lock (_key.Gate)
                {
                    _barrier.SignalAndWait(TimeSpan.FromSeconds(30));
                    _ = registrationAccessor(new KeyedService(_key, typeof(A))).ToArray();
                }
            }

            return Array.Empty<IComponentRegistration>();
        }
    }

    /// <summary>
    /// The first query for <see cref="A"/> keyed with the key resolves <see cref="B"/>.
    /// </summary>
    private sealed class ResolvingKeyedSource : IRegistrationSource
    {
        private readonly LockingKey _key;

        private readonly Barrier _barrier;

        private int _queries;

        public ResolvingKeyedSource(LockingKey key, Barrier barrier)
        {
            _key = key;
            _barrier = barrier;
        }

        public IContainer? Container
        {
            get; set;
        }

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is not KeyedService { ServiceType: var type, ServiceKey: var key } || type != typeof(A) || !ReferenceEquals(key, _key))
            {
                return Array.Empty<IComponentRegistration>();
            }

            if (Interlocked.Increment(ref _queries) == 1)
            {
                _barrier.SignalAndWait(TimeSpan.FromSeconds(30));
                Container!.Resolve<B>();
            }

            return new[] { RegistrationBuilder.ForType<A>().Keyed<A>(_key).CreateRegistration() };
        }
    }

    /// <summary>
    /// Returns the same two registrations of <see cref="A"/> each time, and the first time looks up
    /// <see cref="LooksUpA"/> between them.
    /// </summary>
    private sealed class PartwayPerScopeSource : IRegistrationSource, IPerScopeRegistrationSource
    {
        private readonly Barrier _barrier;

        private int _queries;

        public PartwayPerScopeSource(Barrier barrier) => _barrier = barrier;

        public IComponentRegistration[] Registrations
        {
            get;
        } = new[] { RegistrationBuilder.ForType<A>().CreateRegistration(), RegistrationBuilder.ForType<A>().CreateRegistration() };

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is not TypedService { ServiceType: var type } || type != typeof(A))
            {
                yield break;
            }

            var first = Interlocked.Increment(ref _queries) == 1;
            yield return Registrations[0];
            if (first)
            {
                _barrier.SignalAndWait(TimeSpan.FromSeconds(30));
                _ = registrationAccessor(new TypedService(typeof(LooksUpA))).ToArray();
            }

            yield return Registrations[1];
        }
    }

    /// <summary>
    /// The first query for <see cref="LooksUpA"/> resolves the singleton <see cref="B"/>, which waits for
    /// the container's lock for creating shared instances.
    /// </summary>
    private sealed class SingletonLookupSource : IRegistrationSource
    {
        private readonly Barrier _barrier;

        private int _queries;

        public SingletonLookupSource(Barrier barrier) => _barrier = barrier;

        public IContainer? Container
        {
            get; set;
        }

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is TypedService { ServiceType: var type } && type == typeof(LooksUpA) && Interlocked.Increment(ref _queries) == 1)
            {
                _barrier.SignalAndWait(TimeSpan.FromSeconds(30));
                Container!.Resolve<B>();
            }

            return Array.Empty<IComponentRegistration>();
        }
    }

    /// <summary>
    /// Throws the first time it is queried for <see cref="A"/>.
    /// </summary>
    private sealed class ThrowOnceSource : IRegistrationSource
    {
        private int _queries;

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is TypedService { ServiceType: var type } && type == typeof(A) && Interlocked.Increment(ref _queries) == 1)
            {
                throw new InvalidOperationException();
            }

            return Array.Empty<IComponentRegistration>();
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
    private sealed class LookUpBetweenRegistrationsSource : IRegistrationSource
    {
        private readonly Barrier _barrier;

        private int _queriesForA;

        public LookUpBetweenRegistrationsSource(Barrier barrier) => _barrier = barrier;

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
}
