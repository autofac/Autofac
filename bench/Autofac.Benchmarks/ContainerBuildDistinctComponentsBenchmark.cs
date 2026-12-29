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
/// so every build creates an invoker for each constructor (#1558).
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
    /// Produces <paramref name="count"/> distinct closed <see cref="Component{T}"/> types by encoding each index as a
    /// nesting of <see cref="Wrap{TA, TB}"/> over two markers.
    /// </summary>
    /// <param name="count">
    /// The number of distinct types to produce.
    /// </param>
    /// <returns>
    /// The distinct closed component types.
    /// </returns>
    private static Type[] DistinctComponentTypes(int count)
    {
        var bits = 1;
        while (1 << bits < count)
        {
            bits++;
        }

        var types = new Type[count];

        for (var i = 0; i < count; i++)
        {
            var argument = typeof(Zero);

            for (var bit = 0; bit < bits; bit++)
            {
                argument = typeof(Wrap<,>).MakeGenericType(argument, ((i >> bit) & 1) == 1 ? typeof(One) : typeof(Zero));
            }

            types[i] = typeof(Component<>).MakeGenericType(argument);
        }

        return types;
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

    private sealed class Zero
    {
    }

    private sealed class One
    {
    }

    private sealed class Wrap<TA, TB>
    {
    }

    private sealed class Component<T>
    {
        public Component(Dependency1 dependency1, Dependency2 dependency2, Dependency3 dependency3)
        {
        }
    }
}
