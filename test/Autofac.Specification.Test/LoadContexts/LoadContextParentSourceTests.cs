// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NET5_0_OR_GREATER
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using Autofac.Core;
using Autofac.Features.ResolveAnything;
using Autofac.Specification.Test.LoadContexts.Scenarios;

namespace Autofac.Specification.Test.LoadContexts;

public sealed class LoadContextParentSourceTests
{
    [Fact]
    public void CanUnloadAssemblyAfterResolvingAServiceTheAssemblyDefines()
    {
        using var container = new ContainerBuilder().Build();

        var loadContextRef = ResolveThroughAPluginService(container);

        WaitForUnload(loadContextRef);
    }

    [Fact]
    public void CanUnloadAssemblyAfterResolvingAServiceTheContainerDecorates()
    {
        var builder = new ContainerBuilder();
        builder.RegisterGenericDecorator(typeof(RepoDecorator<>), typeof(IRepo<>));
        using var container = builder.Build();

        var loadContextRef = ResolveDecoratedService(container);

        WaitForUnload(loadContextRef);
    }

    [Fact]
    public void CanUnloadAssemblyWhileAMatchingScopeAboveHoldsADecoratorTheContainerAdds()
    {
        // The decorator's matching-scope lifetime finds "host", above the load-context scope, but the
        // decorator of a plugin type is kept in the load-context scope.
        var builder = new ContainerBuilder();
        builder.RegisterGenericDecorator(typeof(RepoDecorator<>), typeof(IRepo<>), fromKey: "base").InstancePerMatchingLifetimeScope("host");
        using var container = builder.Build();
        using var host = container.BeginLifetimeScope("host");

        var loadContextRef = ResolveKeyedDecoratedService(host);

        WaitForUnload(loadContextRef);
    }

    [Fact]
    public void CanUnloadAssemblyWhileAMatchingScopeAboveStaysAlive()
    {
        // The container's matching-scope lifetime finds "host", above the load-context scope, but the
        // instance of a plugin type is kept in the load-context scope.
        var builder = new ContainerBuilder();
        builder.RegisterGeneric(typeof(Repo<>)).InstancePerMatchingLifetimeScope("host");
        using var container = builder.Build();
        using var host = container.BeginLifetimeScope("host");

        var loadContextRef = ResolveSharedInstance(host);

        WaitForUnload(loadContextRef);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CanUnloadAssemblyWhileAScopeAboveThatALifetimeFindsStaysAlive(bool lifetimeFindsRoot)
    {
        // A lifetime that inherits how the scope is found, or finds the root scope in its own way, would
        // otherwise keep the instance of a plugin type above the load-context scope.
        var builder = new ContainerBuilder();
        var registration = builder.RegisterGeneric(typeof(Repo<>));
        registration.RegistrationData.Lifetime = lifetimeFindsRoot ? new RootFindingLifetime() : new HostSubclassLifetime();
        registration.RegistrationData.Sharing = InstanceSharing.Shared;
        using var container = builder.Build();
        using var host = container.BeginLifetimeScope("host");

        var loadContextRef = ResolveSharedInstance(host);

        WaitForUnload(loadContextRef);
    }

    [Fact]
    public void ChildScopeRegistrationsAreCollectedWhileTheLoadContextScopeLives()
    {
        var builder = new ContainerBuilder();
        builder.RegisterGenericDecorator(typeof(RepoDecorator<>), typeof(IRepo<>), fromKey: "base").InstancePerMatchingLifetimeScope("request");
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext("test", isCollectible: true);
        var pluginType = LoadScenarioAssembly(loadContext).GetType("A.Service1")!;
        using var scope = container.BeginLoadContextLifetimeScope(loadContext, b => { });

        var instanceRef = ResolveInAChildScope(scope, pluginType);

        WaitForUnload(instanceRef);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ConcreteTypeSourceLookupDrainsAContainerOpenGenericSourceForAPluginTypedService(bool loadContextScope)
    {
        // The concrete-type source's lookup runs a nested pass in the container, which drains the
        // open-generic source, so the closed generic is provided once.
        var builder = new ContainerBuilder();
        builder.RegisterGeneric(typeof(Repo<>));
        builder.RegisterSource(new AnyConcreteTypeNotAlreadyRegisteredSource());
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext("test", isCollectible: true);
        var pluginType = LoadScenarioAssembly(loadContext).GetType("A.Service1")!;
        using var scope = BeginScope(container, loadContextScope, b => { }, loadContext);

        var repos = (System.Collections.IEnumerable)scope.Resolve(typeof(IEnumerable<>).MakeGenericType(typeof(Repo<>).MakeGenericType(pluginType)));

        Assert.Single(repos.Cast<object>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CustomLifetimeScopeBelowTheLoadContextScopeKeepsItsInstanceForAPluginTypedService(bool loadContextScope)
    {
        var lifetime = new ChildScopeLifetime();
        var builder = new ContainerBuilder();
        var registration = builder.RegisterGeneric(typeof(NeedsMarker<>));
        registration.RegistrationData.Lifetime = lifetime;
        registration.RegistrationData.Sharing = InstanceSharing.Shared;
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext("test", isCollectible: true);
        var type = typeof(NeedsMarker<>).MakeGenericType(LoadScenarioAssembly(loadContext).GetType("A.Service1")!);
        using var scope = BeginScope(container, loadContextScope, b => { }, loadContext);
        using var lifetimeDisposer = lifetime;

        Assert.Same(scope.Resolve(type), scope.Resolve(type));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CustomMatchingLifetimeDecidesTheScopeForAPluginTypedService(bool loadContextScope)
    {
        var builder = new ContainerBuilder();
        var registration = builder.RegisterGeneric(typeof(Repo<>));
        registration.RegistrationData.Lifetime = new OwnScopeLifetime();
        registration.RegistrationData.Sharing = InstanceSharing.Shared;
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext("test", isCollectible: true);
        var repoType = typeof(Repo<>).MakeGenericType(LoadScenarioAssembly(loadContext).GetType("A.Service1")!);
        using var scope = BeginScope(container, loadContextScope, b => { }, loadContext);
        using var child = scope.BeginLifetimeScope();

        Assert.Same(scope.Resolve(repoType), scope.Resolve(repoType));
        Assert.NotSame(scope.Resolve(repoType), child.Resolve(repoType));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FailedSourceLookupContinuesWithTheRemainingContainerSourcesForAPluginTypedService(bool loadContextScope)
    {
        var builder = new ContainerBuilder();
        builder.RegisterSource(new ThrowForLoadedTypeSource());
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext("test", isCollectible: true);
        var collectionType = typeof(IEnumerable<>).MakeGenericType(LoadScenarioAssembly(loadContext).GetType("A.Service1")!);
        using var scope = BeginScope(container, loadContextScope, b => { }, loadContext);

        Assert.Throws<InvalidOperationException>(() => scope.IsRegistered(collectionType));

        Assert.True(scope.IsRegistered(collectionType));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MatchingScopeInsideTheScopeGetsTheInstanceOfAPluginTypedService(bool loadContextScope)
    {
        var builder = new ContainerBuilder();
        builder.RegisterGeneric(typeof(Repo<>)).InstancePerMatchingLifetimeScope("inner");
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext("test", isCollectible: true);
        var repoType = typeof(Repo<>).MakeGenericType(LoadScenarioAssembly(loadContext).GetType("A.Service1")!);
        using var scope = BeginScope(container, loadContextScope, b => { }, loadContext);
        using var first = scope.BeginLifetimeScope("inner");
        using var second = scope.BeginLifetimeScope("inner");
        using var belowFirst = first.BeginLifetimeScope();

        Assert.Same(first.Resolve(repoType), belowFirst.Resolve(repoType));
        Assert.Same(first.Resolve(repoType), first.Resolve(repoType));
        Assert.NotSame(first.Resolve(repoType), second.Resolve(repoType));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void MiddlewareSourceAfterOneThatThrewKeepsTheEarlierMiddlewareForAPluginTypedService(bool loadContextScope)
    {
        // The source before the one that threw isn't asked again, and keeps its middleware.
        var loadContext = new AssemblyLoadContext("test", isCollectible: true);
        var pluginType = LoadScenarioAssembly(loadContext).GetType("A.Service1")!;
        var first = new AddOnceMiddlewareSource(pluginType);
        var builder = new ContainerBuilder();
        builder.RegisterServiceMiddlewareSource(first);
        builder.RegisterServiceMiddlewareSource(new ThrowOnceMiddlewareSource(pluginType));
        using var container = builder.Build();
        using var scope = BeginScope(container, loadContextScope, b => b.RegisterType(pluginType), loadContext);

        Assert.Throws<InvalidOperationException>(() => scope.Resolve(pluginType));
        scope.Resolve(pluginType);

        Assert.Equal(1, first.Calls);
        Assert.Equal(1, first.Runs);
    }

    [Fact]
    public void MiddlewareSourcesAllRunWhenAnEarlierOneLooksTheServiceUpInTheContainer()
    {
        var loadContext = new AssemblyLoadContext("test", isCollectible: true);
        var pluginType = LoadScenarioAssembly(loadContext).GetType("A.Service1")!;
        var first = new ContainerLookupMiddlewareSource(pluginType);
        var second = new ContainerLookupMiddlewareSource(pluginType);
        var builder = new ContainerBuilder();
        builder.RegisterServiceMiddlewareSource(first);
        builder.RegisterServiceMiddlewareSource(second);
        using var container = builder.Build();
        first.Container = container;
        using var scope = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType(pluginType));

        scope.Resolve(pluginType);

        Assert.Equal(1, first.Runs);
        Assert.Equal(1, second.Runs);
    }

    [Fact]
    public void NestedLoadContextScopesForOneContextShareADecoratorTheContainerAdds()
    {
        var builder = new ContainerBuilder();
        builder.RegisterGenericDecorator(typeof(RepoDecorator<>), typeof(IRepo<>), fromKey: "base").InstancePerMatchingLifetimeScope("host");
        using var container = builder.Build();
        using var host = container.BeginLifetimeScope("host");
        var loadContext = new AssemblyLoadContext("test", isCollectible: true);
        var pluginType = LoadScenarioAssembly(loadContext).GetType("A.Service1")!;
        var repoType = typeof(IRepo<>).MakeGenericType(pluginType);
        using var outer = host.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType(typeof(FirstRepo<>).MakeGenericType(pluginType)).Keyed("base", repoType));
        using var first = outer.BeginLoadContextLifetimeScope(loadContext, b => { });
        using var second = outer.BeginLoadContextLifetimeScope(loadContext, b => { });

        Assert.Same(first.Resolve(repoType), second.Resolve(repoType));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NoMatchingScopeThrowsForAPluginTypedService(bool loadContextScope)
    {
        var builder = new ContainerBuilder();
        builder.RegisterGeneric(typeof(Repo<>)).InstancePerMatchingLifetimeScope("host");
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext("test", isCollectible: true);
        var repoType = typeof(Repo<>).MakeGenericType(LoadScenarioAssembly(loadContext).GetType("A.Service1")!);
        using var scope = BeginScope(container, loadContextScope, b => { }, loadContext);

        Assert.Throws<DependencyResolutionException>(() => scope.Resolve(repoType));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OpenGenericRegistrationsKeepTheirOrderAndDefaultUnderAConfiguredChildScope(bool loadContextScope)
    {
        // The registrations come from the container and the child scope, and the scope asks both.
        var builder = new ContainerBuilder();
        builder.RegisterGeneric(typeof(FirstRepo<>)).As(typeof(IRepo<>));
        using var container = builder.Build();
        using var child = container.BeginLifetimeScope(b => b.RegisterGeneric(typeof(SecondRepo<>)).As(typeof(IRepo<>)));
        var loadContext = new AssemblyLoadContext("test", isCollectible: true);
        var repoType = typeof(IRepo<>).MakeGenericType(LoadScenarioAssembly(loadContext).GetType("A.Service1")!);
        using var scope = BeginScope(child, loadContextScope, b => { }, loadContext);

        var all = ((System.Collections.IEnumerable)scope.Resolve(typeof(IEnumerable<>).MakeGenericType(repoType))).Cast<object>().Select(r => r.GetType().GetGenericTypeDefinition()).ToArray();

        Assert.Equal(new[] { typeof(FirstRepo<>), typeof(SecondRepo<>) }, all);
        Assert.Equal(typeof(SecondRepo<>), scope.Resolve(repoType).GetType().GetGenericTypeDefinition());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ServicesSharingARegistrationShareAMatchingScopeInstanceForAPluginTypedService(bool loadContextScope)
    {
        var builder = new ContainerBuilder();
        builder.RegisterGeneric(typeof(BothRepos<>)).As(typeof(IFirstRepo<>), typeof(ISecondRepo<>)).InstancePerMatchingLifetimeScope("host");
        using var container = builder.Build();
        using var host = container.BeginLifetimeScope("host");
        var loadContext = new AssemblyLoadContext("test", isCollectible: true);
        var pluginType = LoadScenarioAssembly(loadContext).GetType("A.Service1")!;
        using var scope = BeginScope(host, loadContextScope, b => { }, loadContext);

        Assert.Same(scope.Resolve(typeof(IFirstRepo<>).MakeGenericType(pluginType)), scope.Resolve(typeof(ISecondRepo<>).MakeGenericType(pluginType)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SourceRegisteredAtTwoLevelsGivesAnInstanceForEachForAPluginTypedService(bool loadContextScope)
    {
        var source = new PerAccessorSingletonSource();
        var builder = new ContainerBuilder();
        builder.RegisterSource(source);
        using var container = builder.Build();
        using var child = container.BeginLifetimeScope(b => b.RegisterSource(source));
        var loadContext = new AssemblyLoadContext("test", isCollectible: true);
        var repoType = typeof(Repo<>).MakeGenericType(LoadScenarioAssembly(loadContext).GetType("A.Service1")!);
        using var scope = BeginScope(child, loadContextScope, b => { }, loadContext);

        var repos = ((System.Collections.IEnumerable)scope.Resolve(typeof(IEnumerable<>).MakeGenericType(repoType))).Cast<object>().ToArray();

        Assert.Equal(2, repos.Distinct(ReferenceEqualityComparer.Instance).Count());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SourceRegisteredAtTwoLevelsGivesAnInstanceForEachWhenItComparesAccessors(bool loadContextScope)
    {
        var source = new PerAccessorDictionarySource();
        var builder = new ContainerBuilder();
        builder.RegisterSource(source);
        using var container = builder.Build();
        using var child = container.BeginLifetimeScope(b => b.RegisterSource(source));
        var loadContext = new AssemblyLoadContext("test", isCollectible: true);
        var repoType = typeof(Repo<>).MakeGenericType(LoadScenarioAssembly(loadContext).GetType("A.Service1")!);
        using var scope = BeginScope(child, loadContextScope, b => { }, loadContext);

        var repos = ((System.Collections.IEnumerable)scope.Resolve(typeof(IEnumerable<>).MakeGenericType(repoType))).Cast<object>().ToArray();

        Assert.Equal(2, repos.Distinct(ReferenceEqualityComparer.Instance).Count());
    }

    private static ILifetimeScope BeginScope(ILifetimeScope parent, bool loadContextScope, Action<ContainerBuilder> configure, AssemblyLoadContext loadContext)
    {
        return loadContextScope
            ? parent.BeginLoadContextLifetimeScope(loadContext, configure)
            : parent.BeginLifetimeScope(configure);
    }

    private static Assembly LoadScenarioAssembly(AssemblyLoadContext loadContext)
    {
        var currentAssembly = Assembly.GetExecutingAssembly();
        var thisAssemblyPath = currentAssembly.Location;

        // Replace the project/assembly name in the path; this makes sure we use the same dotnet sdk and configuration
        // as this assembly.
        var newAssemblyPath = thisAssemblyPath.Replace(currentAssembly.GetName().Name!, "Autofac.Test.Scenarios.LoadContext", StringComparison.Ordinal);

        return loadContext.LoadFromAssemblyPath(newAssemblyPath);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference ResolveDecoratedService(ILifetimeScope container)
    {
        var loadContext = new AssemblyLoadContext("test", isCollectible: true);
        var pluginType = LoadScenarioAssembly(loadContext).GetType("A.Service1")!;
        var repoType = typeof(IRepo<>).MakeGenericType(pluginType);

        using (var scope = container.BeginLoadContextLifetimeScope(
            loadContext,
            b => b.RegisterType(typeof(FirstRepo<>).MakeGenericType(pluginType)).As(repoType)))
        {
            Assert.IsType(typeof(RepoDecorator<>).MakeGenericType(pluginType), scope.Resolve(repoType));
        }

        loadContext.Unload();
        return new WeakReference(loadContext);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference ResolveInAChildScope(ILifetimeScope scope, Type pluginType)
    {
        var repoType = typeof(IRepo<>).MakeGenericType(pluginType);
        var instance = Activator.CreateInstance(typeof(FirstRepo<>).MakeGenericType(pluginType))!;

        using (var child = scope.BeginLifetimeScope("request", b => b.RegisterInstance(instance).Keyed("base", repoType)))
        {
            Assert.IsType(typeof(RepoDecorator<>).MakeGenericType(pluginType), child.Resolve(repoType));
        }

        return new WeakReference(instance);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference ResolveKeyedDecoratedService(ILifetimeScope host)
    {
        var loadContext = new AssemblyLoadContext("test", isCollectible: true);
        var pluginType = LoadScenarioAssembly(loadContext).GetType("A.Service1")!;
        var repoType = typeof(IRepo<>).MakeGenericType(pluginType);

        using (var scope = host.BeginLoadContextLifetimeScope(
            loadContext,
            b => b.RegisterType(typeof(FirstRepo<>).MakeGenericType(pluginType)).Keyed("base", repoType)))
        {
            Assert.IsType(typeof(RepoDecorator<>).MakeGenericType(pluginType), scope.Resolve(repoType));
        }

        loadContext.Unload();
        return new WeakReference(loadContext);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference ResolveSharedInstance(ILifetimeScope host)
    {
        var loadContext = new AssemblyLoadContext("test", isCollectible: true);
        var repoType = typeof(Repo<>).MakeGenericType(LoadScenarioAssembly(loadContext).GetType("A.Service1")!);

        using (var scope = host.BeginLoadContextLifetimeScope(loadContext, b => { }))
        using (var child = scope.BeginLifetimeScope())
        {
            var instance = scope.Resolve(repoType);
            Assert.Same(instance, scope.Resolve(repoType));
            Assert.Same(instance, child.Resolve(repoType));
        }

        loadContext.Unload();
        return new WeakReference(loadContext);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference ResolveThroughAPluginService(ILifetimeScope container)
    {
        var loadContext = new AssemblyLoadContext("test", isCollectible: true);
        var service = (Service)Activator.CreateInstance(LoadScenarioAssembly(loadContext).GetType("A.PluginService")!)!;
        var instance = new object();

        using (var scope = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterInstance(instance).As(service)))
        {
            Assert.Same(instance, scope.ResolveService(service));
        }

        loadContext.Unload();
        return new WeakReference(loadContext);
    }

    private static void WaitForUnload(WeakReference loadContextRef)
    {
        using var timeoutSource = new CancellationTokenSource(TimeSpan.FromSeconds(5));

        // Monitor the generated reference to the assembly load context to make sure it finishes cleanup.
        while (loadContextRef.IsAlive)
        {
            timeoutSource.Token.ThrowIfCancellationRequested();

            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
    }
}

#endif
