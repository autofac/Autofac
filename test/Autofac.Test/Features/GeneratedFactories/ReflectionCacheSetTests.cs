// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Linq.Expressions;
using Autofac.Core;
using Autofac.Features.GeneratedFactories;

namespace Autofac.Test.Features.GeneratedFactories;

#pragma warning disable CS0618

public class ReflectionCacheSetTests
{
    private class A<T>
    {
        public T P
        {
            get; private set;
        }

        public delegate A<T> Factory(T p);

        public A(T p)
        {
            P = p;
        }
    }

    // #1461 — types used by the regression tests below.
    private class Dependency1461
    {
    }

    private record FuncConsumer1461(Func<Dependency1461> Factory);

    [Fact]
    public void FactoryDelegate_CompiledGeneratorCached_SiblingScopes()
    {
        // #1461: The compiled expression-tree generator for a given (delegateType, parameterMapping)
        // pair must be compiled exactly once and reused across sibling child scopes.
        var builder = new ContainerBuilder();
        builder.RegisterType<Dependency1461>();
        using var container = builder.Build();

        var cacheKey = (typeof(Func<Dependency1461>), Autofac.Features.GeneratedFactories.ParameterMapping.ByType);

        using var scope1 = container.BeginLifetimeScope(c => c.RegisterType<FuncConsumer1461>());
        scope1.Resolve<FuncConsumer1461>();

        // After the first resolve, the compiled generator must be present in the shared cache.
        var cache = ReflectionCacheSet.Shared.Internal.GeneratedFactoryServiceRegistrationGenerators;
        Assert.True(cache.ContainsKey(cacheKey));

        // Capture the cached delegate instance — sibling scopes must reuse the same compiled entry.
        Assert.True(cache.TryGetValue(cacheKey, out var cachedGeneratorAfterScope1));

        using var scope2 = container.BeginLifetimeScope(c => c.RegisterType<FuncConsumer1461>());
        scope2.Resolve<FuncConsumer1461>();

        using var scope3 = container.BeginLifetimeScope(c => c.RegisterType<FuncConsumer1461>());
        scope3.Resolve<FuncConsumer1461>();

        // The cached delegate for this key must be the same object reference after sibling scope
        // resolutions — proving no recompilation occurred for the already-cached key.
        Assert.True(cache.TryGetValue(cacheKey, out var cachedGeneratorAfterAllScopes));
        Assert.Same(cachedGeneratorAfterScope1, cachedGeneratorAfterAllScopes);
    }

    [Fact]
    public void FactoryDelegate_CompiledGeneratorCache_ClearedByReflectionCacheSetClear()
    {
        // #1461: The generated-factory caches must participate in ReflectionCacheSet.Clear()
        // so that types from collectible AssemblyLoadContexts can be fully unloaded.
        // Uses a fresh ReflectionCacheSet instance to avoid mutating process-global shared state.
        var set = new ReflectionCacheSet();

        var cache = set.Internal.GeneratedFactoryServiceRegistrationGenerators;
        var key = (typeof(Func<Dependency1461>), Autofac.Features.GeneratedFactories.ParameterMapping.ByType);
        cache[key] = null!;

        Assert.NotEmpty(cache);

        set.Clear();

        Assert.Empty(cache);
    }

    [Fact]
    public void FactoryDelegate_CompiledGeneratorCache_ClearedByReflectionCacheSetPredicateClear()
    {
        // #1461: The generated-factory caches must also participate in predicate-based
        // ReflectionCacheSet.Clear(predicate), which is the path taken when a collectible
        // AssemblyLoadContext is unloaded — only types belonging to the unloaded assembly
        // are removed, leaving unrelated entries intact.
        // Uses a fresh ReflectionCacheSet instance to avoid mutating process-global shared state.
        var set = new ReflectionCacheSet();

        var cache = set.Internal.GeneratedFactoryServiceRegistrationGenerators;
        var matchedKey = (typeof(Dependency1461), Autofac.Features.GeneratedFactories.ParameterMapping.ByType);
        var unmatchedKey = (typeof(FuncConsumer1461), Autofac.Features.GeneratedFactories.ParameterMapping.ByName);
        cache[matchedKey] = null!;
        cache[unmatchedKey] = null!;

        Assert.Equal(2, cache.Count);

        // Simulate assembly-unload predicate: only remove entries whose Type key is Dependency1461.
        set.Clear((member, _) => member == typeof(Dependency1461));

        Assert.False(cache.ContainsKey(matchedKey));
        Assert.True(cache.ContainsKey(unmatchedKey));
    }

    // .NET Framework has no expression interpreter, so it always emits IL and this check cannot apply there.
#if !NETFRAMEWORK
    [Fact]
    public void FactoryDelegate_CompiledGenerators()
    {
        // #1519: Mono full AOT (iOS) interprets expression trees and can only turn a lambda into a
        // delegate through precompiled thunks, which cover at most two reference-type parameters.
        // Any larger generator signature needs emitted IL and crashes there.
        var builder = new ContainerBuilder();
        builder.RegisterType<Dependency1461>();
        using var container = builder.Build();
        container.Resolve<Func<Dependency1461>>();
        _ = new FactoryGenerator(typeof(Func<Dependency1461>), new TypedService(typeof(Dependency1461)), ParameterMapping.Adaptive);

        var key = (typeof(Func<Dependency1461>), ParameterMapping.ByType);
        Assert.True(ReflectionCacheSet.Shared.Internal.GeneratedFactoryServiceOnlyGenerators.TryGetValue(key, out var serviceOnly));
        Assert.True(ReflectionCacheSet.Shared.Internal.GeneratedFactoryServiceRegistrationGenerators.TryGetValue(key, out var serviceRegistration));

        AssertInterpretableWithoutDynamicCode(serviceOnly.GetType());
        AssertInterpretableWithoutDynamicCode(serviceRegistration.GetType());
    }

    private static void AssertInterpretableWithoutDynamicCode(Type delegateType)
    {
        var parameters = delegateType.GetMethod("Invoke")!.GetParameters().Select(p => Expression.Parameter(p.ParameterType)).ToArray();
        Assert.All(parameters, p => Assert.False(p.Type.IsValueType, $"{p.Type} is a value type."));

        var interpreted = Expression.Lambda(delegateType, Expression.Default(typeof(Delegate)), parameters).Compile(preferInterpretation: true);

        // A precompiled thunk has a declaring type; an emitted DynamicMethod does not.
        Assert.NotNull(interpreted.Method.DeclaringType);
    }
#endif
}
