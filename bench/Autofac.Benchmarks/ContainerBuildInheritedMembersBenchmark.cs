// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Reflection;
using Autofac.Core;
using Autofac.Util.Cache;

namespace Autofac.Benchmarks;

/// <summary>
/// Measures container build (registration) time for many <em>distinct</em> implementation
/// types that <em>share a base class</em> exposing many inherited writable properties.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Autofac.Core.Activators.Reflection.ReflectionActivator"/> scans each
/// implementation type for <c>[ServiceKey]</c> on constructor parameters and properties.
/// Scanning <em>inherited</em> members from the derived type yields
/// <see cref="System.Reflection.PropertyInfo"/> objects whose <c>ReflectedType</c> is the
/// derived type, so a per-member attribute cache misses on every (derived type x inherited
/// member) pair - O(types x inherited members) of attribute reflection during registration.
/// Scanning declared-only members per type and recursing into the base type collapses that
/// to O(distinct declared members).
/// </para>
/// <para>
/// This benchmark exists because <see cref="ContainerBuildBenchmark"/> cannot detect that
/// cost: it registers a single sealed type with no properties and no base class, so there
/// are no inherited members to rescan, and the per-type memoization makes the scan a one-off
/// regardless of registration count. The two <c>TypeCount</c> values are the point of this
/// benchmark - a regression shows up as super-linear growth between them.
/// </para>
/// <para>
/// No <c>[ServiceKey]</c> attribute appears anywhere below, so on <c>NET</c> targets Autofac
/// would rule out this assembly from its metadata and skip the scan entirely. <see cref="Build"/>
/// marks the assembly as possibly using the attribute, so the scan still runs, as it does for an
/// application assembly that uses <c>[ServiceKey]</c> somewhere.
/// </para>
/// </remarks>
public class ContainerBuildInheritedMembersBenchmark
{
    private const int InheritedPropertyCount = 20;

    private Type[] _implementationTypes = Array.Empty<Type>();

    [Params(250, 1000)]
    public int TypeCount
    {
        get; set;
    }

    [GlobalSetup]
    public void Setup()
    {
        _implementationTypes = DistinctDerivedTypes(TypeCount);

        // Guard the fixture itself: the benchmark is only meaningful while the registered
        // types really are distinct and really do inherit a wide set of writable properties.
        if (_implementationTypes.Distinct().Count() != TypeCount)
        {
            throw new InvalidOperationException("Implementation types are not distinct.");
        }

        var writableInheritedProperties = typeof(WideBase).GetProperties().Count(property => property.CanWrite);
        if (writableInheritedProperties != InheritedPropertyCount)
        {
            throw new InvalidOperationException(
                $"Expected {InheritedPropertyCount} writable properties on {nameof(WideBase)} but found {writableInheritedProperties}.");
        }
    }

    [Benchmark]
    public void Build()
    {
        // The [ServiceKey] scan caches live in the process-wide ReflectionCacheSet.Shared and
        // are not cleared on container build (their usage includes resolution), so without
        // this reset only the first invocation would scan anything and BenchmarkDotNet's
        // steady-state measurement would report a warm no-op. Clearing here - rather than in
        // an [IterationSetup], which would require [InvocationCount(1)] and yields a
        // multimodal, high-variance distribution - keeps the reset inside the measured region
        // whatever invocation count BenchmarkDotNet picks. The clear itself is proportional to
        // the entries this benchmark created, and is negligible next to the scan it forces.
        ReflectionCacheSet.Shared.Clear();

        // Releases without the per-assembly guard create and ignore this cache.
        ReflectionCacheSet.Shared.GetOrCreateCache<ReflectionCacheAssemblyDictionary<Assembly, bool>>("ServiceKeyReferenceByAssembly")[typeof(WideBase).Assembly] = true;

        var builder = new ContainerBuilder();

        foreach (var implementationType in _implementationTypes)
        {
            builder.RegisterType(implementationType);
        }

        using var container = builder.Build();
        GC.KeepAlive(container);
    }

    /// <summary>
    /// Produces <paramref name="count"/> distinct closed <see cref="Derived{T}"/> types, all inheriting <see cref="WideBase"/>.
    /// </summary>
    /// <param name="count">
    /// The number of distinct types to produce.
    /// </param>
    /// <returns>
    /// The distinct closed implementation types.
    /// </returns>
    private static Type[] DistinctDerivedTypes(int count)
    {
        // Each pass wraps every type two ways, doubling the number of distinct types.
        //
        // For example, a count of 3 takes two passes, then keeps the first three:
        // [Seed]
        // [Left<Seed>, Right<Seed>]
        // [Left<Left<Seed>>, Right<Left<Seed>>, Left<Right<Seed>>, Right<Right<Seed>>]
        //
        // and yields:
        // [Derived<Left<Left<Seed>>>, Derived<Right<Left<Seed>>>, Derived<Left<Right<Seed>>>]
        var arguments = new List<Type> { typeof(Seed) };
        while (arguments.Count < count)
        {
            arguments = arguments
                .SelectMany(t => new[] { typeof(Left<>).MakeGenericType(t), typeof(Right<>).MakeGenericType(t) })
                .ToList();
        }

        return arguments.Take(count).Select(t => typeof(Derived<>).MakeGenericType(t)).ToArray();
    }

    /// <summary>
    /// Stands in for a framework or domain base class with many injectable properties; every
    /// registered type inherits these writable members.
    /// </summary>
    private class WideBase
    {
        public string? Property01
        {
            get; set;
        }

        public string? Property02
        {
            get; set;
        }

        public string? Property03
        {
            get; set;
        }

        public string? Property04
        {
            get; set;
        }

        public string? Property05
        {
            get; set;
        }

        public string? Property06
        {
            get; set;
        }

        public string? Property07
        {
            get; set;
        }

        public string? Property08
        {
            get; set;
        }

        public string? Property09
        {
            get; set;
        }

        public string? Property10
        {
            get; set;
        }

        public string? Property11
        {
            get; set;
        }

        public string? Property12
        {
            get; set;
        }

        public string? Property13
        {
            get; set;
        }

        public string? Property14
        {
            get; set;
        }

        public string? Property15
        {
            get; set;
        }

        public string? Property16
        {
            get; set;
        }

        public string? Property17
        {
            get; set;
        }

        public string? Property18
        {
            get; set;
        }

        public string? Property19
        {
            get; set;
        }

        public string? Property20
        {
            get; set;
        }
    }

    /// <summary>
    /// The registered implementation type. Declares no members of its own, so all of
    /// <see cref="WideBase"/>'s properties reach it by inheritance.
    /// </summary>
    /// <typeparam name="T">Marker type argument that makes each closed type distinct.</typeparam>
    private sealed class Derived<T> : WideBase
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
}
