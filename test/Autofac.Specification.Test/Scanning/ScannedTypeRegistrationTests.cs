// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Reflection;
using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Lifetime;
using Autofac.Features.Metadata;
using Autofac.Features.Scanning;
using Autofac.Specification.Test.Util;
using Autofac.Test.Scenarios.ScannedAssembly;
using Autofac.Test.Scenarios.ScannedAssembly.MetadataAttributeScanningScenario;

namespace Autofac.Specification.Test.Scanning;

public class ScannedTypeRegistrationTests
{
    private static readonly Assembly _scenarioAssembly = typeof(AComponent).GetTypeInfo().Assembly;

    [Fact]
    public void AsClosedTypesOfClosingInterfaceTypeRegistered()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(ICloseCommand).GetTypeInfo().Assembly)
            .AsClosedTypesOf(typeof(ICommand<>));
        var c = cb.Build();

        Assert.IsType<CloseCommand>(c.Resolve<ICloseCommand>());
    }

    [Fact]
    public void AsClosedTypesOfMultipleServicesPerClassExposesAllServices()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(UndoRedoCommand).GetTypeInfo().Assembly)
            .AsClosedTypesOf(typeof(ICommand<>));
        var c = cb.Build();

        var r = c.RegistrationFor<ICommand<UndoCommandData>>();
        Assert.Contains(new TypedService(typeof(ICommand<RedoCommandData>)), r.Services);
    }

    [Fact]
    public void AsClosedTypesOfOpenGenericAbstractClassTypeProvidedClosingGenericTypesRegistered()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(Message<>).GetTypeInfo().Assembly)
            .AsClosedTypesOf(typeof(Message<>));
        var c = cb.Build();

        Assert.IsType<StringMessage>(c.Resolve<Message<string>>());
    }

    [Fact]
    public void AsClosedTypesOfOpenGenericInterfaceTypeProvidedClosingGenericTypesRegistered()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(ICommand<>).GetTypeInfo().Assembly)
            .AsClosedTypesOf(typeof(ICommand<>));
        var c = cb.Build();

        Assert.IsType<SaveCommand>(c.Resolve<ICommand<SaveCommandData>>());
        Assert.IsType<DeleteCommand>(c.Resolve<ICommand<DeleteCommandData>>());
    }

    [Fact]
    public void AsClosedTypesOfWithServiceKeyMappingShouldAssignKeyResultToEachRegistration()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(ICommand<>).GetTypeInfo().Assembly)
            .AsClosedTypesOf(typeof(ICommand<>), t => t);
        var c = cb.Build();

        Assert.IsType<SaveCommand>(c.ResolveKeyed<ICommand<SaveCommandData>>(typeof(SaveCommand)));
        Assert.IsType<DeleteCommand>(c.ResolveKeyed<ICommand<DeleteCommandData>>(typeof(DeleteCommand)));
    }

    [Fact]
    public void AsClosedTypesOfWithServiceKeyShouldAssignKeyToAllRegistrations()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(ICommand<>).GetTypeInfo().Assembly)
            .AsClosedTypesOf(typeof(ICommand<>), "command");
        var c = cb.Build();

        Assert.IsType<SaveCommand>(c.ResolveKeyed<ICommand<SaveCommandData>>("command"));
        Assert.IsType<DeleteCommand>(c.ResolveKeyed<ICommand<DeleteCommandData>>("command"));
    }

    [Fact]
    public void AsImplementedInterfacesRegistersImplementedInterfaces()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(AComponent).GetTypeInfo().Assembly)
            .AsImplementedInterfaces();
        var c = cb.Build();

        c.AssertRegistered<IAService>();
        c.AssertRegistered<IBService>();
    }

    [Fact]
    public void AsSelfExposesConcreteTypeAsService()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(A2Component).GetTypeInfo().Assembly)
            .AsImplementedInterfaces()
            .AsSelf();
        var c = cb.Build();

        Assert.True(c.IsRegistered<A2Component>());
    }

    [Fact]
    public void ByDefaultIDisposableIsNotAServiceInterface()
    {
        var c = RegisterScenarioAssembly(a => a.AsImplementedInterfaces());
        Assert.False(c.IsRegistered<IDisposable>());
    }

    [Fact]
    public void DeferredEnumerableHelperClassDoesNotGetRegistered()
    {
        var c = RegisterScenarioAssembly(a => a.AsImplementedInterfaces());

        var implementations = c.Resolve<IEnumerable<IHaveDeferredEnumerable>>();

        Assert.Single(implementations);
    }

    [Fact]
    public void DoesNotIncludeDelegateTypesThusNotOverridingGeneratedFactories()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(HasNestedFactoryDelegate).GetTypeInfo().Assembly);
        var c = cb.Build();
        var result = c.Resolve<HasNestedFactoryDelegate.Factory>();
        Assert.NotNull(result);
    }

    [Fact]
    public void InternalClassesAreFoundByDefault()
    {
        // Issue #897: It may not be obvious, but our long-running behavior has been to include non-public types.
        var c = RegisterScenarioAssembly();
        var internalType = _scenarioAssembly.GetType("Autofac.Test.Scenarios.ScannedAssembly.InternalComponent", true);
        Assert.NotNull(internalType);
        Assert.True(c.IsRegistered(internalType));
    }

    [Fact]
    public void InternalClassesCanBeFilteredOut()
    {
        // Issue #897: It may not be obvious, but our long-running behavior has been to include non-public types.
        var c = RegisterScenarioAssembly(conf => conf.PublicOnly());
        var internalType = _scenarioAssembly.GetType("Autofac.Test.Scenarios.ScannedAssembly.InternalComponent", true);
        Assert.NotNull(internalType);
        Assert.False(c.IsRegistered(internalType));
    }

    [Fact]
    public void MetadataCanBeScannedFromAMatchingAttributeInterface()
    {
        var c = RegisterScenarioAssembly(a => a
            .Where(t => t == typeof(ScannedComponentWithName))
            .WithMetadataFrom<IHaveName>());

        c.ComponentRegistry.TryGetRegistration(new TypedService(typeof(ScannedComponentWithName)), out var r);
        Assert.NotNull(r);

        r.Metadata.TryGetValue("Name", out var name);

        Assert.Equal("My Name", name);
    }

    [Fact]
    public void NameMappingRegistersKeyedServices()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(AComponent).GetTypeInfo().Assembly)
            .Named(t => t.Name, typeof(object));
        var c = cb.Build();

        c.AssertRegistered<object>("AComponent");
    }

    [Fact]
    public void NameMappingRegistersKeyedServicesWithGenericSyntax()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(AComponent).GetTypeInfo().Assembly)
            .Named<object>(t => t.Name);
        var c = cb.Build();

        c.AssertRegistered<object>("AComponent");
    }

    [Fact]
    public void NonPublicNestedClassesAreFoundByDefault()
    {
        // Issue #897: It may not be obvious, but our long-running behavior has been to include non-public types.
        var c = RegisterScenarioAssembly();
        var privateType = _scenarioAssembly.GetType("Autofac.Test.Scenarios.ScannedAssembly.NestedComponent+PrivateComponent", true);
        Assert.NotNull(privateType);
        c.AssertRegistered<NestedComponent>();
        Assert.True(c.IsRegistered(privateType));
    }

    [Fact]
    public void NonPublicNestedClassesCanBeFilteredOut()
    {
        // Issue #897: It may not be obvious, but our long-running behavior has been to include non-public types.
        var c = RegisterScenarioAssembly(conf => conf.PublicOnly());
        var privateType = _scenarioAssembly.GetType("Autofac.Test.Scenarios.ScannedAssembly.NestedComponent+PrivateComponent", true);
        Assert.NotNull(privateType);
        _ = _scenarioAssembly.GetType("Autofac.Test.Scenarios.ScannedAssembly.NestedComponent+InternalComponent", true);
        c.AssertRegistered<NestedComponent>();
        Assert.False(c.IsRegistered(privateType));
    }

    [Fact]
    public void OnlyServicesAssignableToASpecificTypeAreRegisteredFromAssemblies()
    {
        var container = new ContainerBuilder().Build().BeginLifetimeScope(b =>
            b.RegisterAssemblyTypes(GetType().GetTypeInfo().Assembly)
                .AssignableTo(typeof(IMyService)));

        Assert.Single(container.ComponentRegistry.Registrations);
        Assert.True(container.TryResolve(typeof(MyComponent), out var obj));
        Assert.False(container.TryResolve(typeof(MyComponent2), out obj));
    }

    [Fact]
    public void PreserveExistingDefaults()
    {
        var cb = new ContainerBuilder();
        cb.RegisterType<AnExistingComponent>().As<IAService>();
        cb.RegisterAssemblyTypes(_scenarioAssembly)
            .As<IAService>()
            .PreserveExistingDefaults();

        var c = cb.Build();

        c.AssertComponentRegistrationOrder<IAService, AnExistingComponent, A2Component>();
    }

    [Fact]
    public void PublicNestedClassesAreScanned()
    {
        var c = RegisterScenarioAssembly();
        c.AssertRegistered<NestedComponent.PublicComponent>();
    }

    [Fact]
    public void ScannedAssembliesActivatedEventFires()
    {
        var activatedCalled = false;

        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(AComponent).GetTypeInfo().Assembly)
            .OnActivated(args => activatedCalled = true);

        var c = cb.Build();

        _ = c.Resolve<AComponent>();

        Assert.True(activatedCalled);
    }

    [Fact]
    public void ScannedAssembliesActivatingEventFires()
    {
        var activatingCalled = false;

        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(AComponent).GetTypeInfo().Assembly)
            .OnActivating(args => activatingCalled = true);

        var c = cb.Build();

        _ = c.Resolve<AComponent>();

        Assert.True(activatingCalled);
    }

    [Fact]
    public void ScannedAssembliesPreparingEventFires()
    {
        var preparingCalled = false;

        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(AComponent).GetTypeInfo().Assembly)
            .OnPreparing(args => preparingCalled = true);

        var c = cb.Build();

        _ = c.Resolve<AComponent>();

        Assert.True(preparingCalled);
    }

    [Fact]
    public void ScanningKeyedRegistrationsFilterByAssignabilityBeforeMappingKey()
    {
        const string K = "key";
        var c = RegisterScenarioAssembly(a => a.Keyed<IAService>(t =>
        {
            Assert.True(typeof(IAService).IsAssignableFrom(t));
            return K;
        }));
        Assert.True(c.IsRegisteredWithKey<IAService>(K));
    }

    [Fact]
    public void SingleRegistrationCanBeRegisteredAsImplementedInterfaces()
    {
        var cb = new ContainerBuilder();

        cb.RegisterType<A2Component>()
            .AsImplementedInterfaces();

        var c = cb.Build();
        c.AssertRegistered<IAService>();
        c.AssertRegistered<IBService>();
    }

    [Fact]
    public void SingleRegistrationCanBeRegisteredAsSelf()
    {
        var cb = new ContainerBuilder();

        cb.RegisterType<A2Component>()
            .As<IAService>()
            .AsSelf();

        var c = cb.Build();
        c.AssertRegistered<A2Component>();
        c.AssertRegistered<IAService>();
    }

    [Fact]
    public void TypeMappingRegistersTypedServices()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(AComponent).GetTypeInfo().Assembly)
            .As(t => typeof(object));
        var c = cb.Build();

        c.AssertRegistered<object>();
    }

    [Fact]
    public void WhenAssemblyIsScannedTypesRegisteredByDefault()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(AComponent).GetTypeInfo().Assembly);
        var c = cb.Build();

        c.AssertRegistered<AComponent>();
        c.AssertSharing<AComponent>(InstanceSharing.None);
        c.AssertLifetime<AComponent, CurrentScopeLifetime>();
        c.AssertOwnership<AComponent>(InstanceOwnership.OwnedByLifetimeScope);
    }

    [Fact]
    public void WhenDerivingKeysDynamicallyTheCorrectOverloadIsChosen()
    {
        const string Key = "a-key";
        var c = RegisterScenarioAssembly(a => a.Keyed<IAService>(t => Key));
        Assert.True(c.IsRegisteredWithKey<IAService>(Key));
    }

    [Fact]
    public void WhenExceptionsProvideConfigurationComponentConfiguredAppropriately()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(_scenarioAssembly)
            .Except<AComponent>(ac => ac.SingleInstance());
        var c = cb.Build();
        var a1 = c.Resolve<AComponent>();
        var a2 = c.Resolve<AComponent>();
        Assert.Same(a1, a2);
    }

    public static IContainer RegisterScenarioAssembly(Action<IRegistrationBuilder<object, ScanningActivatorData, DynamicRegistrationStyle>>? configuration = null)
    {
        var cb = new ContainerBuilder();
        var config = cb.RegisterAssemblyTypes(_scenarioAssembly);
        configuration?.Invoke(config);

        return cb.Build();
    }

    /// <summary>
    /// Test class used in the <see cref="PreserveExistingDefaults"/> test case.
    /// </summary>
    private class AnExistingComponent : IAService
    {
    }

    [Fact]
    public void WhenFilterAppliedDefaultSelfRegistrationOmitted()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(AComponent).GetTypeInfo().Assembly)
            .AsImplementedInterfaces();
        var c = cb.Build();

        c.AssertNotRegistered<AComponent>();
    }

    [Fact]
    public void WhenFiltersAppliedNonMatchingTypesExcluded()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(AComponent).GetTypeInfo().Assembly)
            .Where(t => t.Name[0] == 'A')
            .Where(t => t.Name.StartsWith("AC", StringComparison.Ordinal));
        var c = cb.Build();

        c.AssertRegistered<AComponent>();
        c.AssertNotRegistered<BComponent>();
        c.AssertNotRegistered<A2Component>();
    }

    [Fact]
    public void WhenMappingToMultipleTypedServicesEachExposedAsService()
    {
        var c = RegisterScenarioAssembly(a => a.As(t => t.GetInterfaces()));
        var cd1 = c.ComponentRegistry.Registrations.Single(r => r.Activator.LimitType == typeof(A2Component));
        Assert.Contains(new TypedService(typeof(IAService)), cd1.Services);
        Assert.Contains(new TypedService(typeof(IBService)), cd1.Services);
    }

    [Fact]
    public void WhenMetadataMappingAppliedValuesCalculatedFromType()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(SaveCommand).GetTypeInfo().Assembly)
            .Where(t => t != typeof(UndoRedoCommand))
            .WithMetadata(t => t.GetMethods().ToDictionary(m => m.Name, m => (object?)m.ReturnType));

        var c = cb.Build();
        var s = c.Resolve<Meta<SaveCommand>>();

        Assert.True(s.Metadata.ContainsKey("Execute"));
    }

    [Fact]
    public void WhenNameAndMetadataMappingAppliedValueCalculatedFromType()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(AComponent).GetTypeInfo().Assembly)
            .WithMetadata("Name", t => t.Name);

        var c = cb.Build();

        var a = c.Resolve<Meta<AComponent>>();

        Assert.Equal(typeof(AComponent).Name, a.Metadata["Name"]);
    }

    [Fact]
    public void WhenScannedTypesAreRegisteredOnRegisteredHandlersAreCalled()
    {
        var onRegisteredCalled = false;

        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(AComponent).GetTypeInfo().Assembly)
            .OnRegistered(e => onRegisteredCalled = true);
        cb.Build();

        Assert.True(onRegisteredCalled);
    }

    [Fact]
    public void WhenServiceSpecifiedDirectlyAllMatchingTypesImplementIt()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(AComponent).GetTypeInfo().Assembly)
            .As(typeof(object));
        var c = cb.Build();

        c.AssertRegistered<object>();
        c.AssertNotRegistered<AComponent>();
    }

    [Fact]
    public void WhenServicesSpecifiedByFunctionEachTypeMappedIndependently()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(AComponent).GetTypeInfo().Assembly)
            .As(t => new KeyedService(t.Name, typeof(object)));
        var c = cb.Build();

        c.AssertRegistered<object>("AComponent");
        c.AssertRegistered<object>("BComponent");
        c.AssertNotRegistered<AComponent>();
    }

    [Fact]
    public void WhenTransformingTypesToServicesComponentsWithNoServicesAreExcluded()
    {
        var cb = new ContainerBuilder();

        cb.RegisterAssemblyTypes(_scenarioAssembly)
            .As(t => new KeyedService("foo", typeof(ScannedTypeRegistrationTests)));

        var c = cb.Build();

        Assert.DoesNotContain(c.ComponentRegistry.Registrations, r =>
            r.Activator.LimitType == typeof(AComponent));
    }

    [Fact]
    public void WhenTransformingTypesToServicesNonAssignableServicesAreExcluded()
    {
        var cb = new ContainerBuilder();

        cb.RegisterAssemblyTypes(_scenarioAssembly)
            .As(t => new KeyedService("foo", typeof(ScannedTypeRegistrationTests)));

        var c = cb.Build();

        Assert.False(c.IsRegisteredWithKey<ScannedTypeRegistrationTests>("foo"));
    }

    [Fact]
    public void WhenTypedServicesAreSpecifiedImplicitFilterApplied()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(A2Component).GetTypeInfo().Assembly)
            .As<IAService>();
        var c = cb.Build();

        // Without the filter this line would throw anyway
        var a = c.Resolve<IEnumerable<IAService>>();
        Assert.Single(a);
    }

    private interface IMyService
    {
    }

    [Fact]
    public void WhenTypesRegisteredAsSelfConcreteTypeIsService()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyTypes(typeof(AComponent).GetTypeInfo().Assembly)
            .AsSelf();
        var c = cb.Build();

        c.AssertRegistered<AComponent>();
    }

    private sealed class MyComponent : IMyService
    {
    }

    private sealed class MyComponent2
    {
    }
}
