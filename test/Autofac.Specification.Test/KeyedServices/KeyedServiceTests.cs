// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Registration;
using Autofac.Features.AttributeFilters;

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
public class KeyedServiceTests
{
    [Fact]
    public void CombinationalRegistration()
    {
        Service service1 = new();
        Service service2 = new();
        Service keyedService1 = new();
        Service keyedService2 = new();
        Service anyKeyService1 = new();
        Service anyKeyService2 = new();

        var builder = new ContainerBuilder();
        builder.RegisterInstance<IService>(service1);
        builder.RegisterInstance<IService>(service2);
        builder.RegisterInstance<IService>(anyKeyService1).Keyed<IService>(KeyedService.AnyKey);
        builder.RegisterInstance<IService>(anyKeyService2).Keyed<IService>(KeyedService.AnyKey);
        builder.RegisterInstance<IService>(keyedService1).Keyed<IService>("keyedService");
        builder.RegisterInstance<IService>(keyedService2).Keyed<IService>("keyedService");

        var provider = builder.Build();

        /*
         * Table for what results are included:
         *
         * Query                                   | Keyed? | Unkeyed? | AnyKey? |
         * -----------------------------------------------------------------------
         * Resolve<IEnumerable<Type>>              | no     | yes      | no      |
         * Resolve<Type>                           | no     | yes      | no      |
         *
         * ResolveKeyed<IEnumerable<Type>>(AnyKey) | yes    | no       | no      |
         * ResolveKeyed<Type>(AnyKey)              | throw  | throw    | throw   |
         *
         * ResolveKeyed<IEnumerable<Type>>(key)    | yes    | no       | no      |
         * ResolveKeyed<Type>(key)                 | yes    | no       | yes     |
         *
         * Summary:
         * - Autofac does not support null keys, so there is no concept of differentiating between null key and unkeyed.
         * - In MEDI, a null key is the same as unkeyed. This allows their KeyedServices APIs to support both keyed and unkeyed.
         * - AnyKey is a special case of Keyed.
         * - AnyKey registrations are not returned with GetKeyedServices(AnyKey) and GetKeyedService(AnyKey) always throws.
         * - For IEnumerable, the ordering of the results are in registration order.
         * - For a singleton resolve, the last match wins.
         */

        // Unkeyed (register by type).
        Assert.Equal(
            new[] { service1, service2 },
            provider.Resolve<IEnumerable<IService>>());

        Assert.Equal(service2, provider.Resolve<IService>());

        // AnyKey.
        Assert.Equal(
            new[] { keyedService1, keyedService2 },
            provider.ResolveKeyed<IEnumerable<IService>>(KeyedService.AnyKey));

        Assert.Throws<DependencyResolutionException>(() => provider.ResolveKeyed<IService>(KeyedService.AnyKey));

        // Keyed.
        Assert.Equal(
            new[] { keyedService1, keyedService2 },
            provider.ResolveKeyed<IEnumerable<IService>>("keyedService"));

        Assert.Equal(keyedService2, provider.ResolveKeyed<IService>("keyedService"));
    }

    [Fact]
    public void ResolveKeyedGenericServices()
    {
        var service1 = new FakeService();
        var service2 = new FakeService();
        var service3 = new FakeService();
        var service4 = new FakeService();
        var builder = new ContainerBuilder();
        builder.RegisterInstance<IFakeOpenGenericService<PocoClass>>(service1).Keyed<IFakeOpenGenericService<PocoClass>>("first-service");
        builder.RegisterInstance<IFakeOpenGenericService<PocoClass>>(service2).Keyed<IFakeOpenGenericService<PocoClass>>("service");
        builder.RegisterInstance<IFakeOpenGenericService<PocoClass>>(service3).Keyed<IFakeOpenGenericService<PocoClass>>("service");
        builder.RegisterInstance<IFakeOpenGenericService<PocoClass>>(service4).Keyed<IFakeOpenGenericService<PocoClass>>("service");

        var provider = builder.Build();

        var firstSvc = provider.ResolveKeyed<IEnumerable<IFakeOpenGenericService<PocoClass>>>("first-service").ToList();
        Assert.Single(firstSvc);
        Assert.Same(service1, firstSvc[0]);

        var services = provider.ResolveKeyed<IEnumerable<IFakeOpenGenericService<PocoClass>>>("service").ToList();
        Assert.Equal(new[] { service2, service3, service4 }, services);
    }

    [Fact]
    public void ResolveKeyedOpenGenericService()
    {
        var builder = new ContainerBuilder();
        builder.RegisterGeneric(typeof(FakeOpenGenericService<>)).Keyed("my-service", typeof(IFakeOpenGenericService<>));
        builder.RegisterType<FakeService>().As<IFakeSingletonService>().SingleInstance();
        var provider = builder.Build();

        // Act
        var genericService = provider.ResolveKeyed<IFakeOpenGenericService<IFakeSingletonService>>("my-service");
        var singletonService = provider.Resolve<IFakeSingletonService>();

        // Assert
        Assert.Same(singletonService, genericService.Value);
    }

    [Fact]
    public void ResolveKeyedReturnsKeyedRegistration()
    {
        var myKey = new object();
        var component = new object();

        var cb = new ContainerBuilder();
        cb.Register(c => component).Keyed<object>(myKey);
        var container = cb.Build();

        var o = container.ResolveKeyed<object>(myKey);
        Assert.Same(component, o);
    }

    [Fact]
    public void ResolveKeyedScopedFromScopeServiceProvider()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<Service>().Keyed<IService>("key").InstancePerLifetimeScope();

        var provider = builder.Build();
        var scopeA = provider.BeginLifetimeScope();
        var scopeB = provider.BeginLifetimeScope();

        Assert.Throws<ComponentNotRegisteredException>(() => scopeA.Resolve<IService>());
        Assert.Throws<ComponentNotRegisteredException>(() => scopeB.Resolve<IService>());

        Assert.Throws<DependencyResolutionException>(() => scopeA.ResolveKeyed<IService>(KeyedService.AnyKey));
        Assert.Throws<DependencyResolutionException>(() => scopeB.ResolveKeyed<IService>(KeyedService.AnyKey));

        var serviceA1 = scopeA.ResolveKeyed<IService>("key");
        var serviceA2 = scopeA.ResolveKeyed<IService>("key");

        var serviceB1 = scopeB.ResolveKeyed<IService>("key");
        var serviceB2 = scopeB.ResolveKeyed<IService>("key");

        Assert.Same(serviceA1, serviceA2);
        Assert.Same(serviceB1, serviceB2);
        Assert.NotSame(serviceA1, serviceB1);
    }

    [Fact]
    public void ResolveKeyedService()
    {
        var service1 = new Service();
        var service2 = new Service();
        var builder = new ContainerBuilder();
        builder.RegisterInstance<IService>(service1).Keyed<IService>("service1");
        builder.RegisterInstance<IService>(service2).Keyed<IService>("service2");

        var provider = builder.Build();

        Assert.Throws<ComponentNotRegisteredException>(() => provider.Resolve<IService>());
        Assert.Same(service1, provider.ResolveKeyed<IService>("service1"));
        Assert.Same(service2, provider.ResolveKeyed<IService>("service2"));

        Assert.Throws<ComponentNotRegisteredException>(() => provider.Resolve(typeof(IService)));
        Assert.Same(service1, provider.ResolveKeyed("service1", typeof(IService)));
        Assert.Same(service2, provider.ResolveKeyed("service2", typeof(IService)));
    }

    [Fact]
    public void ResolveKeyedServiceOpenGenericWithKeyInjection()
    {
        var serviceKey = "this-is-my-service";
        var builder = new ContainerBuilder();
        builder.RegisterGeneric(typeof(KeyAwareGenericService<>)).Keyed(serviceKey, typeof(KeyAwareGenericService<>));
        builder.RegisterType<PocoClass>();

        var provider = builder.Build();

        Assert.Throws<ComponentNotRegisteredException>(() => provider.Resolve<KeyAwareGenericService<PocoClass>>());
        var svc = provider.ResolveKeyed<KeyAwareGenericService<PocoClass>>(serviceKey);
        Assert.NotNull(svc);
        Assert.Equal(serviceKey, svc.Key);
    }

    [Fact]
    public void ResolveKeyedServiceSingletonFactory()
    {
        var service = new Service();
        var builder = new ContainerBuilder();
        builder.Register<IService>(ctx => service).Keyed<IService>("service1").SingleInstance();

        var provider = builder.Build();

        Assert.Throws<ComponentNotRegisteredException>(() => provider.Resolve<IService>());
        Assert.Same(service, provider.ResolveKeyed<IService>("service1"));
        Assert.Same(service, provider.ResolveKeyed("service1", typeof(IService)));
    }

    [Fact]
    public void ResolveKeyedServiceSingletonInstance()
    {
        var service = new Service();
        var builder = new ContainerBuilder();
        builder.RegisterInstance<IService>(service).Keyed<IService>("service1");

        var provider = builder.Build();

        Assert.Throws<ComponentNotRegisteredException>(() => provider.Resolve<IService>());
        Assert.Same(service, provider.ResolveKeyed<IService>("service1"));
        Assert.Same(service, provider.ResolveKeyed("service1", typeof(IService)));
    }

    [Fact]
    public void ResolveKeyedServiceSingletonInstanceWithKeyInjection()
    {
        var serviceKey = "this-is-my-service";
        var builder = new ContainerBuilder();
        builder.RegisterType<Service>().Keyed<IService>(serviceKey).SingleInstance();

        var provider = builder.Build();

        Assert.Throws<ComponentNotRegisteredException>(() => provider.Resolve<IService>());
        var svc = provider.ResolveKeyed<IService>(serviceKey);
        Assert.NotNull(svc);
        Assert.Equal(serviceKey, svc.ToString());
    }

    [Fact]
    public void ResolveKeyedServiceSingletonInstanceWithKeyPropertyInjection()
    {
        var serviceKey = "this-is-my-service";
        var builder = new ContainerBuilder();
        builder.RegisterType<KeyAwarePropertyService>().Keyed<KeyAwarePropertyService>(serviceKey).PropertiesAutowired().SingleInstance();

        var provider = builder.Build();

        Assert.Throws<ComponentNotRegisteredException>(() => provider.Resolve<KeyAwarePropertyService>());
        var svc = provider.ResolveKeyed<KeyAwarePropertyService>(serviceKey);
        Assert.NotNull(svc);
        Assert.Equal(serviceKey, svc.Key);
    }

    [Fact]
    public void ResolveKeyedServiceSingletonInstanceWithKeyedParameter()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<Service>().Keyed<IService>("service1").SingleInstance();
        builder.RegisterType<Service>().Keyed<IService>("service2").SingleInstance();
        builder.RegisterType<OtherService>().SingleInstance().WithAttributeFiltering();

        var provider = builder.Build();

        Assert.Throws<ComponentNotRegisteredException>(() => provider.Resolve<IService>());
        var svc = provider.Resolve<OtherService>();
        Assert.NotNull(svc);
        Assert.Equal("service1", svc.Service1.ToString());
        Assert.Equal("service2", svc.Service2.ToString());
    }

    [Fact]
    public void ResolveKeyedServiceSingletonType()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<Service>().Keyed<IService>("service1").SingleInstance();

        var provider = builder.Build();

        Assert.Throws<ComponentNotRegisteredException>(() => provider.Resolve<IService>());
        Assert.Equal(typeof(Service), provider.ResolveKeyed<IService>("service1").GetType());
    }

    [Fact]
    public void ResolveKeyedServiceTransientFactory()
    {
        var builder = new ContainerBuilder();
        builder
            .Register<IService>((ctx, p) =>
            {
                var key = p.KeyedServiceKey<string>();
                return new Service(key);
            })
            .Keyed<IService>("service1");

        var provider = builder.Build();

        Assert.Throws<ComponentNotRegisteredException>(() => provider.Resolve<IService>());
        var first = provider.ResolveKeyed<IService>("service1");
        var second = provider.ResolveKeyed<IService>("service1");
        Assert.NotSame(first, second);
        Assert.Equal("service1", first.ToString());
        Assert.Equal("service1", second.ToString());
    }

    [Fact]
    public void ResolveKeyedServiceTransientType()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<Service>().Keyed<IService>("service1");

        var provider = builder.Build();

        Assert.Throws<ComponentNotRegisteredException>(() => provider.Resolve<IService>());
        var first = provider.ResolveKeyed<IService>("service1");
        var second = provider.ResolveKeyed<IService>("service1");
        Assert.NotSame(first, second);
    }

    [Fact]
    public void ResolveKeyedServiceWithDeepHierarchyAndNoServiceKey()
    {
        // Issue #1480: A multi-level hierarchy with no [ServiceKey] anywhere resolves normally -
        // the base-type walk terminates without requiring the key parameter.
        var builder = new ContainerBuilder();
        builder.RegisterType<DeepLevel3>().Keyed<DeepLevel3>("no-attribute").PropertiesAutowired();
        var provider = builder.Build();

        var svc = provider.ResolveKeyed<DeepLevel3>("no-attribute");

        Assert.NotNull(svc);
    }

    [Fact]
    public void ResolveKeyedServiceWithKeyedParameterThrowsWhenFirstParameterNotRegistered()
    {
        var builder = new ContainerBuilder();

        // We are not registering "service1" and "service2" keyed IService services and OtherService requires them.
        builder.RegisterType<OtherService>().SingleInstance().WithAttributeFiltering();

        var provider = builder.Build();

        Assert.Throws<ComponentNotRegisteredException>(() => provider.Resolve<IService>());
        Assert.Throws<DependencyResolutionException>(() => provider.Resolve<OtherService>());
    }

    [Fact]
    public void ResolveKeyedServiceWithKeyedParameterThrowsWhenSecondParameterNotRegistered()
    {
        var builder = new ContainerBuilder();

        builder.RegisterType<Service>().Keyed<IService>("service1").SingleInstance();

        // We are missing the registration for "service2" here and OtherService requires it.
        builder.RegisterType<OtherService>().SingleInstance().WithAttributeFiltering();

        var provider = builder.Build();

        Assert.Throws<ComponentNotRegisteredException>(() => provider.Resolve<IService>());
        Assert.Throws<DependencyResolutionException>(() => provider.Resolve<OtherService>());
    }

    [Fact]
    public void ResolveKeyedServiceWithKeyedParameterUsesDefaultsWhenNotRegistered()
    {
        var builder = new ContainerBuilder();

        // We are not registering "service1" and "service2" keyed IService services and OtherServiceWithDefaultCtorArgs
        // specifies them but has argument defaults if missing.
        builder.RegisterType<OtherServiceWithDefaultCtorArgs>().SingleInstance().WithAttributeFiltering();

        var provider = builder.Build();

        Assert.Throws<ComponentNotRegisteredException>(() => provider.Resolve<IService>());
        Assert.NotNull(provider.Resolve<OtherServiceWithDefaultCtorArgs>());
    }

    [Fact]
    public void ResolveKeyedServiceWithPrivateServiceKeyPropertyOnBaseClass()
    {
        // Issue #1480: A private [ServiceKey] property on a base class is outside the injection
        // surface (public setters only), so the resolve succeeds with the property left unset.
        var builder = new ContainerBuilder();
        builder.RegisterType<DerivedFromPrivateKeyAwareBase>().Keyed<DerivedFromPrivateKeyAwareBase>("private-property").PropertiesAutowired();
        var provider = builder.Build();

        var svc = provider.ResolveKeyed<DerivedFromPrivateKeyAwareBase>("private-property");

        Assert.NotNull(svc);
        Assert.Null(svc.ReadPrivateKey());
    }

    [Fact]
    public void ResolveKeyedServiceWithRequiredServiceKeyPropertyOnBaseClass()
    {
        // Issue #1480: An inherited 'required' [ServiceKey] property receives the key even
        // without PropertiesAutowired, because required members are always populated.
        var builder = new ContainerBuilder();
        builder.RegisterType<DerivedFromRequiredKeyAwareBase>().Keyed<DerivedFromRequiredKeyAwareBase>("inherited-required");
        var provider = builder.Build();

        var svc = provider.ResolveKeyed<DerivedFromRequiredKeyAwareBase>("inherited-required");

        Assert.Equal("inherited-required", svc.Key);
    }

    [Fact]
    public void ResolveKeyedServiceWithServiceKeyConstructorParameterOnBaseClassOnly()
    {
        // Issue #1480: The base constructor parameter carries [ServiceKey], but the derived
        // constructor passes its own literal, so the key must not reach it.
        var builder = new ContainerBuilder();
        builder.RegisterType<DerivedPassingLiteralToKeyAwareBase>().Keyed<DerivedPassingLiteralToKeyAwareBase>("ignored-key");
        var provider = builder.Build();

        var svc = provider.ResolveKeyed<DerivedPassingLiteralToKeyAwareBase>("ignored-key");

        Assert.Equal("literal-from-derived", svc.Key);
    }

    [Fact]
    public void ResolveKeyedServiceWithServiceKeyConstructorParameterOnDeclaringType()
    {
        // Issue #1480: Baseline for the inherited cases - [ServiceKey] on the type's own constructor parameter.
        var builder = new ContainerBuilder();
        builder.RegisterType<OwnKeyConstructorService>().Keyed<OwnKeyConstructorService>("own-parameter");
        var provider = builder.Build();

        var svc = provider.ResolveKeyed<OwnKeyConstructorService>("own-parameter");

        Assert.Equal("own-parameter", svc.Key);
    }

    [Fact]
    public void ResolveKeyedServiceWithServiceKeyPropertyOnBaseClass()
    {
        // Issue #1480: A [ServiceKey] property inherited from a base class still receives the key.
        var builder = new ContainerBuilder();
        builder.RegisterType<DerivedFromKeyAwareBase>().Keyed<DerivedFromKeyAwareBase>("inherited-property").PropertiesAutowired();
        var provider = builder.Build();

        var svc = provider.ResolveKeyed<DerivedFromKeyAwareBase>("inherited-property");

        Assert.Equal("inherited-property", svc.Key);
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

    private class OtherService
    {
        public OtherService(
            [KeyFilter("service1")] IService service1,
            [KeyFilter("service2")] IService service2)
        {
            Service1 = service1;
            Service2 = service2;
        }

        public IService Service1
        {
            get;
        }

        public IService Service2
        {
            get;
        }
    }

    private class OtherServiceWithDefaultCtorArgs
    {
        public OtherServiceWithDefaultCtorArgs(
            [KeyFilter("service1")] IService? service1 = null,
            [KeyFilter("service2")] IService? service2 = null)
        {
            Service1 = service1;
            Service2 = service2;
        }

        public IService? Service1
        {
            get;
        }

        public IService? Service2
        {
            get;
        }
    }

    private class KeyAwarePropertyService
    {
        [ServiceKey]
        public object Key { get; set; } = default!;
    }

    private class KeyAwareGenericService<T>
    {
        public KeyAwareGenericService([ServiceKey] string key, T value)
        {
            Key = key;
            Value = value;
        }

        public string Key
        {
            get; set;
        }

        public T Value
        {
            get; set;
        }
    }

    private class SimpleParentWithDynamicKeyedService
    {
        private readonly ILifetimeScope _lifetimeScope;

        public SimpleParentWithDynamicKeyedService(ILifetimeScope lifetimeScope)
        {
            _lifetimeScope = lifetimeScope;
        }

        public ISimpleService GetService(string name) => _lifetimeScope.ResolveKeyed<ISimpleService>(name);
    }

    private interface ISimpleService
    {
    }

    private class SimpleService : ISimpleService
    {
    }

    private class AnotherSimpleService : ISimpleService
    {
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

    private class FakeOpenGenericService<TVal> : IFakeOpenGenericService<TVal>
        where TVal : class?
    {
        public FakeOpenGenericService(TVal value)
        {
            Value = value;
        }

        public TVal? Value
        {
            get;
        }
    }

    [Fact]
    public void ResolveKeyedServices()
    {
        var service1 = new Service();
        var service2 = new Service();
        var service3 = new Service();
        var service4 = new Service();
        var builder = new ContainerBuilder();
        builder.RegisterInstance<IService>(service1).Keyed<IService>("first-service");
        builder.RegisterInstance<IService>(service2).Keyed<IService>("service");
        builder.RegisterInstance<IService>(service3).Keyed<IService>("service");
        builder.RegisterInstance<IService>(service4).Keyed<IService>("service");

        var provider = builder.Build();

        var firstSvc = provider.ResolveKeyed<IEnumerable<IService>>("first-service").ToList();
        Assert.Single(firstSvc);
        Assert.Same(service1, firstSvc[0]);

        var services = provider.ResolveKeyed<IEnumerable<IService>>("service").ToList();
        Assert.Equal(new[] { service2, service3, service4 }, services);
    }

    [Fact]
    public void ResolveKeyedSingletonFromScopeServiceProvider()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<Service>().Keyed<IService>("key").SingleInstance();

        var provider = builder.Build();
        var scopeA = provider.BeginLifetimeScope();
        var scopeB = provider.BeginLifetimeScope();

        Assert.Throws<ComponentNotRegisteredException>(() => scopeA.Resolve<IService>());
        Assert.Throws<ComponentNotRegisteredException>(() => scopeB.Resolve<IService>());

        Assert.Throws<DependencyResolutionException>(() => scopeA.ResolveKeyed<IService>(KeyedService.AnyKey));
        Assert.Throws<DependencyResolutionException>(() => scopeB.ResolveKeyed<IService>(KeyedService.AnyKey));

        var serviceA1 = scopeA.ResolveKeyed<IService>("key");
        var serviceA2 = scopeA.ResolveKeyed<IService>("key");

        var serviceB1 = scopeB.ResolveKeyed<IService>("key");
        var serviceB2 = scopeB.ResolveKeyed<IService>("key");

        Assert.Same(serviceA1, serviceA2);
        Assert.Same(serviceB1, serviceB2);
        Assert.Same(serviceA1, serviceB1);
    }

    [Fact]
    public void ResolveKeyedTransientFromScopeServiceProvider()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<Service>().Keyed<IService>("key");

        var provider = builder.Build();
        var scopeA = provider.BeginLifetimeScope();
        var scopeB = provider.BeginLifetimeScope();

        Assert.Throws<ComponentNotRegisteredException>(() => scopeA.Resolve<IService>());
        Assert.Throws<ComponentNotRegisteredException>(() => scopeB.Resolve<IService>());

        var serviceA1 = scopeA.ResolveKeyed<IService>("key");
        var serviceA2 = scopeA.ResolveKeyed<IService>("key");

        var serviceB1 = scopeB.ResolveKeyed<IService>("key");
        var serviceB2 = scopeB.ResolveKeyed<IService>("key");

        Assert.NotSame(serviceA1, serviceA2);
        Assert.NotSame(serviceB1, serviceB2);
        Assert.NotSame(serviceA1, serviceB1);
    }

    [Fact]
    public void ResolveKeyedWithServiceTypeReturnsKeyedRegistration()
    {
        var myKey = new object();
        var component = new object();

        var cb = new ContainerBuilder();
        cb.Register(c => component).Keyed<object>(myKey);
        var container = cb.Build();

        var o = container.ResolveKeyed(myKey, typeof(object));
        Assert.Same(component, o);
    }

    private class KeyAwareBase
    {
        [ServiceKey]
        public string Key { get; set; } = default!;
    }

    private class DerivedFromKeyAwareBase : KeyAwareBase
    {
    }

    private class OwnKeyConstructorService
    {
        public OwnKeyConstructorService([ServiceKey] string key) => Key = key;

        public string Key
        {
            get;
        }
    }

    private abstract class KeyAwareConstructorBase
    {
        protected KeyAwareConstructorBase([ServiceKey] string key) => Key = key;

        public string Key
        {
            get;
        }
    }

    private class DerivedPassingLiteralToKeyAwareBase : KeyAwareConstructorBase
    {
        public DerivedPassingLiteralToKeyAwareBase()
            : base("literal-from-derived")
        {
        }
    }

    private class PrivateKeyAwareBase
    {
        [ServiceKey]
        private string PrivateKey { get; set; } = default!;

        public string ReadPrivateKey() => PrivateKey;
    }

    private class DerivedFromPrivateKeyAwareBase : PrivateKeyAwareBase
    {
    }

    private class RequiredKeyAwareBase
    {
        [ServiceKey]
        public required string Key { get; set; } = default!;
    }

    private class DerivedFromRequiredKeyAwareBase : RequiredKeyAwareBase
    {
    }

    private class DeepLevel1
    {
        public string FirstLevel { get; set; } = default!;
    }

    private class DeepLevel2 : DeepLevel1
    {
        public string SecondLevel { get; set; } = default!;
    }

    private class DeepLevel3 : DeepLevel2
    {
    }

    [Fact]
    public void ResolveNamedReturnsNamedRegistration()
    {
        var myName = "Something";
        var cb = new ContainerBuilder();
        cb.RegisterType<object>().Named<object>(myName);
        var container = cb.Build();
        var o = container.ResolveNamed<object>(myName);
        Assert.NotNull(o);
    }

    [Fact]
    public void ResolveRequiredKeyedServiceThrowsIfNotFound()
    {
        var builder = new ContainerBuilder();
        var provider = builder.Build();
        var serviceKey = new object();

        ComponentNotRegisteredException e;

        e = Assert.Throws<ComponentNotRegisteredException>(() => provider.ResolveKeyed<IService>(serviceKey));
        VerifyException();

        e = Assert.Throws<ComponentNotRegisteredException>(() => provider.ResolveKeyed(serviceKey, typeof(IService)));
        VerifyException();

        void VerifyException()
        {
            Assert.Contains(nameof(IService), e.Message, StringComparison.Ordinal);
            Assert.Contains(serviceKey.GetType().FullName!, e.Message, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void SimpleServiceKeyedResolution()
    {
        // Arrange
        var builder = new ContainerBuilder();
        builder.RegisterType<SimpleService>().Keyed<ISimpleService>("simple");
        builder.RegisterType<AnotherSimpleService>().Keyed<ISimpleService>("another");
        builder.RegisterType<SimpleParentWithDynamicKeyedService>();
        var provider = builder.Build();
        var sut = provider.Resolve<SimpleParentWithDynamicKeyedService>();

        // Act
        var result = sut.GetService("simple");

        // Assert
        Assert.True(result.GetType() == typeof(SimpleService));
    }

    [Fact]
    public void TypeRegisteredWithKey()
    {
        var key = new object();

        var cb = new ContainerBuilder();
        cb.RegisterType<object>().Keyed<object>(key);

        var c = cb.Build();

        Assert.True(c.TryResolveKeyed(key, typeof(object), out var o1));
        Assert.NotNull(o1);
        Assert.False(c.TryResolve(typeof(object), out _));
    }

    [Fact]
    public void TypeRegisteredWithName()
    {
        var name = "object.registration";

        var cb = new ContainerBuilder();
        cb.RegisterType<object>().Named<object>(name);

        var c = cb.Build();

        Assert.True(c.TryResolveNamed(name, typeof(object), out var o1));
        Assert.NotNull(o1);
        Assert.False(c.TryResolve(typeof(object), out _));
    }
}
