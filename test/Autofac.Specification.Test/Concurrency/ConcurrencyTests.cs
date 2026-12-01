// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Collections.Concurrent;
using Autofac.Features.ResolveAnything;

namespace Autofac.Specification.Test.Concurrency;

public sealed class ConcurrencyTests
{
    [Fact]
    public void ConcurrentResolveOperationsForNonSharedInstancesFromDifferentLifetimes_DoNotBlock()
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
    public async Task ConcurrentResolveOperationsFromDifferentContainers_DoesNotThrow()
    {
        var task1 = Task.Factory.StartNew(ResolveObjectInstanceLoop, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        var task2 = Task.Factory.StartNew(ResolveObjectInstanceLoop, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        await Task.WhenAll(task1, task2);
        Assert.Equal(TaskStatus.RanToCompletion, task1.Status);
        Assert.Equal(TaskStatus.RanToCompletion, task2.Status);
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
    public async Task RepeatedResolveWhileTheScopeIsDisposing_ObjectDisposedExceptionThrownOnly()
    {
        for (var i = 0; i < 100; i++)
        {
            await ResolveWhileTheScopeIsDisposing_ObjectDisposedExceptionThrownOnly();
        }

        // Assert that the loop completed successfully without throwing unexpected exceptions
        Assert.True(true);
    }

    [Fact]
    public void WhenTwoThreadsInitializeASharedInstanceSimultaneouslyViaChildLifetime_OnlyOneInstanceIsActivated()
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

    [Fact]
    public void WhenSeveralThreadsResolveNotAlreadyRegisteredType_DoesNotThrow()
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
}
