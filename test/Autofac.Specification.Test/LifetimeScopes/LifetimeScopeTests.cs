// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Activators.Delegate;
using Autofac.Core.Lifetime;
using Autofac.Core.Registration;
using Autofac.Features.Decorators;
using Autofac.Specification.Test.Scenarios.RegistrationSources;
using Autofac.Specification.Test.Util;

namespace Autofac.Specification.Test.LifetimeScopes;

public class LifetimeScopeTests
{
    private interface IMyService
    {
    }

    private interface IServiceA
    {
    }

    private interface IServiceB
    {
    }

    private interface IServiceCommon
    {
    }

    [Fact]
    public void AdaptersInNestedScopeOverrideAdaptersInParent()
    {
        const string ParentInstance = "p";
        const string ChildInstance = "c";

        var builder = new ContainerBuilder();
        builder.ComponentRegistryBuilder.AddRegistrationSource(new ObjectRegistrationSource(ParentInstance));

        var parent = builder.Build();
        var child = parent.BeginLifetimeScope(lifetimeScopeBuilder =>
                lifetimeScopeBuilder.RegisterSource(new ObjectRegistrationSource(ChildInstance)));
        var fromChild = child.Resolve<object>();
        Assert.Same(ChildInstance, fromChild);
    }

    [Fact]
    public void BothLocalAndParentRegistrationsAreAvailable()
    {
        var cb = new ContainerBuilder();
        cb.RegisterType<MyComponent>();
        var container = cb.Build();
        var ls1 = container.BeginLifetimeScope(b => b.RegisterType<MyComponent>());
        var ls2 = ls1.BeginLifetimeScope(b => b.RegisterType<MyComponent>());
        Assert.Equal(3, ls2.Resolve<IEnumerable<MyComponent>>().Count());
    }

    [Fact]
    public void BothLocalAndParentRegistrationsAreAvailableViaAdapter()
    {
        var cb = new ContainerBuilder();
        cb.RegisterType<MyComponent>();
        var container = cb.Build();
        var ls1 = container.BeginLifetimeScope(b => b.RegisterType<MyComponent>());
        var ls2 = ls1.BeginLifetimeScope(b => b.RegisterType<MyComponent>());
        Assert.Equal(3, ls2.Resolve<IEnumerable<Func<MyComponent>>>().Count());
    }

    [Fact]
    public void ComponentsInNestedLifetimeCanResolveDependenciesFromParent()
    {
        var level1Scope = new ContainerBuilder().Build();
        var level2Scope = level1Scope.BeginLifetimeScope(cb => cb.RegisterType<AddressBook>());
        var level3Scope = level2Scope.BeginLifetimeScope(cb => cb.RegisterType<Person>());
        Assert.NotNull(level3Scope.Resolve<AddressBook>().Add());
    }

    [Fact]
    public void ExplicitCollectionRegistrationsMadeInParentArePreservedInChildScope()
    {
        var obs = new MyComponent[5];
        var cb = new ContainerBuilder();
        cb.RegisterInstance(obs).As<IEnumerable<MyComponent>>();
        var container = cb.Build();
        var ls = container.BeginLifetimeScope(b => b.RegisterType<MyComponent>());
        Assert.Same(obs, ls.Resolve<IEnumerable<MyComponent>>());
    }

    [Fact]
    public void InnerRegistrationNotAccessibleToOuter()
    {
        var builder = new ContainerBuilder();

        builder.Register(c => "")
            .InstancePerMatchingLifetimeScope(Tag.Middle);

        var outer = builder.Build();

        Assert.True(outer.IsRegistered<string>());
        Assert.Throws<DependencyResolutionException>(() => outer.Resolve<string>());
    }

    [Fact]
    public void InstancesRegisteredInNestedScopeAreSingletonsInThatScope()
    {
        var rootScope = new ContainerBuilder().Build();
        using var dt = new DisposeTracker();
        var nestedScope = rootScope.BeginLifetimeScope(cb => cb.RegisterInstance(dt));
        var dt1 = nestedScope.Resolve<DisposeTracker>();
        Assert.Same(dt, dt1);
    }

    [Fact]
    public void IntermediateRegistrationOverridesParentAsDefault()
    {
        var o1 = new MyComponent();
        var o2 = new MyComponent();

        var builder = new ContainerBuilder();
        builder.Register(c => o1);
        var scope1 = builder.Build();
        var scope2 = scope1.BeginLifetimeScope(b => b.Register(c => o2));
        var scope3 = scope2.BeginLifetimeScope(b => { });

        Assert.Same(o2, scope3.Resolve<MyComponent>());
    }

    [Fact]
    public void LocalRegistrationCanPreserveParentAsDefault()
    {
        var o = new MyComponent();
        var cb = new ContainerBuilder();
        cb.RegisterType<MyComponent>();
        var container = cb.Build();
        var ls = container.BeginLifetimeScope(b => b.Register(c => o).PreserveExistingDefaults());
        Assert.NotSame(o, ls.Resolve<MyComponent>());
    }

    [Fact]
    public void MostLocalRegistrationIsDefault()
    {
        var cb = new ContainerBuilder();
        cb.RegisterType<MyComponent>();
        var container = cb.Build();
        var ls1 = container.BeginLifetimeScope(b => b.RegisterType<MyComponent>());
        var o = new MyComponent();
        var ls2 = ls1.BeginLifetimeScope(b => b.RegisterInstance(o));
        Assert.Same(o, ls2.Resolve<MyComponent>());
    }

    [Fact]
    public void RegistrationSourcesAreIsolatedToLifetimeScopes()
    {
        // Issue #1071 - Custom registration source implementations need to account for DecoratorService.
        var container = new ContainerBuilder().Build();

        var scope1RegisteredInstance = new Test();
        var scope2RegisteredInstance = new Test();

        using var scope1 = container.BeginLifetimeScope(builder => builder.RegisterSource(new SimplifiedRegistrationSource(scope1RegisteredInstance)));
        var scope1ResolvedInstance = scope1.Resolve<ITest>();
        Assert.Same(scope1RegisteredInstance, scope1ResolvedInstance);

        using var scope2 = scope1.BeginLifetimeScope(builder => builder.RegisterSource(new SimplifiedRegistrationSource(scope2RegisteredInstance)));
        var scope2ResolvedInstance = scope2.Resolve<ITest>();
        Assert.Same(scope2RegisteredInstance, scope2ResolvedInstance);
    }

    [Fact]
    public void RegistrationsMadeInLifetimeScopeAreAdapted()
    {
        var container = new ContainerBuilder().Build();
        var ls = container.BeginLifetimeScope(b => b.RegisterType<MyComponent>().As<IMyService>());

        var component = ls.Resolve<Func<IMyService>>().Invoke();
        Assert.IsType<MyComponent>(component);
    }

    [Fact]
    public void RegistrationsMadeInLifetimeScopeCanBeResolvedThere()
    {
        var builder = new ContainerBuilder();
        var container = builder.Build();
        var ls = container.BeginLifetimeScope(b => b.RegisterType<MyComponent>().As<IMyService>());

        var component = ls.Resolve<IMyService>();
        Assert.IsType<MyComponent>(component);
    }

    [Fact]
    public void RegistrationsMadeInLifetimeScopeCannotBeResolvedInItsParent()
    {
        var builder = new ContainerBuilder();
        var container = builder.Build();
        using var ls = container.BeginLifetimeScope(b => b.RegisterType<MyComponent>().As<IMyService>());

        Assert.Throws<ComponentNotRegisteredException>(() => container.Resolve<IMyService>());
    }

    [Fact]
    public void RegistrationsMadeInParentScopeAreAdapted()
    {
        var cb = new ContainerBuilder();
        cb.RegisterType<MyComponent>().As<IMyService>();
        var container = cb.Build();
        using var ls = container.BeginLifetimeScope(b => { });

        var component = container.Resolve<Func<IMyService>>().Invoke();
        Assert.IsType<MyComponent>(component);
    }

    private class AddressBook
    {
        private readonly Func<Person> _partyFactory;

        public AddressBook(Func<Person> partyFactory)
        {
            _partyFactory = partyFactory;
        }

        public Person Add()
        {
            return _partyFactory();
        }
    }

    private class MyComponent : IMyService
    {
    }

    private class Person
    {
    }

    private class ServiceA : IServiceA, IServiceCommon
    {
    }

    private class ServiceB1 : IServiceB, IServiceCommon
    {
    }

    private class ServiceB2 : IServiceB
    {
    }

    private interface ITest
    {
    }

    private class Test : ITest
    {
    }

    private class SimplifiedRegistrationSource : IRegistrationSource
    {
        private readonly ITest _instance;

        public bool IsAdapterForIndividualComponents
        {
            get;
        }

        public SimplifiedRegistrationSource(ITest instance) => _instance = instance;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            // Important that DecoratorService is not included here.
            if (service is not IServiceWithType serviceWithType || service is DecoratorService)
            {
                yield break;
            }

            if (IsTestType(serviceWithType.ServiceType))
            {
                yield return CreateRegistration(service, serviceWithType.ServiceType, (c, p) => _instance);
            }
        }

        private static bool IsTestType(Type serviceType) => typeof(ITest).IsAssignableFrom(serviceType);

        [SuppressMessage("CA2000", "CA2000", Justification = "The registration disposes of the activator automatically.")]
        private static ComponentRegistration CreateRegistration(Service service, Type serviceType, Func<IComponentContext, IEnumerable<Parameter>, object> factory)
            => new(
                Guid.NewGuid(),
                new DelegateActivator(serviceType, factory),
                CurrentScopeLifetime.Instance,
                InstanceSharing.None,
                InstanceOwnership.OwnedByLifetimeScope,
                new[] { service },
                new Dictionary<string, object?>());
    }

    [Fact]
    public void ServiceOverrideThroughIntermediateScopeIsCorrect()
    {
        // Issue #475
        var builder = new ContainerBuilder();
        builder.RegisterType(typeof(ServiceA)).AsImplementedInterfaces();
        builder.RegisterType(typeof(ServiceB1)).AsImplementedInterfaces();

        using (var scope1 = builder.Build())
        {
            // Scope 1 (Container) resolves default values.
            var service1A = scope1.Resolve<IServiceA>();
            var service1B = scope1.Resolve<IServiceB>();
            Assert.IsType<ServiceA>(service1A);
            Assert.IsType<ServiceB1>(service1B);

            using (var scope2 = scope1.BeginLifetimeScope(cb =>
                cb.RegisterType(typeof(ServiceB2))
                    .AsImplementedInterfaces()
                    .InstancePerLifetimeScope()))
            {
                // Scope 2 overrides the registration for one service
                // but leaves the other in place.
                var service2A = scope2.Resolve<IServiceA>();
                var service2B = scope2.Resolve<IServiceB>();
                Assert.IsType<ServiceA>(service2A);
                Assert.IsType<ServiceB2>(service2B);

                using (var scope3 = scope2.BeginLifetimeScope(cb => { }))
                {
                    // Scope 3 provides an empty set of registrations
                    // and should retain the overrides from scope 2.
                    var service3A = scope3.Resolve<IServiceA>();
                    var service3B = scope3.Resolve<IServiceB>();
                    Assert.IsType<ServiceA>(service3A);
                    Assert.IsType<ServiceB2>(service3B);
                }
            }
        }
    }

    [Fact]
    public void SingletonsCanBeRegisteredInNestedScope()
    {
        var rootScope = new ContainerBuilder().Build();
        var nestedScope = rootScope.BeginLifetimeScope(cb => cb.RegisterType<DisposeTracker>().SingleInstance());

        var dt = nestedScope.Resolve<DisposeTracker>();
        var dt1 = nestedScope.Resolve<DisposeTracker>();
        Assert.Same(dt, dt1);
    }

    public enum Tag
    {
        None,
        Outer,
        Middle,
        Inner,
    }

    [Fact]
    public void TwoRegistrationsSameServicesDifferentLifetimeScopes()
    {
        // Issue #511
        var builder = new ContainerBuilder();
        builder.RegisterType<ServiceB1>().As<IServiceB>().As<IServiceCommon>();
        builder.RegisterType<ServiceB1>().As<IServiceB>().InstancePerLifetimeScope();
        using (var container = builder.Build())
        {
            using (var lifetimeScope = container.BeginLifetimeScope())
            {
                var obj1 = lifetimeScope.Resolve<IServiceB>();
                var obj2 = lifetimeScope.Resolve<IServiceB>();
                Assert.Same(obj1, obj2);
            }

            using (var lifetimeScope = container.BeginLifetimeScope(x => { }))
            {
                // Issue #511 mentions that passing a lambda configuration
                // expression causes the test to fail.
                var obj1 = lifetimeScope.Resolve<IServiceB>();
                var obj2 = lifetimeScope.Resolve<IServiceB>();
                Assert.Same(obj1, obj2);
            }
        }
    }

    [Fact]
    public void WhenRegisteringIntoADeeplyNestedLifetimeScopeParentRegistrationsAreNotDuplicated()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<string>();
        var container = builder.Build();
        var child1 = container.BeginLifetimeScope();
        var child2 = child1.BeginLifetimeScope(b => b.RegisterType<object>());
        Assert.Single(child2.Resolve<IEnumerable<string>>());
    }
}
