// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Benchmarks;

/// <summary>
/// Builds a container, and begins a child scope, that each have a startable component, an
/// auto-activated component and a build callback to run.
/// </summary>
public class StartupComponentsBenchmark
{
    private readonly IContainer _container = new ContainerBuilder().Build();

    private readonly IContainer _containerWithInstances = BuildContainerWithInstances();

    [Benchmark]
    public void BuildContainer()
    {
        var builder = new ContainerBuilder();
        Register(builder);

        using var container = builder.Build();
        GC.KeepAlive(container);
    }

    [Benchmark]
    public void BeginChildScope()
    {
        using var scope = _container.BeginLifetimeScope(Register);
        GC.KeepAlive(scope);
    }

    [Benchmark]
    public void BeginChildScopeUnderInstances()
    {
        using var scope = _containerWithInstances.BeginLifetimeScope(Register);
        GC.KeepAlive(scope);
    }

    // Issue #1554: Every instance is auto-activated. About as many as an ASP.NET Core app with MVC registers.
    private static IContainer BuildContainerWithInstances()
    {
        var builder = new ContainerBuilder();
        for (var i = 0; i < 35; i++)
        {
            builder.RegisterInstance(new object());
        }

        return builder.Build();
    }

    private static void Register(ContainerBuilder builder)
    {
        builder.RegisterType<Startable>().As<IStartable>();
        builder.RegisterType<AutoActivated>().AutoActivate();
        builder.RegisterBuildCallback(scope => { });
    }

    private sealed class Startable : IStartable
    {
        public void Start()
        {
        }
    }

    private sealed class AutoActivated
    {
    }
}
