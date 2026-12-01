// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Util.Cache;

namespace Autofac.Benchmarks;

/// <summary>
/// Measures container build for small, medium, and large numbers of distinct implementation
/// types whose assembly never references <c>[ServiceKey]</c>, with a cold <c>[ServiceKey]</c>
/// scan on every invocation.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Autofac.Core.Activators.Reflection.ReflectionActivator"/> asks once per type
/// whether its constructors or properties use <c>[ServiceKey]</c>, and caches the answer in
/// <see cref="ReflectionCacheSet.Shared"/>. <see cref="Build"/> clears only those caches, by
/// name, so each invocation repeats the scan while constructor delegates stay compiled. The
/// assembly-level cache name does not exist in versions without it; clearing it there creates
/// and clears an empty cache, so the same code runs against a baseline package.
/// </para>
/// <para>
/// Each type has a two-parameter constructor and two writable properties of its own, and all
/// of them share a base class with five writable properties, which is scanned once per build.
/// With the assembly-level guard, neither level's members are scanned. Steady-state
/// measurement understates the saving: a fresh process also pays for reading reflection
/// metadata the first time, which this benchmark pays only once. Compare against a baseline
/// package version using a command such as
/// <c>dotnet run -c Release --project bench/Autofac.Benchmarks -- --baseline-version 9.3.4
/// --filter *ContainerBuildServiceKeyScanBenchmark*</c>.
/// </para>
/// </remarks>
public class ContainerBuildServiceKeyScanBenchmark
{
    private static readonly string[] _serviceKeyCacheNames =
    {
        "ServiceKeyUsageByType",
        "ServiceKeyParameterAttributes",
        "ServiceKeyPropertyAttributes",
        "ServiceKeyReferenceByAssembly",
    };

    private Type[] _implementationTypes = Array.Empty<Type>();

    [Params(50, 500, 7000)]
    public int TypeCount
    {
        get; set;
    }

    [GlobalSetup]
    public void Setup()
    {
        _implementationTypes = DistinctComponentTypes(TypeCount);

        if (_implementationTypes.Distinct().Count() != TypeCount)
        {
            throw new InvalidOperationException("Implementation types are not distinct.");
        }
    }

    [Benchmark]
    public void Build()
    {
        ClearServiceKeyCaches();

        var builder = new ContainerBuilder();
        builder.RegisterType<Dependency>();

        foreach (var implementationType in _implementationTypes)
        {
            builder.RegisterType(implementationType);
        }

        using var container = builder.Build();
        GC.KeepAlive(container);
    }

    private static void ClearServiceKeyCaches()
    {
        foreach (var name in _serviceKeyCacheNames)
        {
            ReflectionCacheSet.Shared.GetOrCreateCache<IReflectionCache>(name, static _ => new ReflectionCacheDictionary<Type, bool>()).Clear();
        }
    }

    /// <summary>
    /// Produces <paramref name="count"/> distinct closed <see cref="Component{T}"/> types by
    /// encoding each index as a nesting of <see cref="Wrap{TA, TB}"/> over two markers.
    /// </summary>
    /// <param name="count">The number of distinct types to produce.</param>
    /// <returns>The distinct closed implementation types.</returns>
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

    private sealed class Zero
    {
    }

    private sealed class One
    {
    }

    private sealed class Wrap<TA, TB>
    {
    }

    private sealed class Dependency
    {
    }

    private class ComponentBase
    {
        public string? Name
        {
            get; set;
        }

        public string? Description
        {
            get; set;
        }

        public int Order
        {
            get; set;
        }

        public bool Enabled
        {
            get; set;
        }

        public object? Tag
        {
            get; set;
        }
    }

    private sealed class Component<T> : ComponentBase
    {
        public Component(Dependency first, Dependency second)
        {
            First = first;
            Second = second;
        }

        public Dependency First
        {
            get;
        }

        public Dependency Second
        {
            get;
        }

        public string? Category
        {
            get; set;
        }

        public int Priority
        {
            get; set;
        }
    }
}
