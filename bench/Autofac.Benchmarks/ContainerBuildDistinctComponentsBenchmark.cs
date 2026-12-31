// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Benchmarks;

/// <summary>
/// Measures building a container of distinct components, as an application does at startup, and resolving each once.
/// </summary>
/// <remarks>
/// <see cref="ContainerBuildBenchmark"/> registers one type many times, so it creates one constructor invoker. Here
/// every component is a different type, and the reflection caches for those types are cleared before each iteration,
/// so no build finds an invoker from an earlier one, and each first resolve creates one (#1558).
/// </remarks>
public class ContainerBuildDistinctComponentsBenchmark
{
    private Type[] _componentTypes = Array.Empty<Type>();

    private HashSet<Type> _componentTypeSet = new();

    [Params(100, 1000)]
    public int ComponentCount
    {
        get; set;
    }

    [GlobalSetup]
    public void Setup()
    {
        _componentTypes = DistinctComponentTypes(ComponentCount);
        _componentTypeSet = new HashSet<Type>(_componentTypes);
    }

    [IterationSetup]
    public void ClearReflectionCaches()
        => ReflectionCacheSet.Shared.Clear((member, _) => member switch
        {
            Type type => _componentTypeSet.Contains(type),
            _ => member?.DeclaringType is { } declaringType && _componentTypeSet.Contains(declaringType),
        });

    [Benchmark]
    public void Build()
    {
        using var container = BuildContainer();
        GC.KeepAlive(container);
    }

    [Benchmark]
    public void BuildAndResolveEach()
    {
        using var container = BuildContainer();

        foreach (var componentType in _componentTypes)
        {
            GC.KeepAlive(container.Resolve(componentType));
        }
    }

    /// <summary>
    /// Produces <paramref name="count"/> distinct closed <see cref="Component{T}"/> types.
    /// </summary>
    /// <param name="count">
    /// The number of distinct types to produce.
    /// </param>
    /// <returns>
    /// The distinct closed component types.
    /// </returns>
    private static Type[] DistinctComponentTypes(int count)
    {
        // Each pass wraps every type two ways, doubling the number of distinct types.
        //
        // For example, a count of 3 takes two passes, then keeps the first three:
        // [Seed]
        // [Left<Seed>, Right<Seed>]
        // [Left<Left<Seed>>, Right<Left<Seed>>, Left<Right<Seed>>, Right<Right<Seed>>]
        //
        // and yields:
        // [Component<Left<Left<Seed>>>, Component<Right<Left<Seed>>>, Component<Left<Right<Seed>>>]
        var arguments = new List<Type> { typeof(Seed) };
        while (arguments.Count < count)
        {
            arguments = arguments
                .SelectMany(t => new[] { typeof(Left<>).MakeGenericType(t), typeof(Right<>).MakeGenericType(t) })
                .ToList();
        }

        return arguments.Take(count).Select(t => typeof(Component<>).MakeGenericType(t)).ToArray();
    }

    private IContainer BuildContainer()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<Dependency1>().SingleInstance();
        builder.RegisterType<Dependency2>().SingleInstance();
        builder.RegisterType<Dependency3>().SingleInstance();

        foreach (var componentType in _componentTypes)
        {
            builder.RegisterType(componentType);
        }

        return builder.Build();
    }

    private sealed class Dependency1
    {
    }

    private sealed class Dependency2
    {
    }

    private sealed class Dependency3
    {
    }

    private sealed class Seed
    {
    }

    private sealed class Left<T>
    {
    }

    private sealed class Right<T>
    {
    }

    private sealed class Component<T>
    {
        public Component(Dependency1 dependency1, Dependency2 dependency2, Dependency3 dependency3)
        {
        }
    }
}
