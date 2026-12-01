// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Registration;

namespace Autofac.Specification.Test.KeyedServices;

// Tests here mimic the keyed service tests from
// Microsoft.Extensions.DependencyInjection.Specification.Tests.
//
// https://github.com/dotnet/runtime/blob/main/src/libraries/Microsoft.Extensions.DependencyInjection.Specification.Tests/src/KeyedDependencyInjectionSpecificationTests.cs
//
// Some of the tests have been modified or omitted based on what core Autofac
// actually supports.
//
// - Autofac does not support null keys (which is the same as register-by-type).
// - Autofac injects the keyed value into constructors or properties that are
//   explicitly decorated with the ServiceKeyAttribute from Autofac. This is the
//   same concept as the MEDI attribute but not the same literal type.
// - Autofac scopes and injected ILifetimeScope behave slightly differently than
//   MEDI's IServiceScope and injected IServiceProvider, so some of the scope
//   related tests have been omitted or modified.
// - Autofac KeyFilterAttribute/WithAttributeFiltering does not REQUIRE the
//   presence of the keyed service. If the injection can fall back to an
//   unkeyed/typed service, that is allowed.
public class AnyKeyTests
{
    private class TestServiceA
    {
    }

    private class TestServiceB
    {
    }

    private interface IService
    {
    }

    private class Service : IService
    {
        private readonly string _id;

        public Service() => _id = Guid.NewGuid().ToString();

        public Service([ServiceKey] string id) => _id = id;

        public override string ToString() => _id;
    }

    private class FakeService : IFakeSingletonService, IFakeOpenGenericService<PocoClass>
    {
        public PocoClass? Value
        {
            get; set;
        }
    }

    private interface IFakeSingletonService
    {
    }

    private interface IFakeOpenGenericService<out TValue>
        where TValue : class?
    {
        TValue? Value
        {
            get;
        }
    }

    private class PocoClass
    {
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnyKeyQueryOrdersConstructorRegistrationsPerServiceType(bool anyKeyQueryBeforeSingletonQueries)
    {
        // Test ordering and slot assignments when DI calls the service's constructor
        // across keyed services with different service types and keys.
        var builder = new ContainerBuilder();

        // Interweave these to check that the slot \ ordering logic is correct.
        // Each unique key + its service Type maintains their own slot in a AnyKey query.
        builder.RegisterType<TestServiceA>().Keyed<TestServiceA>("key1").SingleInstance();
        builder.RegisterType<TestServiceB>().Keyed<TestServiceB>("key1").SingleInstance();
        builder.RegisterType<TestServiceA>().Keyed<TestServiceA>("key2").SingleInstance();
        builder.RegisterType<TestServiceB>().Keyed<TestServiceB>("key2").SingleInstance();
        builder.RegisterType<TestServiceA>().Keyed<TestServiceA>("key3").SingleInstance();
        builder.RegisterType<TestServiceB>().Keyed<TestServiceB>("key3").SingleInstance();

        var provider = builder.Build();

        TestServiceA[] allInstancesA = null!;
        TestServiceB[] allInstancesB = null!;

        if (anyKeyQueryBeforeSingletonQueries)
        {
            DoAnyKeyQuery();
        }

        var serviceA1 = provider.ResolveKeyed<TestServiceA>("key1");
        var serviceB1 = provider.ResolveKeyed<TestServiceB>("key1");
        var serviceA2 = provider.ResolveKeyed<TestServiceA>("key2");
        var serviceB2 = provider.ResolveKeyed<TestServiceB>("key2");
        var serviceA3 = provider.ResolveKeyed<TestServiceA>("key3");
        var serviceB3 = provider.ResolveKeyed<TestServiceB>("key3");

        if (!anyKeyQueryBeforeSingletonQueries)
        {
            DoAnyKeyQuery();
        }

        Assert.Equal(
            new[] { serviceA1, serviceA2, serviceA3 },
            allInstancesA);

        Assert.Equal(
            new[] { serviceB1, serviceB2, serviceB3 },
            allInstancesB);

        void DoAnyKeyQuery()
        {
            var allA = provider.ResolveKeyed<IEnumerable<TestServiceA>>(KeyedService.AnyKey);
            var allB = provider.ResolveKeyed<IEnumerable<TestServiceB>>(KeyedService.AnyKey);

            // Verify caching returns the same IEnumerable<> instance.
            Assert.Same(allA, provider.ResolveKeyed<IEnumerable<TestServiceA>>(KeyedService.AnyKey));
            Assert.Same(allB, provider.ResolveKeyed<IEnumerable<TestServiceB>>(KeyedService.AnyKey));

            allInstancesA = allA.ToArray();
            allInstancesB = allB.ToArray();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnyKeyQueryOrdersDuplicateKeyConstructorRegistrationsPerServiceType(bool anyKeyQueryBeforeSingletonQueries)
    {
        // Test ordering and slot assignments when DI calls the service's constructor
        // across keyed services with different service types with duplicate keys.
        var builder = new ContainerBuilder();

        // Interweave these to check that the slot \ ordering logic is correct.
        // Each unique key + its service Type maintains their own slot in a AnyKey query.
        builder.RegisterType<TestServiceA>().Keyed<TestServiceA>("key").SingleInstance();
        builder.RegisterType<TestServiceB>().Keyed<TestServiceB>("key").SingleInstance();
        builder.RegisterType<TestServiceA>().Keyed<TestServiceA>("key").SingleInstance();
        builder.RegisterType<TestServiceB>().Keyed<TestServiceB>("key").SingleInstance();
        builder.RegisterType<TestServiceA>().Keyed<TestServiceA>("key").SingleInstance();
        builder.RegisterType<TestServiceB>().Keyed<TestServiceB>("key").SingleInstance();

        var provider = builder.Build();

        TestServiceA[] allInstancesA = null!;
        TestServiceB[] allInstancesB = null!;

        if (anyKeyQueryBeforeSingletonQueries)
        {
            DoAnyKeyQuery();
        }

        var serviceA = provider.ResolveKeyed<TestServiceA>("key");
        Assert.Same(serviceA, provider.ResolveKeyed<TestServiceA>("key"));

        var serviceB = provider.ResolveKeyed<TestServiceB>("key");
        Assert.Same(serviceB, provider.ResolveKeyed<TestServiceB>("key"));

        if (!anyKeyQueryBeforeSingletonQueries)
        {
            DoAnyKeyQuery();
        }

        // An AnyKey query we get back the last registered service for duplicates.
        // The first and second services are effectively hidden unless we query all.
        Assert.Equal(3, allInstancesA.Length);
        Assert.Same(serviceA, allInstancesA[2]);
        Assert.NotSame(serviceA, allInstancesA[1]);
        Assert.NotSame(serviceA, allInstancesA[0]);
        Assert.NotSame(allInstancesA[0], allInstancesA[1]);

        Assert.Equal(3, allInstancesB.Length);
        Assert.Same(serviceB, allInstancesB[2]);
        Assert.NotSame(serviceB, allInstancesB[1]);
        Assert.NotSame(serviceB, allInstancesB[0]);
        Assert.NotSame(allInstancesB[0], allInstancesB[1]);

        void DoAnyKeyQuery()
        {
            var allA = provider.ResolveKeyed<IEnumerable<TestServiceA>>(KeyedService.AnyKey);
            var allB = provider.ResolveKeyed<IEnumerable<TestServiceB>>(KeyedService.AnyKey);

            // Verify caching returns the same IEnumerable<> instances.
            Assert.Same(allA, provider.ResolveKeyed<IEnumerable<TestServiceA>>(KeyedService.AnyKey));
            Assert.Same(allB, provider.ResolveKeyed<IEnumerable<TestServiceB>>(KeyedService.AnyKey));

            allInstancesA = allA.ToArray();
            allInstancesB = allB.ToArray();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnyKeyQueryOrdersDuplicateKeyProvidedInstancesPerServiceType(bool anyKeyQueryBeforeSingletonQueries)
    {
        // Test ordering and slot assignments when service is provided
        // across keyed services with different service types with duplicate keys.
        var builder = new ContainerBuilder();

        TestServiceA serviceA1 = new();
        TestServiceA serviceA2 = new();
        TestServiceA serviceA3 = new();
        TestServiceB serviceB1 = new();
        TestServiceB serviceB2 = new();
        TestServiceB serviceB3 = new();

        // Interweave these to check that the slot \ ordering logic is correct.
        // Each unique key + its service Type maintains their own slot in a AnyKey query.
        builder.RegisterInstance(serviceA1).Keyed<TestServiceA>("key");
        builder.RegisterInstance(serviceB1).Keyed<TestServiceB>("key");
        builder.RegisterInstance(serviceA2).Keyed<TestServiceA>("key");
        builder.RegisterInstance(serviceB2).Keyed<TestServiceB>("key");
        builder.RegisterInstance(serviceA3).Keyed<TestServiceA>("key");
        builder.RegisterInstance(serviceB3).Keyed<TestServiceB>("key");

        var provider = builder.Build();

        TestServiceA[] allInstancesA = null!;
        TestServiceB[] allInstancesB = null!;

        if (anyKeyQueryBeforeSingletonQueries)
        {
            DoAnyKeyQuery();
        }

        // We get back the last registered service for duplicates.
        Assert.Same(serviceA3, provider.ResolveKeyed<TestServiceA>("key"));
        Assert.Same(serviceB3, provider.ResolveKeyed<TestServiceB>("key"));

        if (!anyKeyQueryBeforeSingletonQueries)
        {
            DoAnyKeyQuery();
        }

        Assert.Equal(
            new[] { serviceA1, serviceA2, serviceA3 },
            allInstancesA);

        Assert.Equal(
            new[] { serviceB1, serviceB2, serviceB3 },
            allInstancesB);

        void DoAnyKeyQuery()
        {
            var allA = provider.ResolveKeyed<IEnumerable<TestServiceA>>(KeyedService.AnyKey);
            var allB = provider.ResolveKeyed<IEnumerable<TestServiceB>>(KeyedService.AnyKey);

            // Verify caching returns the same items.
            Assert.Equal(allA, provider.ResolveKeyed<IEnumerable<TestServiceA>>(KeyedService.AnyKey));
            Assert.Equal(allB, provider.ResolveKeyed<IEnumerable<TestServiceB>>(KeyedService.AnyKey));

            allInstancesA = allA.ToArray();
            allInstancesB = allB.ToArray();
        }
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AnyKeyQueryOrdersProvidedInstancesPerServiceType(bool anyKeyQueryBeforeSingletonQueries)
    {
        // Test ordering and slot assignments when service is provided
        // across keyed services with different service types and keys.
        var builder = new ContainerBuilder();

        TestServiceA serviceA1 = new();
        TestServiceA serviceA2 = new();
        TestServiceA serviceA3 = new();
        TestServiceB serviceB1 = new();
        TestServiceB serviceB2 = new();
        TestServiceB serviceB3 = new();

        // Interweave these to check that the slot \ ordering logic is correct.
        // Each unique key + its service Type maintains their own slot in a AnyKey query.
        builder.RegisterInstance(serviceA1).Keyed<TestServiceA>("key1");
        builder.RegisterInstance(serviceB1).Keyed<TestServiceB>("key1");
        builder.RegisterInstance(serviceA2).Keyed<TestServiceA>("key2");
        builder.RegisterInstance(serviceB2).Keyed<TestServiceB>("key2");
        builder.RegisterInstance(serviceA3).Keyed<TestServiceA>("key3");
        builder.RegisterInstance(serviceB3).Keyed<TestServiceB>("key3");

        var provider = builder.Build();

        TestServiceA[] allInstancesA = null!;
        TestServiceB[] allInstancesB = null!;

        if (anyKeyQueryBeforeSingletonQueries)
        {
            DoAnyKeyQuery();
        }

        var fromServiceA1 = provider.ResolveKeyed<TestServiceA>("key1");
        var fromServiceA2 = provider.ResolveKeyed<TestServiceA>("key2");
        var fromServiceA3 = provider.ResolveKeyed<TestServiceA>("key3");
        Assert.Same(serviceA1, fromServiceA1);
        Assert.Same(serviceA2, fromServiceA2);
        Assert.Same(serviceA3, fromServiceA3);

        var fromServiceB1 = provider.ResolveKeyed<TestServiceB>("key1");
        var fromServiceB2 = provider.ResolveKeyed<TestServiceB>("key2");
        var fromServiceB3 = provider.ResolveKeyed<TestServiceB>("key3");
        Assert.Same(serviceB1, fromServiceB1);
        Assert.Same(serviceB2, fromServiceB2);
        Assert.Same(serviceB3, fromServiceB3);

        if (!anyKeyQueryBeforeSingletonQueries)
        {
            DoAnyKeyQuery();
        }

        Assert.Equal(
            new[] { serviceA1, serviceA2, serviceA3 },
            allInstancesA);

        Assert.Equal(
            new[] { serviceB1, serviceB2, serviceB3 },
            allInstancesB);

        void DoAnyKeyQuery()
        {
            var allA = provider.ResolveKeyed<IEnumerable<TestServiceA>>(KeyedService.AnyKey);
            var allB = provider.ResolveKeyed<IEnumerable<TestServiceB>>(KeyedService.AnyKey);

            // Verify caching returns the same items.
            Assert.Equal(allA, provider.ResolveKeyed<IEnumerable<TestServiceA>>(KeyedService.AnyKey));
            Assert.Equal(allB, provider.ResolveKeyed<IEnumerable<TestServiceB>>(KeyedService.AnyKey));

            allInstancesA = allA.ToArray();
            allInstancesB = allB.ToArray();
        }
    }

    [Fact]
    public void ResolveAnyKeyWithInjectedKeyedParameter()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<Service>().Keyed<IService>("a");
        builder.RegisterType<Service>().Keyed<IService>("b");
        var provider = builder.Build();

        var services = provider.ResolveKeyed<IEnumerable<IService>>(KeyedService.AnyKey).ToList();
        Assert.Equal(2, services.Count);
        Assert.Equal("a", services[0].ToString());
        Assert.Equal("b", services[1].ToString());
    }

    [Fact]
    public void ResolveKeyedServiceSingletonFactoryWithAnyKey()
    {
        var builder = new ContainerBuilder();
        builder
            .Register<IService>((ctx, p) =>
            {
                var key = p.KeyedServiceKey<string>();
                return new Service(key);
            })
            .Keyed<IService>(KeyedService.AnyKey)
            .SingleInstance();

        var provider = builder.Build();

        Assert.Throws<ComponentNotRegisteredException>(() => provider.Resolve<IService>());

        for (var i = 0; i < 3; i++)
        {
            var key = "service" + i;
            var s1 = provider.ResolveKeyed<IService>(key);
            var s2 = provider.ResolveKeyed<IService>(key);
            Assert.Same(s1, s2);
            Assert.Equal(key, s1.ToString());
        }
    }

    [Fact]
    public void ResolveKeyedServiceSingletonInstanceWithAnyKey()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<Service>().Keyed<IService>(KeyedService.AnyKey).SingleInstance();

        var provider = builder.Build();

        Assert.Throws<ComponentNotRegisteredException>(() => provider.Resolve<IService>());

        var serviceKey1 = "some-key";
        var svc1 = provider.ResolveKeyed<IService>(serviceKey1);
        Assert.NotNull(svc1);
        Assert.Equal(serviceKey1, svc1.ToString());

        var serviceKey2 = "some-other-key";
        var svc2 = provider.ResolveKeyed<IService>(serviceKey2);
        Assert.NotNull(svc2);
        Assert.Equal(serviceKey2, svc2.ToString());
    }

    [Fact]
    public void ResolveKeyedServiceTransientTypeWithAnyKey()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<Service>().Keyed<IService>(KeyedService.AnyKey);

        var provider = builder.Build();

        Assert.Throws<ComponentNotRegisteredException>(() => provider.Resolve<IService>());
        var first = provider.ResolveKeyed<IService>("service1");
        var second = provider.ResolveKeyed<IService>("service1");
        Assert.NotSame(first, second);
    }

    [Fact]
    public void ResolveKeyedServicesAnyKey()
    {
        var service1 = new Service();
        var service2 = new Service();
        var service3 = new Service();
        var service4 = new Service();
        var service5 = new Service();
        var service6 = new Service();
        var builder = new ContainerBuilder();
        builder.RegisterInstance<IService>(service1).Keyed<IService>("first-service");
        builder.RegisterInstance<IService>(service2).Keyed<IService>("service");
        builder.RegisterInstance<IService>(service3).Keyed<IService>("service");
        builder.RegisterInstance<IService>(service4).Keyed<IService>("service");
        builder.RegisterInstance<IService>(service5);
        builder.RegisterInstance<IService>(service6);

        var provider = builder.Build();

        // Return all services registered with a non null key
        var allServices = provider.ResolveKeyed<IEnumerable<IService>>(KeyedService.AnyKey).ToList();
        Assert.Equal(4, allServices.Count);
        Assert.Equal(new[] { service1, service2, service3, service4 }, allServices);

        // Check again (caching)
        var allServices2 = provider.ResolveKeyed<IEnumerable<IService>>(KeyedService.AnyKey).ToList();
        Assert.Equal(allServices, allServices2);
    }

    [Fact]
    public void ResolveKeyedServicesAnyKeyOrdering()
    {
        var builder = new ContainerBuilder();
        var service1 = new Service();
        var service2 = new Service();
        var service3 = new Service();

        builder.RegisterInstance<IService>(service1).Keyed<IService>("A-service");
        builder.RegisterInstance<IService>(service2).Keyed<IService>("B-service");
        builder.RegisterInstance<IService>(service3).Keyed<IService>("A-service");

        var provider = builder.Build();

        // The order should be in registration order, and not grouped by key for example.
        // Although this isn't necessarily a requirement, it is the current behavior.
        Assert.Equal(
            new[] { service1, service2, service3 },
            provider.ResolveKeyed<IEnumerable<IService>>(KeyedService.AnyKey));
    }

    [Fact]
    public void ResolveKeyedServicesAnyKeyWithAnyKeyRegistration()
    {
        var service1 = new Service();
        var service2 = new Service();
        var service3 = new Service();
        var service4 = new Service();
        var service5 = new Service();
        var service6 = new Service();
        var builder = new ContainerBuilder();
        builder.Register<IService>(ctx => new Service()).Keyed<IService>(KeyedService.AnyKey);
        builder.RegisterInstance<IService>(service1).Keyed<IService>("first-service");
        builder.RegisterInstance<IService>(service2).Keyed<IService>("service");
        builder.RegisterInstance<IService>(service3).Keyed<IService>("service");
        builder.RegisterInstance<IService>(service4).Keyed<IService>("service");
        builder.RegisterInstance<IService>(service5);
        builder.RegisterInstance<IService>(service6);

        var provider = builder.Build();

        _ = provider.ResolveKeyed<IService>("something-else");
        _ = provider.ResolveKeyed<IService>("something-else-again");

        // Return all services registered with a non null key, but not the one "created" with KeyedService.AnyKey,
        // nor the KeyedService.AnyKey registration
        var allServices = provider.ResolveKeyed<IEnumerable<IService>>(KeyedService.AnyKey).ToList();
        Assert.Equal(4, allServices.Count);
        Assert.Equal(new[] { service1, service2, service3, service4 }, allServices);

        var someKeyedServices = provider.ResolveKeyed<IEnumerable<IService>>("service").ToList();
        Assert.Equal(new[] { service2, service3, service4 }, someKeyedServices);

        var unkeyedServices = provider.Resolve<IEnumerable<IService>>().ToList();
        Assert.Equal(new[] { service5, service6 }, unkeyedServices);
    }

    [Fact]
    public void ResolveKeyedServicesSingletonInstanceWithAnyKey()
    {
        var service1 = new FakeService();
        var service2 = new FakeService();

        var builder = new ContainerBuilder();
        builder.RegisterInstance<IFakeOpenGenericService<PocoClass>>(service1).Keyed<IFakeOpenGenericService<PocoClass>>(KeyedService.AnyKey);
        builder.RegisterInstance<IFakeOpenGenericService<PocoClass>>(service2).Keyed<IFakeOpenGenericService<PocoClass>>("some-key");

        var provider = builder.Build();

        var services = provider.ResolveKeyed<IEnumerable<IFakeOpenGenericService<PocoClass>>>("some-key").ToList();
        Assert.Equal(new[] { service2 }, services);
    }

    private interface IDummyService
    {
    }

    private sealed class DummyService : IDummyService
    {
    }

    private sealed class OtherDummyService : IDummyService
    {
    }

    [Fact]
    public void ResolveKeyedAdapterNotSharedAcrossScopeRegistries()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<DummyService>().Keyed<DummyService>(KeyedService.AnyKey);
        using var container = builder.Build();
        using var scope = container.BeginLifetimeScope(b => { });

        container.ResolveKeyed<DummyService>("key");
        scope.ResolveKeyed<DummyService>("key");

        var service = new KeyedService("key", typeof(DummyService));
        Assert.True(container.ComponentRegistry.TryGetServiceRegistration(service, out var fromContainer));
        Assert.True(scope.ComponentRegistry.TryGetServiceRegistration(service, out var fromScope));
        Assert.NotSame(fromContainer.Registration, fromScope.Registration);
    }

    // Issue #1497: disposing the scope that first resolved the key used to dispose
    // the adapter every other scope was handed.
    [Fact]
    public void ResolveKeyedAdapterUsableAfterAnotherScopeIsDisposed()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<DummyService>().Keyed<DummyService>(KeyedService.AnyKey);
        using var container = builder.Build();

        using (var first = container.BeginLifetimeScope(b => { }))
        {
            first.ResolveKeyed<DummyService>("key");
        }

        using var second = container.BeginLifetimeScope(b => { });

        Assert.NotNull(second.ResolveKeyed<DummyService>("key"));
    }

    // Issue #1497: a registry that adds middleware as components are registered
    // used to get an adapter whose pipeline another registry had already built.
    [Fact]
    public void ResolveKeyedScopeRegistryCanAddPipelineMiddleware()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<DummyService>().Keyed<DummyService>(KeyedService.AnyKey);
        using var container = builder.Build();
        container.ResolveKeyed<DummyService>("key");

        using var scope = container.BeginLifetimeScope(b =>
            b.ComponentRegistryBuilder.Registered += (sender, e) =>
                e.ComponentRegistration.PipelineBuilding += (sender, pipeline) => { });

        Assert.NotNull(scope.ResolveKeyed<DummyService>("key"));
    }

    [Fact]
    public void ResolveKeyedSiblingScopesUseTheirOwnAnyKeyRegistration()
    {
        var builder = new ContainerBuilder();
        using var container = builder.Build();
        using var scope1 = container.BeginLifetimeScope(
            b => b.RegisterType<DummyService>().As<IDummyService>().Keyed<IDummyService>(KeyedService.AnyKey));
        using var scope2 = container.BeginLifetimeScope(
            b => b.RegisterType<OtherDummyService>().As<IDummyService>().Keyed<IDummyService>(KeyedService.AnyKey));

        Assert.IsType<DummyService>(scope1.ResolveKeyed<IDummyService>("key"));
        Assert.IsType<OtherDummyService>(scope2.ResolveKeyed<IDummyService>("key"));
    }

    private sealed class AnyKeyService
    {
    }

    [Fact]
    public void ResolveKeyedWithAnyKeyReturnsEveryKeyedRegistration()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<AnyKeyService>().Keyed<AnyKeyService>("first");
        builder.RegisterType<AnyKeyService>().Keyed<AnyKeyService>("second");
        using var container = builder.Build();

        var services = container.ResolveKeyed<IEnumerable<AnyKeyService>>(KeyedService.AnyKey).ToList();

        Assert.Equal(2, services.Count);
    }

    [Fact]
    public void TryResolveKeyedWithAnyKeyReturnsKeyedRegistrations()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<AnyKeyService>().Keyed<AnyKeyService>("only");
        using var container = builder.Build();

        var result = container.TryResolveKeyed<IEnumerable<AnyKeyService>>(KeyedService.AnyKey, out var services);

        Assert.True(result);
        Assert.NotNull(services);
        Assert.Single(services);
    }
}
