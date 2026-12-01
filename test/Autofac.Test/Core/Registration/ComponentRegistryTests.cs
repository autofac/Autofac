// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Reflection;
using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Activators.Delegate;
using Autofac.Core.Lifetime;
using Autofac.Core.Registration;
using Autofac.Features.Collections;
using Autofac.Features.GeneratedFactories;
using Autofac.Features.Metadata;
using Autofac.Test.Scenarios.RegistrationSources;

namespace Autofac.Test.Core.Registration;

public class ComponentRegistryTests
{
    [Fact]
    public void Register_NullRegistration()
    {
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();
        Assert.Throws<ArgumentNullException>(() => registryBuilder.Register(null!));
    }

    [Fact]
    public void RegistrationsFor_NoImplementationsWithDynamicSources()
    {
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();
        registryBuilder.AddRegistrationSource(new ObjectRegistrationSource());
        var registry = registryBuilder.Build();

        Assert.DoesNotContain(registry.Registrations, r => r.Services.Contains(new TypedService(typeof(object))));
        Assert.Single(registry.RegistrationsFor(new TypedService(typeof(object))));
    }

    [Fact]
    public void Register_ComponentRegisteredHandler()
    {
        object? eventSender = null;
        ComponentRegisteredEventArgs? args = null;
        var eventCount = 0;

        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();
        registryBuilder.Registered += (sender, e) =>
        {
            eventSender = sender;
            args = e;
            ++eventCount;
        };

        using var registration = Factory.CreateSingletonObjectRegistration();
        registryBuilder.Register(registration);

        Assert.Equal(1, eventCount);
        Assert.NotNull(eventSender);
        Assert.Same(registryBuilder, eventSender);
        Assert.NotNull(args);
        Assert.Same(registryBuilder, args.ComponentRegistryBuilder);
        Assert.Same(registration, args.ComponentRegistration);
    }

    [Fact]
    public void TryGetServiceRegistration_MultipleProviders()
    {
        using var r1 = Factory.CreateSingletonObjectRegistration();
        using var r2 = Factory.CreateSingletonObjectRegistration();

        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();

        registryBuilder.Register(r1);
        registryBuilder.Register(r2);

        var registry = registryBuilder.Build();

        Assert.True(registry.TryGetRegistration(new TypedService(typeof(object)), out var defaultRegistration));
        Assert.Same(r2, defaultRegistration);
    }

    [Fact]
    public void TryGetServiceRegistration_NoImplementers()
    {
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();
        var registry = registryBuilder.Build();
        Assert.False(registry.TryGetRegistration(new TypedService(typeof(object)), out _));
    }

    [Fact]
    public void TryGetServiceRegistration_DynamicRegistrationOnly()
    {
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();
        registryBuilder.AddRegistrationSource(new ObjectRegistrationSource());
        var registry = registryBuilder.Build();
        Assert.True(registry.TryGetRegistration(new TypedService(typeof(object)), out _));
    }

    [Fact]
    public void TryGetServiceRegistration_ExplicitAndSourceRegistrations()
    {
        using var r = Factory.CreateSingletonObjectRegistration();

        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();
        registryBuilder.Register(r);
        registryBuilder.AddRegistrationSource(new ObjectRegistrationSource());
        var registry = registryBuilder.Build();

        registry.TryGetRegistration(new TypedService(typeof(object)), out var defaultForObject);

        Assert.Same(r, defaultForObject);
    }

    [Fact]
    public void RegistrationsFor_ExplicitAndSourceRegistrations()
    {
        using var r = Factory.CreateSingletonObjectRegistration();

        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();
        registryBuilder.Register(r);
        registryBuilder.AddRegistrationSource(new ObjectRegistrationSource());
        var registry = registryBuilder.Build();

        var forObject = registry.RegistrationsFor(new TypedService(typeof(object)));

        Assert.Equal(2, forObject.Count());

        // Just paranoia - make sure we don't regenerate
        forObject = registry.RegistrationsFor(new TypedService(typeof(object)));

        Assert.Equal(2, forObject.Count());
    }

    [Fact]
    public void RegistrationsFor_ExplicitAndSourceRegistrationsReordered()
    {
        using var r = Factory.CreateSingletonObjectRegistration();

        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();
        registryBuilder.AddRegistrationSource(new ObjectRegistrationSource());
        registryBuilder.Register(r);
        var registry = registryBuilder.Build();

        var forObject = registry.RegistrationsFor(new TypedService(typeof(object)));

        Assert.Equal(2, forObject.Count());
    }

    [Fact]
    public void TryGetServiceRegistration_SourcePreservesOrder()
    {
        var a = new object();
        var b = new object();

        var builder = new ContainerBuilder();
        builder.RegisterInstance(a);
        builder.RegisterInstance(b).PreserveExistingDefaults();
        var container = builder.Build();

        Assert.Same(a, container.Resolve<object>());
        Assert.Same(a, container.Resolve<Func<object>>().Invoke());

        var allObjects = container.Resolve<IEnumerable<object>>();
        Assert.Equal(2, allObjects.Count());
        Assert.Contains(a, allObjects);
        Assert.Contains(b, allObjects);

        var allFuncs = container.Resolve<IEnumerable<Func<object>>>();
        Assert.Equal(2, allFuncs.Count());
        Assert.Contains(allFuncs, f => f() == a);
        Assert.Contains(allFuncs, f => f() == b);
    }

    internal class RecursiveRegistrationSource : IRegistrationSource
    {
        public IEnumerable<IComponentRegistration> RegistrationsFor(
            Service service,
            Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            registrationAccessor(service);
            return Enumerable.Empty<IComponentRegistration>();
        }

        public bool IsAdapterForIndividualComponents
        {
            get
            {
                return false;
            }
        }
    }

    [Fact]
    public void RegistrationsFor_SourceQueriesSameService()
    {
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();
        registryBuilder.AddRegistrationSource(new RecursiveRegistrationSource());
        var registry = registryBuilder.Build();

        Assert.False(registry.IsRegistered(new UniqueService()));
    }

    [Fact]
    public void RegistrationsFor_RegistrationsAddedBeforeAndAfterSource()
    {
        using var r1 = Factory.CreateSingletonObjectRegistration();
        using var r2 = Factory.CreateSingletonObjectRegistration();

        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();
        registryBuilder.Register(r1);
        registryBuilder.AddRegistrationSource(new GeneratedFactoryRegistrationSource());
        registryBuilder.Register(r2);
        var registry = registryBuilder.Build();

        var wrappedObjects = registry.RegistrationsFor(new TypedService(typeof(Func<object>)));

        Assert.Equal(2, wrappedObjects.Count());
    }

    [Fact]
    public void TryGetServiceRegistration_MultipleSources()
    {
        var first = new object();
        var second = new object();
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();

        registryBuilder.AddRegistrationSource(new ObjectRegistrationSource(first));
        registryBuilder.AddRegistrationSource(new ObjectRegistrationSource(second));
        var registry = registryBuilder.Build();

        registry.TryGetRegistration(new TypedService(typeof(object)), out var def);
        Assert.NotNull(def);

        var invoker = def.Activator.GetPipelineInvoker(registry);

        var result = invoker(new ContainerBuilder().Build(), Enumerable.Empty<Parameter>());

        Assert.Equal(result, second);
    }

    [Fact]
    public void RegistrationsFor_AdapteesAddedAfterAdapterResolved()
    {
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();
        registryBuilder.AddRegistrationSource(new MetaRegistrationSource());
        var metaService = new TypedService(typeof(Meta<object>));

        using var first = RegistrationBuilder.ForType<object>().CreateRegistration();
        registryBuilder.Register(first);

        using (var container = new Container(registryBuilder.Build()))
        {
            var meta1 = container.ComponentRegistry.RegistrationsFor(metaService);
            Assert.Single(meta1);

            using var second = RegistrationBuilder.ForType<object>().CreateRegistration();

            using (var lifetimeScope = container.BeginLifetimeScope(builder => builder.ComponentRegistryBuilder.Register(second)))
            {
                var meta2 = lifetimeScope.ComponentRegistry.RegistrationsFor(metaService);

                Assert.Equal(2, meta2.Count());
            }
        }
    }

    [Fact]
    public void RegistrationsFor_AdapterOfGeneratedService()
    {
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();
        registryBuilder.AddRegistrationSource(new MetaRegistrationSource());
        registryBuilder.AddRegistrationSource(new CollectionRegistrationSource());
        var registry = registryBuilder.Build();

        var metaCollections = registry.RegistrationsFor(
            new TypedService(typeof(Meta<IEnumerable<object>>)));
        Assert.Single(metaCollections);
    }

    [Fact]
    public void RegistrationsFor_AdapterOfAdapter()
    {
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();
        using var registration = RegistrationBuilder.ForType<object>().CreateRegistration();
        registryBuilder.Register(registration);
        registryBuilder.AddRegistrationSource(new MetaRegistrationSource());
        registryBuilder.AddRegistrationSource(new GeneratedFactoryRegistrationSource());
        var registry = registryBuilder.Build();

        var metaCollections = registry.RegistrationsFor(
            new TypedService(typeof(Meta<Func<object>>)));
        Assert.Single(metaCollections);
    }

    [Fact]
    public void RegistrationsFor_AdapterAddedAfterAdapterTypeResolved()
    {
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();
        using var registration = RegistrationBuilder.ForType<object>().CreateRegistration();
        registryBuilder.Register(registration);
        var adapterService = new TypedService(typeof(Func<object>));

        using (var container = new Container(registryBuilder.Build()))
        {
            var pre = container.ComponentRegistry.RegistrationsFor(adapterService);
            Assert.Empty(pre);

            using (var lifetimeScope = container.BeginLifetimeScope(
                builder => builder.ComponentRegistryBuilder.AddRegistrationSource(new GeneratedFactoryRegistrationSource())))
            {
                var post = lifetimeScope.ComponentRegistry.RegistrationsFor(adapterService);
                Assert.Single(post);
            }
        }
    }

    [Fact]
    public void RegistrationsFor_ConcreteAddedAfterAdapters()
    {
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();
        registryBuilder.AddRegistrationSource(new GeneratedFactoryRegistrationSource());
        registryBuilder.AddRegistrationSource(new MetaRegistrationSource());
        using var registration = RegistrationBuilder.ForType<object>().CreateRegistration();
        registryBuilder.Register(registration);

        var chainedService = new TypedService(typeof(Meta<Func<object>>));

        using (var container = new Container(registryBuilder.Build()))
        {
            var pre = container.ComponentRegistry.RegistrationsFor(chainedService);
            Assert.Single(pre);

            static object ObjectFactory() => new();
            using (var lifetimeScope = container.BeginLifetimeScope(builder =>
                builder.ComponentRegistryBuilder.Register(RegistrationBuilder.ForDelegate((c, p) => (Func<object>)ObjectFactory).CreateRegistration())))
            {
                var post = lifetimeScope.ComponentRegistry.RegistrationsFor(chainedService);
                Assert.Equal(2, post.Count());
            }
        }
    }

    [Fact]
    public void RegistrationsFor_AdaptersWithoutRegistrations()
    {
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();
        registryBuilder.AddRegistrationSource(new GeneratedFactoryRegistrationSource());
        var adapterService = new TypedService(typeof(Func<object>));

        using (var container = new Container(registryBuilder.Build()))
        {
            container.ComponentRegistry.RegistrationsFor(adapterService);

            using (var lifetimeScope = container.BeginLifetimeScope(builder =>
                builder.ComponentRegistryBuilder.Register(RegistrationBuilder.ForType<object>().CreateRegistration())))
            {
                var adapters = lifetimeScope.ComponentRegistry.RegistrationsFor(adapterService);
                Assert.Single(adapters);
            }
        }
    }

    [Fact]
    public void AddRegistrationSource_SourceAddedHandler()
    {
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();

        object? sender = null;
        RegistrationSourceAddedEventArgs? args = null;

        registryBuilder.RegistrationSourceAdded += (s, e) =>
        {
            sender = s;
            args = e;
        };

        var source = new ObjectRegistrationSource();
        registryBuilder.AddRegistrationSource(source);

        Assert.Same(registryBuilder, sender);
        Assert.NotNull(args);
        Assert.Same(registryBuilder, args.ComponentRegistry);
        Assert.Same(source, args.RegistrationSource);
    }

    [Fact]
    [SuppressMessage("CA2000", "CA2000", Justification = "The container disposes of the registrations and their activators.")]
    public void Register_ServicesNotAnArray()
    {
        // The registration builders create registrations that hold an array of services; a registration created
        // directly may hold any sequence.
        var startable = new StartableComponent();
        var builder = new ContainerBuilder();
        builder.RegisterComponent(Factory.CreateSingletonRegistration(
            new List<Service> { new TypedService(typeof(StartableComponent)), new TypedService(typeof(IStartable)) },
            Factory.CreateProvidedInstanceActivator(startable)));
        builder.RegisterComponent(Factory.CreateSingletonRegistration(
            new List<Service> { new TypedService(typeof(object)) },
            Factory.CreateReflectionActivator(typeof(object))));

        using var container = builder.Build();

        Assert.Equal(1, startable.StartCount);
        Assert.Same(startable, container.Resolve<StartableComponent>());
        Assert.IsType<object>(container.Resolve<object>());
    }

    private sealed class StartableComponent : IStartable
    {
        public int StartCount
        {
            get; private set;
        }

        public void Start() => StartCount++;
    }

    private interface IFirstService
    {
    }

    private interface ISecondService
    {
    }

    private class BothServices : IFirstService, ISecondService
    {
    }

    [Fact]
    public void RegistrationsFor_PerScopeSourceSkippedForIsolatedService()
    {
        using var tracker = new DefaultRegisteredServicesTracker();
        using var builder = new ComponentRegistryBuilder(tracker, new Dictionary<string, object?>());
        builder.AddRegistrationSource(new MultiServicePerScopeSource());

        var registry = builder.Build();

        // Querying the first service drains the source, which also provides the second service, so
        // the implementation is held against that source for the second service.
        Assert.NotEmpty(registry.RegistrationsFor(new TypedService(typeof(IFirstService))));
        Assert.Equal(1, HeldCount(tracker));

        // The second service is now queried as isolated. The per-scope source is skipped, so the
        // held implementation is never applied - and must not be left behind either.
        registry.RegistrationsFor(new ScopeIsolatedService(new TypedService(typeof(ISecondService))));

        Assert.Equal(0, HeldCount(tracker));
    }

    [Fact]
    public void RegistrationsFor_ServiceNotIsolated()
    {
        using var tracker = new DefaultRegisteredServicesTracker();
        using var builder = new ComponentRegistryBuilder(tracker, new Dictionary<string, object?>());
        builder.AddRegistrationSource(new MultiServicePerScopeSource());

        var registry = builder.Build();

        Assert.NotEmpty(registry.RegistrationsFor(new TypedService(typeof(IFirstService))));
        Assert.Equal(1, HeldCount(tracker));

        // The ordinary path drains the source and takes the held implementation rather than querying
        // the source a second time, so both services share the one component.
        var first = Assert.Single(registry.RegistrationsFor(new TypedService(typeof(IFirstService))));
        var second = Assert.Single(registry.RegistrationsFor(new TypedService(typeof(ISecondService))));

        Assert.Same(first, second);
        Assert.Equal(0, HeldCount(tracker));
    }

    private static int HeldCount(DefaultRegisteredServicesTracker tracker)
    {
        var field = typeof(DefaultRegisteredServicesTracker)
            .GetField("_deferredSourceImplementations", BindingFlags.NonPublic | BindingFlags.Instance);

        Assert.NotNull(field);

        var value = field.GetValue(tracker);

        return value is null ? 0 : ((System.Collections.ICollection)value).Count;
    }

    /// <summary>
    /// A per-scope source in the shape a consumer can produce by adding a service to
    /// AnyConcreteTypeNotAlreadyRegisteredSource through its registration configuration: one
    /// component exposing two services, from a source that is skipped for isolated queries.
    /// </summary>
    private sealed class MultiServicePerScopeSource : IRegistrationSource, IPerScopeRegistrationSource
    {
        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is not IServiceWithType swt ||
                (swt.ServiceType != typeof(IFirstService) && swt.ServiceType != typeof(ISecondService)))
            {
                yield break;
            }

#pragma warning disable CA2000 // Activator lifetime is controlled by the registry.
            yield return new ComponentRegistration(
                Guid.NewGuid(),
                new DelegateActivator(typeof(BothServices), (_, _) => new BothServices()),
                new CurrentScopeLifetime(),
                InstanceSharing.None,
                InstanceOwnership.OwnedByLifetimeScope,
                new Service[]
                {
                    new TypedService(typeof(IFirstService)),
                    new TypedService(typeof(ISecondService)),
                },
                new Dictionary<string, object?>());
#pragma warning restore CA2000
        }
    }
}
