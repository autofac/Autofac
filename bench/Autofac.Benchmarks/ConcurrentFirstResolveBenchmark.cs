// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Benchmarks;

/// <summary>
/// Measures an application's first requests arriving on several threads at once against a freshly
/// built container, each request resolving a handler whose open generic dependencies have not been
/// closed yet.
/// </summary>
/// <remarks>
/// See https://github.com/autofac/Autofac/issues/1500. Every first resolve initializes service
/// registrations and builds pipelines, so this is the work a registry-wide initialization lock would
/// serialize. The reflection cache is cleared before each iteration so constructor binding is paid
/// as a new process pays it. <see cref="Shape"/> chooses whether the repository registration exposes
/// one service or two, which is what decides whether the #1500 race is possible.
/// </remarks>
public class ConcurrentFirstResolveBenchmark
{
    private const int HandlerCount = 128;

    private Type[] _handlerServices = Array.Empty<Type>();

    private IContainer? _container;

    /// <summary>
    /// Whether the repository registration exposes one service or two.
    /// </summary>
    public enum RegistrationShape
    {
        /// <summary>
        /// Every open generic registration exposes one service.
        /// </summary>
        SingleService,

        /// <summary>
        /// The repository registration exposes two services, as <c>AsImplementedInterfaces</c> would.
        /// </summary>
        MultiService,
    }

    [Params(1, 4, 16)]
    public int Threads
    {
        get; set;
    }

    [Params(RegistrationShape.SingleService, RegistrationShape.MultiService)]
    public RegistrationShape Shape
    {
        get; set;
    }

    [GlobalSetup]
    public void Setup()
    {
        _handlerServices = typeof(object).Assembly.GetExportedTypes()
            .Where(t => t.IsClass && !t.IsAbstract && !t.ContainsGenericParameters && !t.IsByRefLike)
            .Take(HandlerCount)
            .Select(t => typeof(IHandler<>).MakeGenericType(t))
            .ToArray();
    }

    [IterationSetup]
    public void BuildContainer()
    {
        ReflectionCacheSet.Shared.Clear();

        var builder = new ContainerBuilder();
        builder.RegisterType<Clock>().SingleInstance();
        builder.RegisterGeneric(typeof(Logger<>)).As(typeof(ILogger<>)).SingleInstance();
        builder.RegisterGeneric(typeof(Handler<>)).As(typeof(IHandler<>));

        var repository = builder.RegisterGeneric(typeof(Repository<>)).As(typeof(IRepository<>));
        if (Shape == RegistrationShape.MultiService)
        {
            repository.As(typeof(IReadRepository<>));
        }

        _container = builder.Build();
    }

    [IterationCleanup]
    public void DisposeContainer() => _container?.Dispose();

    [Benchmark]
    public void FirstRequestsOnSeveralThreads()
    {
        var container = _container!;
        var threadCount = Threads;
        var threads = new Thread[threadCount];
        using var start = new Barrier(threadCount);

        for (var t = 0; t < threadCount; t++)
        {
            var first = t;
            threads[t] = new Thread(() =>
            {
                start.SignalAndWait();
                for (var i = first; i < HandlerCount; i += threadCount)
                {
                    using var request = container.BeginLifetimeScope();
                    request.Resolve(_handlerServices[i]);
                }
            });
            threads[t].Start();
        }

        foreach (var thread in threads)
        {
            thread.Join();
        }
    }

    public interface IHandler<T>
    {
    }

    public interface ILogger<T>
    {
    }

    public interface IRepository<T>
    {
    }

    public interface IReadRepository<T>
    {
    }

    public sealed class Clock
    {
    }

    public sealed class Logger<T> : ILogger<T>
    {
        public Logger(Clock clock)
        {
            Clock = clock;
        }

        public Clock Clock
        {
            get;
        }
    }

    public sealed class Repository<T> : IRepository<T>, IReadRepository<T>
    {
        public Repository(ILogger<T> logger)
        {
            Logger = logger;
        }

        public ILogger<T> Logger
        {
            get;
        }
    }

    public sealed class Handler<T> : IHandler<T>
    {
        public Handler(IRepository<T> repository, ILogger<T> logger, Clock clock)
        {
            Repository = repository;
            Logger = logger;
            Clock = clock;
        }

        public IRepository<T> Repository
        {
            get;
        }

        public ILogger<T> Logger
        {
            get;
        }

        public Clock Clock
        {
            get;
        }
    }
}
