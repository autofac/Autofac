// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NET5_0_OR_GREATER
using System.Reflection;
using System.Runtime.Loader;
using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Registration;
using Autofac.Core.Resolving.Pipeline;
using Autofac.Features.Metadata;
using Autofac.Features.OwnedInstances;
using Autofac.Features.ResolveAnything;
using Autofac.Features.Variance;
using Autofac.Specification.Test.LoadContexts.Scenarios;

namespace Autofac.Specification.Test.LoadContexts;

public class LoadContextScopeTests
{
    [Fact]
    public void CanLoadInstanceOfAssemblyAndUnloadItAfterLifetimeScopeEndingInModule()
    {
        var builder = new ContainerBuilder();

        using var rootContainer = builder.Build();

        var callbackInvoked = false;

        LoadAssemblyAndTest(
            rootContainer,
            out var loadContextRef,
            (builder, assembly) =>
            {
                Action invoke = () => { callbackInvoked = true; };

                var module = Activator.CreateInstance(assembly.GetType("A.LifetimeScopeEndingModule")!, invoke) as IModule;
                Assert.NotNull(module);
                builder.RegisterModule(module);
            },
            (scope, loadContext, assembly) =>
            {
                var serviceType = assembly.GetType("A.Service1")!;

                var instance = scope.Resolve(serviceType);

                Assert.Contains(instance.GetType().Assembly, loadContext.Assemblies);
            });

        WaitForUnload(loadContextRef);

        Assert.True(callbackInvoked);
    }

    [Fact]
    public void CanLoadInstanceOfAssemblyAndUnloadItAfterOnActivatedInModule()
    {
        var builder = new ContainerBuilder();

        using var rootContainer = builder.Build();

        LoadAssemblyAndTest(
            rootContainer,
            out var loadContextRef,
            (builder, assembly) =>
            {
                var module = Activator.CreateInstance(assembly.GetType("A.OnActivatedModule")!, 100) as IModule;
                Assert.NotNull(module);
                builder.RegisterModule(module);
            },
            (scope, loadContext, assembly) =>
            {
                var serviceType = assembly.GetType("A.Service1")!;

                var instance = scope.Resolve(serviceType);

                Assert.Contains(instance.GetType().Assembly, loadContext.Assemblies);

                var valueProp = serviceType.GetProperty("Value")!;

                Assert.Equal(100, valueProp.GetValue(instance));
            });

        WaitForUnload(loadContextRef);
    }

    [Fact]
    public void CanLoadInstanceOfAssemblyAndUnloadItAfterResolvingThroughRegistrationSource()
    {
        var builder = new ContainerBuilder();

        builder.RegisterSource(new AnyConcreteTypeNotAlreadyRegisteredSource());

        using var rootContainer = builder.Build();

        LoadAssemblyAndTest(
            rootContainer,
            out var loadContextRef,
            (builder, assembly) => { },
            (scope, loadContext, assembly) =>
            {
                var instance = scope.Resolve(assembly.GetType("A.Service1")!);

                Assert.Contains(instance.GetType().Assembly, loadContext.Assemblies);
            });

        WaitForUnload(loadContextRef);
    }

    [Fact]
    public void CanLoadInstanceOfOpenGenericAndUnloadIt()
    {
        using var rootContainer = new ContainerBuilder().Build();

        LoadAssemblyAndTest(
            rootContainer,
            out var loadContextRef,
            (builder, assembly) => builder
                .RegisterGeneric(assembly.GetType("A.OpenGenericService`1")!)
                .As(assembly.GetType("A.IOpenGenericService`1")!),
            (scope, loadContext, assembly) =>
            {
                var serviceType = assembly.GetType("A.IOpenGenericService`1")!.MakeGenericType(assembly.GetType("A.Service1")!);

                var instance = scope.Resolve(serviceType);

                Assert.Equal(assembly.GetType("A.OpenGenericService`1")!.MakeGenericType(assembly.GetType("A.Service1")!), instance.GetType());
                Assert.Contains(instance.GetType().Assembly, loadContext.Assemblies);
            });

        WaitForUnload(loadContextRef);
    }

    [Fact]
    public void CanLoadInstanceOfScanAssemblyAndUnloadIt()
    {
        using var rootContainer = new ContainerBuilder().Build();

        LoadAssemblyAndTest(
            rootContainer,
            out var loadContextRef,
            (builder, assembly) => builder.RegisterAssemblyTypes(assembly),
            (scope, loadContext, assembly) =>
            {
                var instance = scope.Resolve(assembly.GetType("A.Service1")!);

                Assert.Contains(instance.GetType().Assembly, loadContext.Assemblies);
            });

        WaitForUnload(loadContextRef);
    }

    [Fact]
    public void CanLoadInstanceOfScanAssemblyAndUnloadItAfterEnumerable()
    {
        var builder = new ContainerBuilder();

        using var rootContainer = builder.Build();

        LoadAssemblyAndTest(
            rootContainer,
            out var loadContextRef,
            (builder, assembly) => builder.RegisterType(assembly.GetType("A.Service1")!),
            (scope, loadContext, assembly) =>
            {
                var genericEnumerable = typeof(IEnumerable<>).MakeGenericType(assembly.GetType("A.Service1")!);

                var resolved = (IEnumerable<object>)scope.Resolve(genericEnumerable);

                var item = Assert.Single(resolved);
                Assert.Equal(item.GetType(), assembly.GetType("A.Service1"));
                Assert.Contains(item.GetType().Assembly, loadContext.Assemblies);
            });

        WaitForUnload(loadContextRef);
    }

    [Fact]
    public void CanUnloadAssemblyAfterAContainerSourceLooksUpItsType()
    {
        // Issue #1552: a container source that looks up the loaded type mustn't leave the container
        // holding it. The scope runs the source itself, so the lookup finds the scope's registration.
        var builder = new ContainerBuilder();
        builder.RegisterSource(new LookUpElementSource());
        using var rootContainer = builder.Build();

        LoadAssemblyAndTest(
            rootContainer,
            out var loadContextRef,
            (builder, assembly) => builder.RegisterType(assembly.GetType("A.Service1")!),
            (scope, loadContext, assembly) => Assert.True(scope.IsRegistered(typeof(List<>).MakeGenericType(assembly.GetType("A.Service1")!))));

        WaitForUnload(loadContextRef);
    }

    [Fact]
    public void CanUnloadAssemblyAfterAContainerSourceThrowsForItsType()
    {
        // Issue #1500: a load-context scope's failed lookup of the container must not leave the
        // container holding the loaded type.
        var builder = new ContainerBuilder();
        builder.RegisterSource(new ThrowForLoadedTypeSource());
        using var rootContainer = builder.Build();

        LoadAssemblyAndTest(
            rootContainer,
            out var loadContextRef,
            (builder, assembly) => { },
            (scope, loadContext, assembly) =>
            {
                var serviceType = typeof(IEnumerable<>).MakeGenericType(assembly.GetType("A.Service1")!);

                Assert.Throws<InvalidOperationException>(() => scope.IsRegistered(serviceType));
            });

        WaitForUnload(loadContextRef);
    }

    [Fact]
    public void CanUnloadAssemblyAfterResolvingACollectionFromALoadContextScopeUnderAConfiguredChildScope()
    {
        // Issue #1551.
        using var rootContainer = new ContainerBuilder().Build();
        using var child = rootContainer.BeginLifetimeScope(b => { });

        LoadAssemblyAndTest(
            child,
            out var loadContextRef,
            (builder, assembly) => builder.RegisterType(assembly.GetType("A.Service1")!),
            (scope, loadContext, assembly) =>
            {
                var serviceType = typeof(IEnumerable<>).MakeGenericType(assembly.GetType("A.Service1")!);

                Assert.Single((IEnumerable<object>)scope.Resolve(serviceType));
            });

        WaitForUnload(loadContextRef);
    }

    [Fact]
    public void CanUnloadAssemblyAfterResolvingAContainerOpenGenericOfItsType()
    {
        // Issue #1542: the container's open generic closed over the loaded type mustn't leave the
        // container holding it.
        var builder = new ContainerBuilder();
        builder.RegisterGeneric(typeof(Repo<>));
        using var rootContainer = builder.Build();

        LoadAssemblyAndTest(
            rootContainer,
            out var loadContextRef,
            (builder, assembly) => builder.RegisterType(assembly.GetType("A.Service1")!),
            (scope, loadContext, assembly) =>
            {
                var repoType = typeof(Repo<>).MakeGenericType(assembly.GetType("A.Service1")!);

                Assert.IsType(repoType, scope.Resolve(repoType));
            });

        WaitForUnload(loadContextRef);
    }

    [Fact]
    public void CanUnloadAssemblyAfterResolvingAContravariantServiceOfItsType()
    {
        // Issue #1552: the container's contravariant source adapts a handler of a base type to the loaded
        // type, and mustn't keep that.
        var builder = new ContainerBuilder();
        builder.RegisterSource(new ContravariantRegistrationSource());
        builder.RegisterType<ObjectHandler>().As<IHandler<object>>();
        using var rootContainer = builder.Build();

        LoadAssemblyAndTest(
            rootContainer,
            out var loadContextRef,
            (builder, assembly) => builder.RegisterType(assembly.GetType("A.Service1")!),
            (scope, loadContext, assembly) =>
            {
                var handlers = (IEnumerable<object>)scope.Resolve(typeof(IEnumerable<>).MakeGenericType(typeof(IHandler<>).MakeGenericType(assembly.GetType("A.Service1")!)));

                Assert.IsType<ObjectHandler>(Assert.Single(handlers));
            });

        WaitForUnload(loadContextRef);
    }

    [Theory]
    [InlineData(typeof(Func<>))]
    [InlineData(typeof(Lazy<>))]
    [InlineData(typeof(Meta<>))]
    [InlineData(typeof(Owned<>))]
    public void CanUnloadAssemblyAfterResolvingAnAdapterOfItsType(Type adapter)
    {
        // Issue #1552: the container's adapter looks up the loaded type, and mustn't keep it.
        using var rootContainer = new ContainerBuilder().Build();

        LoadAssemblyAndTest(
            rootContainer,
            out var loadContextRef,
            (builder, assembly) => builder.RegisterType(assembly.GetType("A.Service1")!),
            (scope, loadContext, assembly) =>
            {
                var resolved = scope.Resolve(adapter.MakeGenericType(assembly.GetType("A.Service1")!));

                Assert.IsType(adapter.MakeGenericType(assembly.GetType("A.Service1")!), resolved);
                (resolved as IDisposable)?.Dispose();
            });

        WaitForUnload(loadContextRef);
    }

    [Fact]
    public void CanUnloadAssemblyAfterResolvingAnAdapterOfItsTypeUnderAConfiguredChildScope()
    {
        // Issue #1552: the child scope has the container's adapters, and mustn't keep the loaded type either.
        using var rootContainer = new ContainerBuilder().Build();
        using var child = rootContainer.BeginLifetimeScope(b => { });

        LoadAssemblyAndTest(
            child,
            out var loadContextRef,
            (builder, assembly) => builder.RegisterType(assembly.GetType("A.Service1")!),
            (scope, loadContext, assembly) =>
            {
                var factory = (Delegate)scope.Resolve(typeof(Func<>).MakeGenericType(assembly.GetType("A.Service1")!));

                Assert.IsType(assembly.GetType("A.Service1")!, factory.DynamicInvoke());
            });

        WaitForUnload(loadContextRef);
    }

    [Fact]
    public void CanUnloadAssemblyAfterResolvingFromALoadContextScopeUnderAConfiguredChildScope()
    {
        // Issue #1551.
        using var rootContainer = new ContainerBuilder().Build();
        using var child = rootContainer.BeginLifetimeScope(b => { });

        LoadAssemblyAndTest(
            child,
            out var loadContextRef,
            (builder, assembly) => builder.RegisterAssemblyTypes(assembly),
            (scope, loadContext, assembly) =>
            {
                var instance = scope.Resolve(assembly.GetType("A.Service1")!);

                Assert.Contains(instance.GetType().Assembly, loadContext.Assemblies);
            });

        WaitForUnload(loadContextRef);
    }

    [Fact]
    public void CanUnloadAssemblyAfterResolvingFromANestedLoadContextScopeForTheSameContext()
    {
        // The outer scope owns the context, so the inner scope asks it for the loaded type as an
        // ordinary child scope does.
        using var rootContainer = new ContainerBuilder().Build();

        LoadAssemblyAndTest(
            rootContainer,
            out var loadContextRef,
            (builder, assembly) => builder.RegisterType(assembly.GetType("A.Service1")!),
            (scope, loadContext, assembly) =>
            {
                var serviceType = assembly.GetType("A.Service1")!;
                using var inner = scope.BeginLoadContextLifetimeScope(loadContext, b => { });

                Assert.IsType(serviceType, inner.Resolve(serviceType));
            });

        WaitForUnload(loadContextRef);
    }

    [Fact]
    public void ChildScopeKeepsTheDefaultOfAServiceALoadContextScopeUnderItLookedUpFirst()
    {
        // Issue #1551: the container's collection, asked for late, must still come before the adapter's,
        // as when the child scope looks the service up itself.
        var builder = new ContainerBuilder();
        builder.RegisterAdapter<string, IEnumerable<object>>(x => new object[] { x });
        using var container = builder.Build();
        using var child = container.BeginLifetimeScope(b =>
        {
            b.RegisterInstance("adapted");
            b.RegisterInstance(new object());
            b.RegisterInstance(new object());
        });
        var loadContext = new AssemblyLoadContext(nameof(ChildScopeKeepsTheDefaultOfAServiceALoadContextScopeUnderItLookedUpFirst), isCollectible: true);
        using (var scope = child.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<Uri>()))
        {
            scope.IsRegistered<IEnumerable<object>>();
        }

        Assert.Equal(2, child.Resolve<IEnumerable<object>>().Count());
    }

    [Fact]
    public void ChildScopeKeepsTheDefaultOfAServiceALoadContextScopeUnderItLookedUpFirstThroughAFallbackSource()
    {
        // Issue #1551: the child scope's source looks the service up and finds nothing during the load
        // scope's lookup, so it supplies its own, but the container's collection must still come first.
        using var container = new ContainerBuilder().Build();
        using var child = container.BeginLifetimeScope(b =>
        {
            b.RegisterInstance(new object());
            b.RegisterInstance(new object());
            b.RegisterSource(new FallbackCollectionSource());
        });
        var loadContext = new AssemblyLoadContext(nameof(ChildScopeKeepsTheDefaultOfAServiceALoadContextScopeUnderItLookedUpFirstThroughAFallbackSource), isCollectible: true);
        using (var scope = child.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<Uri>()))
        {
            scope.IsRegistered<IEnumerable<object>>();
        }

        Assert.Equal(2, child.Resolve<IEnumerable<object>>().Count());
    }

    [Fact]
    public void ChildScopeKeepsTheDefaultOfAServiceALoadContextScopeUnderItLookedUpFirstThroughASource()
    {
        // Issue #1551: the child scope's source looks the service up, so the child scope asks the
        // container in a nested pass, and the container's collection must still come first.
        var builder = new ContainerBuilder();
        builder.RegisterAdapter<string, IEnumerable<object>>(x => new object[] { x });
        using var container = builder.Build();
        using var child = container.BeginLifetimeScope(b =>
        {
            b.RegisterInstance("adapted");
            b.RegisterInstance(new object());
            b.RegisterInstance(new object());
            b.RegisterSource(new FallbackCollectionSource());
        });
        var loadContext = new AssemblyLoadContext(nameof(ChildScopeKeepsTheDefaultOfAServiceALoadContextScopeUnderItLookedUpFirstThroughASource), isCollectible: true);
        using (var scope = child.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<Uri>()))
        {
            scope.IsRegistered<IEnumerable<object>>();
        }

        Assert.Equal(2, child.Resolve<IEnumerable<object>>().Count());
    }

    [Fact]
    public void ChildScopeKeepsTheDefaultOfAServiceALoadContextScopeUnderItLookedUpFirstThroughASourceThatRetries()
    {
        // Issue #1551: the child scope's source throws after a lookup that skips the container, and a
        // source that looked the service up asks again, so the container is skipped a second time while
        // the throwing source is asked again. The container's collection must still come first.
        using var container = new ContainerBuilder().Build();
        using var child = container.BeginLifetimeScope(b =>
        {
            b.RegisterInstance(new object());
            b.RegisterInstance(new object());
            b.RegisterSource(new LookUpThenThrowOnceSource());
            b.RegisterSource(new RetryLookUpSource());
        });
        var loadContext = new AssemblyLoadContext(nameof(ChildScopeKeepsTheDefaultOfAServiceALoadContextScopeUnderItLookedUpFirstThroughASourceThatRetries), isCollectible: true);
        using (var scope = child.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<Uri>()))
        {
            scope.IsRegistered<IEnumerable<object>>();
        }

        Assert.Equal(2, child.Resolve<IEnumerable<object>>().Count());
    }

    [Fact]
    public void ChildScopeStillProvidesTheCollectionOfAServiceItRegistersAfterALookupFromALoadContextScopeUnderIt()
    {
        // Issue #1551: a child scope's lookup for a load-context scope under it must not cost the child
        // scope the collection the container provides.
        var builder = new ContainerBuilder();
        builder.RegisterInstance(new object());
        using var container = builder.Build();
        using var child = container.BeginLifetimeScope(b => b.RegisterInstance(new List<object>()).As<IEnumerable<object>>());
        var loadContext = new AssemblyLoadContext(nameof(ChildScopeStillProvidesTheCollectionOfAServiceItRegistersAfterALookupFromALoadContextScopeUnderIt), isCollectible: true);
        using (var scope = child.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>()))
        {
            scope.IsRegistered<IEnumerable<object>>();
        }

        Assert.Equal(2, child.Resolve<IEnumerable<IEnumerable<object>>>().Count());
    }

    [Fact]
    public void CollectionOfAGenericCompositeIsStillProvidedAfterALookupFromALoadContextScope()
    {
        // Issue #1541: a composite a container source provides during a load-context scope's lookup
        // must not stop the container providing the collection of its service.
        var builder = new ContainerBuilder();
        builder.Register(c => 42);
        builder.RegisterGenericComposite(typeof(StructComposite<>), typeof(IEnumerable<>));
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(CollectionOfAGenericCompositeIsStillProvidedAfterALookupFromALoadContextScope), isCollectible: true);
        using (var scope = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>()))
        {
            scope.IsRegistered<IEnumerable<int>>();
        }

        var collection = Assert.Single(container.Resolve<IEnumerable<IEnumerable<int>>>());
        Assert.Equal(42, Assert.Single(collection));
    }

    [Fact]
    public void CollectionsAreStillProvidedAfterALookupFromALoadContextScope()
    {
        // Issue #1500: a load-context scope's lookup of a service the container keeps must not cost the
        // container the collections a per-scope source provides.
        var builder = new ContainerBuilder();
        builder.RegisterInstance(new object());
        builder.RegisterComposite<CompositeCollection, IEnumerable<object>>();
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(CollectionsAreStillProvidedAfterALookupFromALoadContextScope), isCollectible: true);
        using (var scope = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>()))
        {
            scope.IsRegistered<IEnumerable<object>>();
        }

        var collection = Assert.Single(container.Resolve<IEnumerable<IEnumerable<object>>>());
        Assert.Single(collection);
    }

    [Fact]
    public void CollectionsAreStillProvidedAfterALookupOfACollectionWithMiddlewareFromALoadContextScope()
    {
        // Issue #1541: the container keeps a service it has middleware for, so the collection a
        // per-scope source provides must not be lost to a load-context scope's lookup of it.
        var builder = new ContainerBuilder();
        builder.RegisterInstance(new object());
        builder.RegisterServiceMiddleware<IEnumerable<object>>(PipelinePhase.ResolveRequestStart, (context, next) => next(context));
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(CollectionsAreStillProvidedAfterALookupOfACollectionWithMiddlewareFromALoadContextScope), isCollectible: true);
        using (var scope = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>()))
        {
            scope.IsRegistered<IEnumerable<object>>();
        }

        Assert.Single(container.Resolve<IEnumerable<object>>());
    }

    [Fact]
    public void CollectionsAreStillProvidedAfterALookupOfARegisteredCollectionFromALoadContextScope()
    {
        // Issue #1541: the collection a per-scope source provides must not be lost to a load-context
        // scope's lookup of a service the container has registrations for.
        var builder = new ContainerBuilder();
        builder.RegisterInstance(new object());
        builder.RegisterInstance(new List<object>()).As<IEnumerable<object>>();
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(CollectionsAreStillProvidedAfterALookupOfARegisteredCollectionFromALoadContextScope), isCollectible: true);
        using (var scope = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>()))
        {
            scope.IsRegistered<IEnumerable<object>>();
        }

        Assert.Equal(2, container.Resolve<IEnumerable<IEnumerable<object>>>().Count());
    }

    [Fact]
    public void CompositeCanBeResolvedFromALoadContextScope()
    {
        // Issue #1541.
        var builder = new ContainerBuilder();
        builder.RegisterComposite<CompositeItem, IItem>();
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(CompositeCanBeResolvedFromALoadContextScope), isCollectible: true);
        using var scope = container.BeginLoadContextLifetimeScope(loadContext, b => { });

        Assert.IsType<CompositeItem>(scope.Resolve<IItem>());
    }

    [Fact]
    public void CompositeIsStillRegisteredAfterAFailedLookupFromALoadContextScope()
    {
        // Issue #1500: a composite is kept apart from the service's other registrations, and the
        // container must not drop it with the service a load-context scope's failed lookup left empty.
        var builder = new ContainerBuilder();
        builder.RegisterComposite<CompositeItem, IItem>();
        builder.RegisterSource(new ThrowOnceForSource(typeof(IItem)));
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(CompositeIsStillRegisteredAfterAFailedLookupFromALoadContextScope), isCollectible: true);
        using (var scope = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>()))
        {
            Assert.Throws<InvalidOperationException>(() => scope.IsRegistered<IItem>());
        }

        Assert.IsType<CompositeItem>(container.Resolve<IItem>());
    }

    [Fact]
    public void CompositeIsStillRegisteredAfterALookupFromALoadContextScope()
    {
        // Issue #1541.
        var builder = new ContainerBuilder();
        builder.RegisterComposite<CompositeItem, IItem>();
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(CompositeIsStillRegisteredAfterALookupFromALoadContextScope), isCollectible: true);
        using (var scope = container.BeginLoadContextLifetimeScope(loadContext, b => { }))
        {
            scope.IsRegistered<IItem>();
        }

        Assert.IsType<CompositeItem>(container.Resolve<IItem>());
    }

    [Fact]
    public void ContainerAndLoadContextScopeGiveWhatAnOrdinaryChildScopeDoesForAFallbackSource()
    {
        // The service doesn't involve the load context, so the container and the scope are as they are
        // after an ordinary child scope looks the service up first.
        static string Describe(Func<ILifetimeScope, ILifetimeScope> beginScope)
        {
            var builder = new ContainerBuilder();
            builder.RegisterAdapter<string, IWidget>(s => new Widget(s));
            builder.RegisterInstance("adapted");
            builder.RegisterSource(new FallbackWidgetSource());
            using var container = builder.Build();
            using var scope = beginScope(container);
            var fromScope = string.Join(",", scope.Resolve<IEnumerable<IWidget>>().Select(w => w.Name)) + "/" + scope.Resolve<IWidget>().Name;
            var fromContainer = string.Join(",", container.Resolve<IEnumerable<IWidget>>().Select(w => w.Name)) + "/" + container.Resolve<IWidget>().Name;
            return fromScope + ";" + fromContainer;
        }

        var ordinary = Describe(container => container.BeginLifetimeScope(b => b.RegisterType<Uri>()));
        var loadContext = new AssemblyLoadContext(nameof(ContainerAndLoadContextScopeGiveWhatAnOrdinaryChildScopeDoesForAFallbackSource), isCollectible: true);

        Assert.Equal(ordinary, Describe(container => container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<Uri>())));
    }

    [Fact]
    public void ContainerAndLoadContextScopeGiveWhatAnOrdinaryChildScopeDoesForASourceThatBuildsFromALookup()
    {
        // The service doesn't involve the load context, so what the container's source builds from a
        // lookup is as it is after an ordinary child scope looks the service up first.
        static int Describe(Func<ILifetimeScope, ILifetimeScope> beginScope)
        {
            var builder = new ContainerBuilder();
            builder.RegisterAdapter<string, IWidget>(s => new Widget(s));
            builder.RegisterInstance("adapted");
            builder.RegisterSource(new PipelineSource());
            using var container = builder.Build();
            using (var scope = beginScope(container))
            {
                scope.IsRegistered<Pipeline>();
            }

            return container.Resolve<Pipeline>().Widgets;
        }

        var ordinary = Describe(container => container.BeginLifetimeScope(b => b.RegisterType<Uri>()));
        var loadContext = new AssemblyLoadContext(nameof(ContainerAndLoadContextScopeGiveWhatAnOrdinaryChildScopeDoesForASourceThatBuildsFromALookup), isCollectible: true);

        Assert.Equal(ordinary, Describe(container => container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<Uri>())));
    }

    [Fact]
    public void ContainerKeepsTheDefaultOfAServiceItsAdapterProvidesAfterALoadContextScopeLooksItUpFirst()
    {
        // Issue #1552: the container's adapter isn't asked during the scope's lookup until a later source
        // gives the container a reason to keep the service, and its component must still come first.
        var builder = new ContainerBuilder();
        builder.RegisterSource(new EmptyCollectionSource());
        builder.RegisterAdapter<string, IEnumerable<object>>(x => new object[] { x });
        builder.RegisterInstance("adapted");
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(ContainerKeepsTheDefaultOfAServiceItsAdapterProvidesAfterALoadContextScopeLooksItUpFirst), isCollectible: true);
        using (var scope = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<Uri>()))
        {
            scope.IsRegistered<IEnumerable<object>>();
        }

        Assert.Equal("adapted", Assert.Single(container.Resolve<IEnumerable<object>>()));
    }

    [Fact]
    public void ContainerKeepsWhatItsPerScopeSourceProvidesForALoadContextScope()
    {
        // Issue #1541: the service doesn't involve the load context, so the scope asks the container as
        // an ordinary child scope does, and the container keeps what its per-scope source provides.
        var source = new SwitchablePerScopeSource(typeof(object));
        var builder = new ContainerBuilder();
        builder.RegisterInstance(new object());
        builder.RegisterSource(source);
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(ContainerKeepsWhatItsPerScopeSourceProvidesForALoadContextScope), isCollectible: true);
        using (var scope = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>()))
        {
            source.Provides = true;
            Assert.Equal(2, scope.Resolve<IEnumerable<object>>().Count());
            source.Provides = false;
        }

        Assert.Equal(2, container.Resolve<IEnumerable<object>>().Count());
    }

    [Fact]
    public void ContainerKeepsWhatItsPerScopeSourceProvidesForALoadContextScopeWhenASourceLooksUpTheService()
    {
        // Issue #1541: a source looking up the service it is asked about starts a nested lookup, and the
        // container keeps what its per-scope source provides, as for an ordinary child scope.
        var source = new SwitchablePerScopeSource(typeof(Plugin));
        var builder = new ContainerBuilder();
        builder.RegisterSource(source);
        builder.RegisterSource(new AnyConcreteTypeNotAlreadyRegisteredSource());
        builder.RegisterServiceMiddleware<Plugin>(PipelinePhase.ResolveRequestStart, (context, next) => next(context));
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(ContainerKeepsWhatItsPerScopeSourceProvidesForALoadContextScopeWhenASourceLooksUpTheService), isCollectible: true);
        using (var scope = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>()))
        {
            source.Provides = true;
            scope.IsRegistered<Plugin>();
            source.Provides = false;
        }

        Assert.Equal(typeof(object), Assert.Single(container.ComponentRegistry.RegistrationsFor(new TypedService(typeof(Plugin)))).Activator.LimitType);
    }

    [Fact]
    public void EnumerableCanContainItemsFromParentAndLoadedScope()
    {
        var builder = new ContainerBuilder();

        builder.RegisterInstance("string").As<object>();

        using var rootContainer = builder.Build();

        LoadAssemblyAndTest(
            rootContainer,
            out var loadContextRef,
            (builder, assembly) => builder.RegisterType(assembly.GetType("A.Service1")!).As<object>(),
            (scope, loadContext, assembly) =>
            {
                var resolved = scope.Resolve<IEnumerable<object>>();

                Assert.Collection(
                    resolved,
                    firstItem =>
                    {
                        Assert.Equal("string", firstItem);
                    },
                    secondItem =>
                    {
                        Assert.IsType(assembly.GetType("A.Service1")!, secondItem);
                    });
            });

        WaitForUnload(loadContextRef);
    }

    [Fact]
    public void LoadContextScopeAsksAContainerSourceOnceUnderSeveralConfiguredChildScopes()
    {
        // Issue #1551: each child scope between asks its parent for middleware and then for registrations,
        // which mustn't double the container's queries for each one.
        var counter = new CountingSource(typeof(Plugin));
        var builder = new ContainerBuilder();
        builder.RegisterSource(counter);
        using var container = builder.Build();
        using var first = container.BeginLifetimeScope(b => { });
        using var second = first.BeginLifetimeScope(b => { });
        using var third = second.BeginLifetimeScope(b => { });
        var loadContext = new AssemblyLoadContext(nameof(LoadContextScopeAsksAContainerSourceOnceUnderSeveralConfiguredChildScopes), isCollectible: true);
        using var scope = third.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>());
        scope.IsRegistered<Plugin>();

        Assert.Equal(1, counter.Queries);
    }

    [Fact]
    public void LoadContextScopeFindsAServiceTheContainerHasAPerScopeAdapterFor()
    {
        // Issue #1552: an isolated lookup goes back for the adapters it skipped once the container keeps
        // the service, and must still leave out a per-scope one that isn't load-context safe.
        var builder = new ContainerBuilder();
        builder.RegisterSource(new PerScopeAdapterSource());
        builder.RegisterInstance("registered");
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(LoadContextScopeFindsAServiceTheContainerHasAPerScopeAdapterFor), isCollectible: true);
        using var scope = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<Uri>());
        var registered = false;
        var lookup = new Thread(() => registered = scope.IsRegistered<string>()) { IsBackground = true };

        lookup.Start();

        Assert.True(lookup.Join(TimeSpan.FromSeconds(30)));
        Assert.True(registered);
    }

    [Fact]
    public void LoadContextScopeGetsAPerScopeSourceComponentOnceWhenItLooksTheServiceUpDuringAContainerLookup()
    {
        // Issue #1541: a container source that looks the service up in the load-context scope reaches
        // the container before the container's lookup has finished, and the scope still mustn't get
        // what the container's per-scope source has provided by then.
        var reentrant = new ReentrantSource();
        var perScope = new SwitchablePerScopeSource(typeof(Plugin)) { Provides = true };
        var builder = new ContainerBuilder();
        builder.RegisterSource(reentrant);
        builder.RegisterSource(perScope);
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(LoadContextScopeGetsAPerScopeSourceComponentOnceWhenItLooksTheServiceUpDuringAContainerLookup), isCollectible: true);
        using var scope = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>());
        reentrant.Scope = scope;
        container.IsRegistered<Plugin>();

        Assert.Single(scope.ComponentRegistry.RegistrationsFor(new TypedService(typeof(Plugin))));
    }

    [Fact]
    public void LoadContextScopeGetsEachComponentOfAPerScopeSourceOnceWhenTheContainerAlreadyResolvedThem()
    {
        // Issue #1541: the scope runs its own copy of the source, so it doesn't import the container's.
        var builder = new ContainerBuilder();
        builder.RegisterInstance(new object());
        builder.RegisterSource(new ThreeObjectsPerScopeSource());
        using var container = builder.Build();
        container.Resolve<IEnumerable<object>>();
        var loadContext = new AssemblyLoadContext(nameof(LoadContextScopeGetsEachComponentOfAPerScopeSourceOnceWhenTheContainerAlreadyResolvedThem), isCollectible: true);
        using var scope = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>());

        Assert.Equal(4, scope.Resolve<IEnumerable<object>>().Count());
    }

    [Fact]
    public void LoadContextScopeGetsOneCollectionOfAServiceTheChildScopeAboveItAlreadyResolved()
    {
        // Issue #1551.
        var builder = new ContainerBuilder();
        builder.RegisterInstance(new object());
        using var container = builder.Build();
        using var child = container.BeginLifetimeScope(b => { });
        child.Resolve<IEnumerable<object>>();
        var loadContext = new AssemblyLoadContext(nameof(LoadContextScopeGetsOneCollectionOfAServiceTheChildScopeAboveItAlreadyResolved), isCollectible: true);
        using var scope = child.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>());

        Assert.Single(scope.Resolve<IEnumerable<IEnumerable<object>>>());
    }

    [Fact]
    public void LoadContextScopeGetsOneCollectionOfAServiceTheContainerAlreadyResolved()
    {
        // Issue #1541.
        var builder = new ContainerBuilder();
        builder.RegisterInstance(new object());
        using var container = builder.Build();
        container.Resolve<IEnumerable<object>>();
        var loadContext = new AssemblyLoadContext(nameof(LoadContextScopeGetsOneCollectionOfAServiceTheContainerAlreadyResolved), isCollectible: true);
        using var scope = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>());

        Assert.Single(scope.Resolve<IEnumerable<IEnumerable<object>>>());
    }

    [Fact]
    public void LoadContextScopeGetsOneCollectionOfAServiceTheContainerHasMiddlewareFor()
    {
        // Issue #1541.
        var builder = new ContainerBuilder();
        builder.RegisterInstance(new object());
        builder.RegisterServiceMiddleware<IEnumerable<object>>(PipelinePhase.ResolveRequestStart, (context, next) => next(context));
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(LoadContextScopeGetsOneCollectionOfAServiceTheContainerHasMiddlewareFor), isCollectible: true);
        using var scope = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>());

        Assert.Single(scope.Resolve<IEnumerable<IEnumerable<object>>>());
    }

    [Fact]
    public void LoadContextScopeKeepsTheDefaultOfAServiceANestedLoadContextScopeLookedUpFirst()
    {
        // Issue #1541: the implicit collection the scope asks for late must still come before the
        // adapter's, as when the scope looks the service up itself.
        var builder = new ContainerBuilder();
        builder.RegisterAdapter<string, IEnumerable<object>>(x => new object[] { x });
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(LoadContextScopeKeepsTheDefaultOfAServiceANestedLoadContextScopeLookedUpFirst), isCollectible: true);
        using var scope = container.BeginLoadContextLifetimeScope(loadContext, b =>
        {
            b.RegisterInstance("adapted");
            b.RegisterInstance(new object());
            b.RegisterInstance(new object());
        });
        using (var nested = scope.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<Uri>()))
        {
            nested.IsRegistered<IEnumerable<object>>();
        }

        Assert.Equal(2, scope.Resolve<IEnumerable<object>>().Count());
    }

    [Fact]
    public void LoadContextScopeResolvesATypeRegisteredInTheContainer()
    {
        var loadContext = new AssemblyLoadContext(nameof(LoadContextScopeResolvesATypeRegisteredInTheContainer), isCollectible: true);
        var serviceType = LoadScenarioAssembly(loadContext).GetType("A.Service1")!;
        var builder = new ContainerBuilder();
        builder.RegisterType(serviceType);
        using var container = builder.Build();
        using var scope = container.BeginLoadContextLifetimeScope(loadContext, b => { });

        Assert.IsType(serviceType, scope.Resolve(serviceType));
    }

    [Fact]
    public void LoadContextScopesDoNotAddToTheContainerRegistrationsOfAGenericComposite()
    {
        // Issue #1541: the container keeps a composite a source provides for a load-context scope,
        // rather than adding a new registration for each scope.
        var builder = new ContainerBuilder();
        builder.Register(c => 42);
        builder.RegisterGenericComposite(typeof(StructComposite<>), typeof(IEnumerable<>));
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(LoadContextScopesDoNotAddToTheContainerRegistrationsOfAGenericComposite), isCollectible: true);
        using (var first = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>()))
        {
            first.Resolve<IEnumerable<int>>();
        }

        var registrations = container.ComponentRegistry.Registrations.Count();
        using (var second = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>()))
        {
            second.Resolve<IEnumerable<int>>();
        }

        Assert.Equal(registrations, container.ComponentRegistry.Registrations.Count());
    }

    [Fact]
    public void LoadContextScopeSharesASingletonASourceProvidesForAServiceTheContainerHasMiddlewareFor()
    {
        // Issue #1541: the service doesn't involve the load context, so a per-scope source's singleton
        // is the container's, as it is for an ordinary child scope.
        var builder = new ContainerBuilder();
        builder.RegisterSource(new AnyConcreteTypeNotAlreadyRegisteredSource().WithRegistrationsAs(rb => rb.SingleInstance()));
        builder.RegisterServiceMiddleware<Plugin>(PipelinePhase.ResolveRequestStart, (context, next) => next(context));
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(LoadContextScopeSharesASingletonASourceProvidesForAServiceTheContainerHasMiddlewareFor), isCollectible: true);
        using var first = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>());
        using var second = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>());

        Assert.Same(first.Resolve<Plugin>(), second.Resolve<Plugin>());
    }

    [Fact]
    public void LoadContextScopeSharesASingletonASourceProvidesWhenCreatedUnderAConfiguredChildScope()
    {
        // Issue #1551: the service doesn't involve the load context, so the singleton is the container's,
        // as it is for an ordinary child scope.
        var builder = new ContainerBuilder();
        builder.RegisterSource(new AnyConcreteTypeNotAlreadyRegisteredSource().WithRegistrationsAs(rb => rb.SingleInstance()));
        using var container = builder.Build();
        var fromContainer = container.Resolve<Plugin>();
        using var child = container.BeginLifetimeScope(b => { });
        var loadContext = new AssemblyLoadContext(nameof(LoadContextScopeSharesASingletonASourceProvidesWhenCreatedUnderAConfiguredChildScope), isCollectible: true);
        using var scope = child.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>());

        Assert.Same(fromContainer, scope.Resolve<Plugin>());
    }

    [Fact]
    public void LoadContextScopeUnderAConfiguredChildScopeGetsAPerScopeSourceComponentOnceWhenItLooksTheServiceUpDuringAContainerLookup()
    {
        // Issue #1551: as when the scope is created from the container, the child scope reaches the
        // container before the container's lookup has finished.
        var reentrant = new ReentrantSource();
        var perScope = new SwitchablePerScopeSource(typeof(Plugin)) { Provides = true };
        var builder = new ContainerBuilder();
        builder.RegisterSource(reentrant);
        builder.RegisterSource(perScope);
        using var container = builder.Build();
        using var child = container.BeginLifetimeScope(b => { });
        var loadContext = new AssemblyLoadContext(nameof(LoadContextScopeUnderAConfiguredChildScopeGetsAPerScopeSourceComponentOnceWhenItLooksTheServiceUpDuringAContainerLookup), isCollectible: true);
        using var scope = child.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>());
        reentrant.Scope = scope;
        container.IsRegistered<Plugin>();

        Assert.Single(scope.ComponentRegistry.RegistrationsFor(new TypedService(typeof(Plugin))));
    }

    [Fact]
    public void LoadContextScopeUnderAConfiguredChildScopeGetsATypeAContainerPerScopeSourceProvides()
    {
        // Issue #1551: the service doesn't involve the load context, so the scope asks the child scope
        // above it as an ordinary child scope does, and the container's per-scope source provides the
        // loaded type there. A source that finds types in a load context belongs in the scope.
        var source = new LoadedTypeSource();
        var builder = new ContainerBuilder();
        builder.RegisterSource(source);
        using var rootContainer = builder.Build();
        using var child = rootContainer.BeginLifetimeScope(b => b.RegisterInstance(new object()));

        LoadAssemblyAndTest(
            child,
            out _,
            (builder, assembly) => source.Type = assembly.GetType("A.Service1"),
            (scope, loadContext, assembly) =>
            {
                Assert.Equal(2, scope.Resolve<IEnumerable<object>>().Count());
                source.Type = null;
            });
    }

    [Fact]
    public void LoadContextScopeUnderAConfiguredChildScopeKeepsTheDefaultOfAService()
    {
        // Issue #1551: the container's collection must come before its adapter's, as in the child scope.
        var builder = new ContainerBuilder();
        builder.RegisterAdapter<string, IEnumerable<object>>(x => new object[] { x });
        using var container = builder.Build();
        using var child = container.BeginLifetimeScope(b =>
        {
            b.RegisterInstance("adapted");
            b.RegisterInstance(new object());
            b.RegisterInstance(new object());
        });
        var loadContext = new AssemblyLoadContext(nameof(LoadContextScopeUnderAConfiguredChildScopeKeepsTheDefaultOfAService), isCollectible: true);
        using var scope = child.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<Uri>());

        Assert.Equal(2, scope.Resolve<IEnumerable<object>>().Count());
    }

    [Fact]
    public void LookupAfterAFailedLookupDoesNotAskAContainerSourceThatReachesTheScope()
    {
        // Issue #1500: the service doesn't involve the load context, so the scope's lookup initializes
        // the container's service as it does for an ordinary child scope, and the container's own
        // lookup doesn't ask its sources again.
        var reentrant = new ReentrantSource();
        var thrower = new SwitchableThrowSource();
        var builder = new ContainerBuilder();
        builder.RegisterSource(thrower);
        builder.RegisterSource(reentrant);
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(LookupAfterAFailedLookupDoesNotAskAContainerSourceThatReachesTheScope), isCollectible: true);
        var scopeSource = new ThrowOnceSource();
        using var scope = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterSource(scopeSource));
        Assert.Throws<InvalidOperationException>(() => scope.IsRegistered<Plugin>());
        reentrant.Scope = scope;
        thrower.Throws = true;

        container.IsRegistered<Plugin>();
        container.IsRegistered<Plugin>();

        Assert.Equal(0, reentrant.Queries);
    }

    [Fact]
    public void LookupAfterAFailedLookupDoesNotAskASourceThatThrewInANestedLookupAgain()
    {
        // Issue #1500: a source that looks up its own service makes the later sources be queried in a
        // nested lookup. The service doesn't involve the load context, so the failure is as it is for
        // an ordinary child scope: the container drops the source that threw.
        var builder = new ContainerBuilder();
        builder.RegisterSource(new ThrowOnceSource());
        builder.RegisterSource(new FallbackSource());
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(LookupAfterAFailedLookupDoesNotAskASourceThatThrewInANestedLookupAgain), isCollectible: true);
        using var scope = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>());

        Assert.Throws<InvalidOperationException>(() => scope.IsRegistered<Plugin>());

        Assert.False(container.IsRegistered<Plugin>());
    }

    [Fact]
    public void LookupAfterAFailedLookupDoesNotAskTheSourceThatThrewAgain()
    {
        // Issue #1500: the service doesn't involve the load context, so a failed lookup is as it is for
        // an ordinary child scope: the container drops the source that threw.
        var builder = new ContainerBuilder();
        builder.RegisterSource(new ThrowOnceSource());
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(LookupAfterAFailedLookupDoesNotAskTheSourceThatThrewAgain), isCollectible: true);
        using var scope = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>());

        Assert.Throws<InvalidOperationException>(() => scope.IsRegistered<Plugin>());
        Assert.False(container.IsRegistered<Plugin>());
        Assert.False(scope.IsRegistered<Plugin>());
    }

    [Fact]
    public void LookupAfterAFailedLookupDropsASourceThatThrowsTwice()
    {
        // Issue #1500: the container drops a source that throws, as on any container lookup, so it isn't
        // asked a second time.
        var source = new ThrowTwiceSource();
        var builder = new ContainerBuilder();
        builder.RegisterSource(source);
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(LookupAfterAFailedLookupDropsASourceThatThrowsTwice), isCollectible: true);
        using var scope = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>());
        Assert.Throws<InvalidOperationException>(() => scope.IsRegistered<Plugin>());

        Assert.False(container.IsRegistered<Plugin>());
    }

    [Fact]
    public void LookupAfterAFailedLookupKeepsTheOrderOfASourceSkippedTwice()
    {
        // Issue #1541: a source looks up its own service twice, so the per-scope source asked after it
        // is skipped in two nested passes, and must still add its component before the one after it.
        var builder = new ContainerBuilder();
        builder.RegisterSource(new TypeRegistrationSource(typeof(Plugin)));
        builder.RegisterSource(new SwitchablePerScopeSource(typeof(Plugin)) { Provides = true });
        builder.RegisterSource(new LookUpTwiceThenThrowOnceSource(typeof(Plugin)));
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(LookupAfterAFailedLookupKeepsTheOrderOfASourceSkippedTwice), isCollectible: true);
        using var scope = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>());
        Assert.Throws<InvalidOperationException>(() => scope.IsRegistered<Plugin>());

        Assert.Collection(
            container.ComponentRegistry.RegistrationsFor(new TypedService(typeof(Plugin))),
            perScope => Assert.Equal(typeof(object), perScope.Activator.LimitType),
            other => Assert.Equal(typeof(Plugin), other.Activator.LimitType));
    }

    [Fact]
    public void LookupAfterAFailedLookupKeepsWhatTheSourceReturnedBeforeItThrew()
    {
        // Issue #1500: the service doesn't involve the load context, so a failed lookup is as it is for
        // an ordinary child scope: the container keeps what the source returned before it threw, and
        // doesn't ask it again.
        var source = new ThrowPartwaySource();
        var builder = new ContainerBuilder();
        builder.RegisterSource(source);
        using var container = builder.Build();
        var loadContext = new AssemblyLoadContext(nameof(LookupAfterAFailedLookupKeepsWhatTheSourceReturnedBeforeItThrew), isCollectible: true);
        using var scope = container.BeginLoadContextLifetimeScope(loadContext, b => b.RegisterType<string>());

        Assert.Throws<InvalidOperationException>(() => scope.IsRegistered<Plugin>());

        Assert.Equal(source.Registrations.Take(2), container.ComponentRegistry.RegistrationsFor(new TypedService(typeof(Plugin))));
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

    private void WaitForUnload(WeakReference loadContextRef)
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

    private void LoadAssemblyAndTest(
        ILifetimeScope container,
        out WeakReference loadContextRef,
        Action<ContainerBuilder, Assembly> scopeBuilder,
        Action<ILifetimeScope, AssemblyLoadContext, Assembly> execution)
    {
        var loadContext = new AssemblyLoadContext("test", isCollectible: true);
        loadContextRef = new WeakReference(loadContext);

        using (var scope = container.BeginLoadContextLifetimeScope(loadContext, builder =>
        {
            var loadedAssembly = LoadScenarioAssembly(loadContext);

            scopeBuilder(builder, loadedAssembly);

            builder.RegisterInstance(loadedAssembly);
        }))
        {
            execution(scope, loadContext, scope.Resolve<Assembly>());
        }

        loadContext.Unload();
    }

    private interface IItem
    {
    }

    private sealed class CompositeCollection : IEnumerable<object>
    {
        private readonly List<object> _items;

        public CompositeCollection(IEnumerable<IEnumerable<object>> collections) => _items = collections.SelectMany(c => c).ToList();

        public IEnumerator<object> GetEnumerator() => _items.GetEnumerator();

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private sealed class CompositeItem : IItem
    {
        public CompositeItem(IEnumerable<IItem> items)
        {
        }
    }

    /// <summary>
    /// Provides <see cref="Plugin"/> only if looking it up finds nothing else.
    /// </summary>
    private sealed class FallbackSource : IRegistrationSource
    {
        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is not TypedService { ServiceType: var type } || type != typeof(Plugin) || registrationAccessor(service).Any())
            {
                return Array.Empty<IComponentRegistration>();
            }

            return new[] { RegistrationBuilder.ForDelegate<Plugin>((c, p) => throw new InvalidOperationException()).CreateRegistration() };
        }
    }

    private sealed class Plugin
    {
    }

    /// <summary>
    /// Once given a scope, looks up <see cref="Plugin"/> in it when queried for that service.
    /// </summary>
    private sealed class ReentrantSource : IRegistrationSource
    {
        public ILifetimeScope? Scope
        {
            get; set;
        }

        public int Queries
        {
            get; private set;
        }

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (Scope is not null && service is TypedService { ServiceType: var type } && type == typeof(Plugin))
            {
                Queries++;
                Scope.IsRegistered<Plugin>();
            }

            return Array.Empty<IComponentRegistration>();
        }
    }

    /// <summary>
    /// Throws once for <see cref="Plugin"/> after being told to.
    /// </summary>
    private sealed class SwitchableThrowSource : IRegistrationSource
    {
        public bool Throws
        {
            get; set;
        }

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (Throws && service is TypedService { ServiceType: var type } && type == typeof(Plugin))
            {
                Throws = false;
                throw new InvalidOperationException();
            }

            return Array.Empty<IComponentRegistration>();
        }
    }

    /// <summary>
    /// Throws the first time it is queried for <see cref="Plugin"/>, and provides it after that.
    /// </summary>
    /// <summary>
    /// Provides three objects, as a per-scope source.
    /// </summary>
    private sealed class ThreeObjectsPerScopeSource : IRegistrationSource, IPerScopeRegistrationSource
    {
        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is not TypedService { ServiceType: var type } || type != typeof(object))
            {
                return Array.Empty<IComponentRegistration>();
            }

            return Enumerable.Range(0, 3)
                .Select(_ => RegistrationBuilder.ForDelegate((c, p) => new object()).As<object>().CreateRegistration())
                .ToArray();
        }
    }

    private sealed class ThrowOnceSource : IRegistrationSource
    {
        private int _queries;

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is not TypedService { ServiceType: var type } || type != typeof(Plugin))
            {
                return Array.Empty<IComponentRegistration>();
            }

            if (Interlocked.Increment(ref _queries) == 1)
            {
                throw new InvalidOperationException();
            }

            return new[] { RegistrationBuilder.ForType<Plugin>().CreateRegistration() };
        }
    }

    /// <summary>
    /// Throws the first time it is queried for one service type, and provides nothing.
    /// </summary>
    private sealed class ThrowOnceForSource : IRegistrationSource
    {
        private readonly Type _serviceType;
        private int _queries;

        public ThrowOnceForSource(Type serviceType) => _serviceType = serviceType;

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is TypedService { ServiceType: var type } && type == _serviceType && Interlocked.Increment(ref _queries) == 1)
            {
                throw new InvalidOperationException();
            }

            return Array.Empty<IComponentRegistration>();
        }
    }

    /// <summary>
    /// Throws when queried for a service whose type arguments come from a collectible assembly.
    /// </summary>
    private sealed class ThrowForLoadedTypeSource : IRegistrationSource
    {
        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is IServiceWithType { ServiceType: var type } && type.GetGenericArguments().Any(argument => argument.Assembly.IsCollectible))
            {
                throw new InvalidOperationException();
            }

            return Array.Empty<IComponentRegistration>();
        }
    }

    /// <summary>
    /// Returns three registrations of <see cref="Plugin"/>, throwing after two of them the first time it
    /// is queried and before any the second time.
    /// </summary>
    private sealed class ThrowPartwaySource : IRegistrationSource
    {
        private int _queries;

        public IComponentRegistration[] Registrations
        {
            get;
        } = new[] { RegistrationBuilder.ForType<Plugin>().CreateRegistration(), RegistrationBuilder.ForType<Plugin>().CreateRegistration(), RegistrationBuilder.ForType<Plugin>().CreateRegistration() };

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is not TypedService { ServiceType: var type } || type != typeof(Plugin))
            {
                yield break;
            }

            var query = Interlocked.Increment(ref _queries);
            for (var i = 0; i < Registrations.Length; i++)
            {
                if ((query == 1 && i == 2) || query == 2)
                {
                    throw new InvalidOperationException();
                }

                yield return Registrations[i];
            }
        }
    }

    /// <summary>
    /// Throws the first two times it is queried for <see cref="Plugin"/>, and provides it after that.
    /// </summary>
    private sealed class ThrowTwiceSource : IRegistrationSource
    {
        private int _queries;

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is not TypedService { ServiceType: var type } || type != typeof(Plugin))
            {
                return Array.Empty<IComponentRegistration>();
            }

            if (Interlocked.Increment(ref _queries) <= 2)
            {
                throw new InvalidOperationException();
            }

            return new[] { RegistrationBuilder.ForType<Plugin>().CreateRegistration() };
        }
    }
}

#endif
