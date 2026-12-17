// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Runtime.Loader;

namespace Autofac.Benchmarks;

/// <summary>
/// Measures load context scopes created on several threads against a warm container, each looking
/// up services its parent does not register, as a plugin probing optional dependencies would.
/// </summary>
/// <remarks>
/// See https://github.com/autofac/Autofac/issues/1500. A load context scope queries its parent for
/// a service through a scope-isolated lookup, and the parent forgets a lookup that found nothing, so
/// each new scope asks the parent again. This is the steady-state path that initializes service
/// registrations in the parent, and so the one a registry-wide initialization lock can contend on
/// after warm-up.
/// </remarks>
public class LoadContextScopeLookupBenchmark
{
    private const int ScopesPerThread = 8;

    private const int LookupsPerScope = 16;

    private readonly AssemblyLoadContext _loadContext = new("LoadContextScopeLookupBenchmark", isCollectible: true);

    private IContainer? _container;

    private Type[] _missingServices = Array.Empty<Type>();

    [Params(1, 4, 16)]
    public int Threads
    {
        get; set;
    }

    [GlobalSetup]
    public void Setup()
    {
        _missingServices = typeof(object).Assembly.GetExportedTypes()
            .Where(t => t.IsClass && !t.IsAbstract && !t.ContainsGenericParameters && !t.IsByRefLike)
            .Take(LookupsPerScope)
            .Select(t => typeof(IOptionalDependency<>).MakeGenericType(t))
            .ToArray();

        var builder = new ContainerBuilder();
        builder.RegisterGeneric(typeof(Logger<>)).As(typeof(ILogger<>));
        builder.RegisterType<Host>().SingleInstance();
        _container = builder.Build();
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _container?.Dispose();
        _loadContext.Unload();
    }

    [Benchmark]
    public void ScopesProbeOptionalServicesOnSeveralThreads()
    {
        var container = _container!;
        var threadCount = Threads;
        var threads = new Thread[threadCount];
        using var start = new Barrier(threadCount);

        for (var t = 0; t < threadCount; t++)
        {
            threads[t] = new Thread(() =>
            {
                start.SignalAndWait();
                for (var s = 0; s < ScopesPerThread; s++)
                {
                    using var scope = container.BeginLoadContextLifetimeScope(_loadContext, b => b.RegisterType<Plugin>());
                    scope.Resolve<Plugin>();
                    foreach (var service in _missingServices)
                    {
                        scope.ResolveOptional(service);
                    }
                }
            });
            threads[t].Start();
        }

        foreach (var thread in threads)
        {
            thread.Join();
        }
    }

    public interface ILogger<T>
    {
    }

    public interface IOptionalDependency<T>
    {
    }

    public sealed class Logger<T> : ILogger<T>
    {
    }

    public sealed class Host
    {
    }

    public sealed class Plugin
    {
        public Plugin(Host host, ILogger<Plugin> logger)
        {
            Host = host;
            Logger = logger;
        }

        public Host Host
        {
            get;
        }

        public ILogger<Plugin> Logger
        {
            get;
        }
    }
}
