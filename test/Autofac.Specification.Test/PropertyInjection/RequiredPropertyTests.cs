// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Reflection;
using Autofac.Core;
using Autofac.Core.Activators.Reflection;

namespace Autofac.Specification.Test.PropertyInjection;

public class RequiredPropertyTests
{
    [Fact]
    public void ActivatedHandlerSeesRequiredPropertiesSetWhenCircularDependenciesAllowed()
    {
        // Issue #1380
        var propertySetInHandler = false;
        var builder = new ContainerBuilder();
        builder.RegisterType<RequiredCycleA>()
            .SingleInstance()
            .PropertiesAutowired(PropertyWiringOptions.AllowCircularDependencies)
            .OnActivated(e => propertySetInHandler = e.Instance.B is not null);
        builder.RegisterType<RequiredCycleB>()
            .SingleInstance()
            .PropertiesAutowired(PropertyWiringOptions.AllowCircularDependencies);
        using var container = builder.Build();

        container.Resolve<RequiredCycleA>();

        Assert.True(propertySetInHandler);
    }

    [Fact]
    public void AutowiringParameterSubclassIsAskedForRequiredProperty()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ServiceA>();
        builder.RegisterType<ServiceB>();
        builder.RegisterType<Component>();

        var container = builder.Build();

        var custom = new ServiceB { Tag = "custom" };
        var component = container.Resolve<Component>(new SuppliesServiceBAutowiringParameter(custom));

        Assert.Same(custom, component.ServiceB);
        Assert.Equal("Default", component.ServiceA.Tag);
    }

    [Fact]
    public void CanMixConstructorsAndProperties()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ServiceA>();
        builder.RegisterType<ServiceB>();
        builder.RegisterType<MixedConstructorAndPropertyComponent>();

        var container = builder.Build();

        var component = container.Resolve<MixedConstructorAndPropertyComponent>();

        Assert.NotNull(component.ServiceA);
        Assert.NotNull(component.ServiceB);
    }

    [Fact]
    public void CanResolveOpenGenericComponentRequiredProperties()
    {
        var builder = new ContainerBuilder();
        builder.RegisterGeneric(typeof(OpenGenericService<>));
        builder.RegisterGeneric(typeof(OpenGenericComponent<>));

        var container = builder.Build();

        var component = container.Resolve<OpenGenericComponent<int>>();

        Assert.NotNull(component.Service);
    }

    [Fact]
    public void CircularDependenciesAllowedForConfiguredRequiredProperties()
    {
        // Issue #1380: a value configured with WithProperty is deferred too.
        var builder = new ContainerBuilder();
        builder.RegisterType<ConstructedFromRequiredOwner>().Keyed<ConstructedFromRequiredOwner>("other").SingleInstance();
        builder.RegisterType<RequiresConstructedComponent>()
            .SingleInstance()
            .WithProperty(ResolvedParameter.ForKeyed<ConstructedFromRequiredOwner>("other"))
            .PropertiesAutowired(PropertyWiringOptions.AllowCircularDependencies);
        using var container = builder.Build();

        var owner = container.Resolve<RequiresConstructedComponent>();

        Assert.Same(owner, owner.Component.Owner);
    }

    [Fact]
    public void CircularDependenciesAllowedForOpenGenericRequiredProperties()
    {
        // Issue #1380
        var builder = new ContainerBuilder();
        builder.RegisterGeneric(typeof(GenericRequiredCycleA<>))
            .SingleInstance()
            .PropertiesAutowired(PropertyWiringOptions.AllowCircularDependencies);
        builder.RegisterGeneric(typeof(GenericRequiredCycleB<>))
            .SingleInstance()
            .PropertiesAutowired(PropertyWiringOptions.AllowCircularDependencies);
        using var container = builder.Build();

        var a = container.Resolve<GenericRequiredCycleA<int>>();

        Assert.Same(a, a.B.A);
    }

    [Fact]
    public void CircularDependenciesAllowedForRequiredProperties()
    {
        // Issue #1380
        var builder = new ContainerBuilder();
        builder.RegisterType<RequiredCycleA>()
            .SingleInstance()
            .PropertiesAutowired(PropertyWiringOptions.AllowCircularDependencies);
        builder.RegisterType<RequiredCycleB>()
            .SingleInstance()
            .PropertiesAutowired(PropertyWiringOptions.AllowCircularDependencies);
        using var container = builder.Build();

        var a = container.Resolve<RequiredCycleA>();

        Assert.Same(a, a.B.A);
    }

    [Fact]
    public void CircularDependenciesAllowedForRequiredPropertiesOfScannedTypes()
    {
        // Issue #1380
        var builder = new ContainerBuilder();
        builder.RegisterAssemblyTypes(typeof(RequiredCycleA).Assembly)
            .Where(t => t == typeof(RequiredCycleA) || t == typeof(RequiredCycleB))
            .SingleInstance()
            .PropertiesAutowired(PropertyWiringOptions.AllowCircularDependencies);
        using var container = builder.Build();

        var a = container.Resolve<RequiredCycleA>();

        Assert.Same(a, a.B.A);
    }

    [Fact]
    public void CircularDependenciesAllowedThroughADecoratedService()
    {
        // Issue #1380
        var builder = new ContainerBuilder();
        builder.RegisterType<RequiresDecoratedService>()
            .SingleInstance()
            .PropertiesAutowired(PropertyWiringOptions.AllowCircularDependencies);
        builder.RegisterType<DecoratedService>().As<IDecoratedService>().SingleInstance();
        builder.RegisterDecorator<DecoratorRequiringOwner, IDecoratedService>();
        using var container = builder.Build();

        var owner = container.Resolve<RequiresDecoratedService>();

        var decorator = Assert.IsType<DecoratorRequiringOwner>(owner.Service);
        Assert.Same(owner, decorator.Owner);
    }

    [Fact]
    public void CircularDependenciesAllowedWhenOneRequiredPropertyOwnerAllowsThem()
    {
        // Issue #1380
        var builder = new ContainerBuilder();
        builder.RegisterType<RequiredCycleA>()
            .SingleInstance()
            .PropertiesAutowired(PropertyWiringOptions.AllowCircularDependencies);
        builder.RegisterType<RequiredCycleB>().SingleInstance();
        using var container = builder.Build();

        var b = container.Resolve<RequiredCycleB>();

        Assert.Same(b, b.A.B);
    }

    [Fact]
    public void CircularDependenciesAllowedWhenRequiredPropertyOwnerIsResolvedFirst()
    {
        // Issue #1380: the other side takes the owner through its constructor.
        var builder = new ContainerBuilder();
        builder.RegisterType<ConstructedFromRequiredOwner>().SingleInstance();
        builder.RegisterType<RequiresConstructedComponent>()
            .SingleInstance()
            .PropertiesAutowired(PropertyWiringOptions.AllowCircularDependencies);
        using var container = builder.Build();

        var owner = container.Resolve<RequiresConstructedComponent>();

        Assert.Same(owner, owner.Component.Owner);
    }

    [Fact]
    public void DerivedClassResolvesPropertiesInParent()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ServiceA>();
        builder.RegisterType<ServiceB>();
        builder.RegisterType<DerivedComponent>();

        var container = builder.Build();

        var component = container.Resolve<DerivedComponent>();

        Assert.NotNull(component.ServiceA);
        Assert.NotNull(component.ServiceB);
    }

    [Fact]
    public void DerivedClassResolvesPropertiesInParentAndSelf()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ServiceA>();
        builder.RegisterType<ServiceB>();
        builder.RegisterType<ServiceC>();
        builder.RegisterType<DerivedComponentWithProp>();

        var container = builder.Build();

        var component = container.Resolve<DerivedComponentWithProp>();

        Assert.NotNull(component.ServiceA);
        Assert.NotNull(component.ServiceB);
        Assert.NotNull(component.ServiceC);
    }

    [Fact]
    public void ExplicitParameterCanTakePlaceOfRegistration()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ServiceA>();
        builder.RegisterType<Component>().WithProperty(nameof(Component.ServiceB), new ServiceB { Tag = "custom" });

        var container = builder.Build();

        var component = container.Resolve<Component>();

        Assert.Equal("custom", component.ServiceB.Tag);
    }

    [Fact]
    public void ExplicitParameterOverridesRequiredAutowiring()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ServiceA>();
        builder.RegisterType<ServiceB>();
        builder.RegisterType<Component>().WithProperty(nameof(Component.ServiceB), new ServiceB { Tag = "custom" });

        var container = builder.Build();

        var component = container.Resolve<Component>();

        Assert.Equal("custom", component.ServiceB.Tag);
    }

    [Fact]
    public void ExplicitPropertyAppliedOnAllSubsequentResolves()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ServiceA>();
        builder.RegisterType<Component>().WithProperty(nameof(Component.ServiceB), new ServiceB { Tag = "custom" });

        var container = builder.Build();

        for (var i = 0; i < 3; i++)
        {
            var component = container.Resolve<Component>();

            Assert.NotNull(component.ServiceA);
            Assert.Equal("custom", component.ServiceB.Tag);
        }
    }

    [Fact]
    public void GeneralTypeParameterCanTakePlaceOfRegistration()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ServiceA>();
        builder.RegisterType<Component>().WithParameter(new TypedParameter(typeof(ServiceB), new ServiceB()));

        var container = builder.Build();

        var component = container.Resolve<Component>();

        Assert.NotNull(component.ServiceB);
    }

    [Fact]
    public void MissingRequiredPropertyServiceThrowsBeforeCachingWhenCircularDependenciesAllowed()
    {
        // Issue #1380: the instance must not be cached without its required properties.
        var builder = new ContainerBuilder();
        builder.RegisterType<ServiceA>();
        builder.RegisterType<Component>()
            .SingleInstance()
            .PropertiesAutowired(PropertyWiringOptions.AllowCircularDependencies);
        using var container = builder.Build();

        Assert.Throws<DependencyResolutionException>(() => container.Resolve<Component>());

        Assert.Throws<DependencyResolutionException>(() => container.Resolve<Component>());
    }

    [Fact]
    public void MissingRequiredPropertyServiceThrowsException()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ServiceA>();
        builder.RegisterType<Component>();

        var container = builder.Build();

        var exception = Assert.Throws<DependencyResolutionException>(() => container.Resolve<Component>());

        Assert.Contains(nameof(Component.ServiceB), exception?.InnerException?.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void NamedParametersIgnoredForRequiredProperties()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ServiceA>();
        builder.RegisterType<Component>().WithParameter("value", new ServiceB());

        var container = builder.Build();

        Assert.Throws<DependencyResolutionException>(() => container.Resolve<Component>());
    }

    [Fact]
    public void OnlySelectedConstructorConsideredForSetsRequiredProperties()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<MultiConstructorComponent>();

        var container = builder.Build();

        var component = container.Resolve<MultiConstructorComponent>();

        // Allowed to not be set, because empty constructor was selected.
        Assert.Null(component.ServiceA);

        using var scope = container.BeginLifetimeScope(b => b.RegisterType<ServiceC>());

        // Fails, because constructor with SetsRequiredProperties attribute is selected.
        Assert.Throws<DependencyResolutionException>(() => scope.Resolve<MultiConstructorComponent>());
    }

    [Fact]
    public void ParameterPassedAtResolveOverridesConfiguredParameterForRequiredProperty()
    {
        var configured = new ServiceB();
        var supplied = new ServiceB();
        var builder = new ContainerBuilder();
        builder.RegisterType<ServiceA>();
        builder.RegisterType<Component>().WithParameter(new TypedParameter(typeof(ServiceB), configured));

        var container = builder.Build();

        // An array is used as is; a list is copied into one.
        var fromArray = container.Resolve<Component>(new TypedParameter(typeof(ServiceB), supplied));
        var fromList = container.Resolve<Component>(new List<Parameter> { new TypedParameter(typeof(ServiceB), supplied) });

        Assert.Same(supplied, fromArray.ServiceB);
        Assert.Same(supplied, fromList.ServiceB);
    }

    [Fact]
    public void ParameterPassedAtResolveUsedForRequiredProperty()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ServiceA>();
        builder.RegisterType<Component>();

        var container = builder.Build();

        var component = container.Resolve<Component>(new TypedParameter(typeof(ServiceB), new ServiceB()));

        Assert.NotNull(component.ServiceB);
    }

    [Fact]
    public void PositionalParametersIgnoredForRequiredProperties()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ServiceA>();
        builder.RegisterType<Component>().WithParameter(new PositionalParameter(0, new ServiceB()));

        var container = builder.Build();

        Assert.Throws<DependencyResolutionException>(() => container.Resolve<Component>());
    }

    [Fact]
    public void PropertiesPopulatedOnAllSubsequentResolves()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ServiceA>();
        builder.RegisterType<ServiceB>();
        builder.RegisterType<Component>();

        var container = builder.Build();

        var component = container.Resolve<Component>();

        Assert.NotNull(component.ServiceA);
        Assert.NotNull(component.ServiceB);

        var component2 = container.Resolve<Component>();

        Assert.NotNull(component2.ServiceA);
        Assert.NotNull(component2.ServiceB);

        var component3 = container.Resolve<Component>();

        Assert.NotNull(component3.ServiceA);
        Assert.NotNull(component3.ServiceB);
    }

    [Fact]
    public void RequiredPropertyCycleThrowsWithoutAllowingCircularDependencies()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<RequiredCycleA>().SingleInstance().PropertiesAutowired();
        builder.RegisterType<RequiredCycleB>().SingleInstance();
        using var container = builder.Build();

        Assert.Throws<DependencyResolutionException>(() => container.Resolve<RequiredCycleA>());
    }

    [Fact]
    public void ResolveRequiredProperties()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ServiceA>();
        builder.RegisterType<ServiceB>();
        builder.RegisterType<Component>();

        var container = builder.Build();

        var component = container.Resolve<Component>();

        Assert.NotNull(component.ServiceA);
        Assert.NotNull(component.ServiceB);
    }

    [Fact]
    public void SetsRequiredMembersConstructorSkipsRequiredProperties()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ConstructorComponent>();

        var container = builder.Build();

        var component = container.Resolve<ConstructorComponent>();

        Assert.Null(component.ServiceA);
        Assert.Null(component.ServiceB);
    }

    [Fact]
    public void SetsRequiredMembersConstructorSkipsRequiredPropertiesEvenWhenRegistered()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ServiceA>();
        builder.RegisterType<ServiceB>();
        builder.RegisterType<ConstructorComponent>();

        var container = builder.Build();

        var component = container.Resolve<ConstructorComponent>();

        Assert.Null(component.ServiceA);
        Assert.Null(component.ServiceB);
    }

    [Fact]
    public void SetsRequiredMembersConstructorWithArgumentsSkipsRequiredProperties()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ServiceB>();
        builder.RegisterType<ArgumentConstructorComponent>();

        var container = builder.Build();

        var component = container.Resolve<ArgumentConstructorComponent>();

        Assert.Null(component.ServiceA);
        Assert.NotNull(component.ServiceB);
    }

    private interface IDecoratedService
    {
    }

    private class ConstructedFromRequiredOwner
    {
        public ConstructedFromRequiredOwner(RequiresConstructedComponent owner)
        {
            Owner = owner;
        }

        public RequiresConstructedComponent Owner
        {
            get;
        }
    }

    private class DecoratedService : IDecoratedService
    {
    }

    private class DecoratorRequiringOwner : IDecoratedService
    {
        public DecoratorRequiringOwner(IDecoratedService inner)
        {
        }

        public required RequiresDecoratedService Owner
        {
            get; set;
        }
    }

    private class RequiresConstructedComponent
    {
        public required ConstructedFromRequiredOwner Component
        {
            get; set;
        }
    }

    private class RequiresDecoratedService
    {
        public required IDecoratedService Service
        {
            get; set;
        }
    }

    private class GenericRequiredCycleA<T>
    {
        public required GenericRequiredCycleB<T> B
        {
            get; set;
        }
    }

    private class GenericRequiredCycleB<T>
    {
        public required GenericRequiredCycleA<T> A
        {
            get; set;
        }
    }

    private class RequiredCycleA
    {
        public required RequiredCycleB B
        {
            get; set;
        }
    }

    private class RequiredCycleB
    {
        public required RequiredCycleA A
        {
            get; set;
        }
    }

    private class OpenGenericComponent<T>
    {
        public required OpenGenericService<T> Service
        {
            get; set;
        }
    }

    private class OpenGenericService<T>
    {
    }

    private class ConstructorComponent
    {
        [SetsRequiredMembers]
        public ConstructorComponent()
        {
        }

        public required ServiceA? ServiceA
        {
            get; set;
        }

        public required ServiceB? ServiceB
        {
            get; set;
        }
    }

    private class ArgumentConstructorComponent
    {
        [SetsRequiredMembers]
        public ArgumentConstructorComponent(ServiceB serviceB)
        {
            ServiceB = serviceB;
        }

        public required ServiceA? ServiceA
        {
            get; set;
        }

        public required ServiceB? ServiceB
        {
            get; set;
        }
    }

    private class MixedConstructorAndPropertyComponent
    {
        public MixedConstructorAndPropertyComponent(ServiceA serviceA)
        {
            ServiceA = serviceA;
        }

        public ServiceA ServiceA
        {
            get; set;
        }

        public required ServiceB ServiceB
        {
            get; set;
        }
    }

    private class MultiConstructorComponent
    {
        [SetsRequiredMembers]
        public MultiConstructorComponent()
        {
        }

        public MultiConstructorComponent(ServiceC serviceC)
        {
        }

        public required ServiceA? ServiceA
        {
            get; set;
        }
    }

    private class Component
    {
        public required ServiceA ServiceA
        {
            get; set;
        }

        public required ServiceB ServiceB
        {
            get; set;
        }
    }

    private class DerivedComponentWithProp : Component
    {
        public DerivedComponentWithProp()
        {
        }

        public required ServiceC ServiceC
        {
            get; set;
        }
    }

    private class DerivedComponent : Component
    {
    }

    private class ServiceA
    {
        public ServiceA()
        {
            Tag = "Default";
        }

        public string Tag
        {
            get; set;
        }
    }

    private class ServiceB
    {
        public ServiceB()
        {
            Tag = "Default";
        }

        public string Tag
        {
            get; set;
        }
    }

    private class ServiceC
    {
    }

    private class SuppliesServiceBAutowiringParameter : AutowiringParameter
    {
        private readonly ServiceB _value;

        public SuppliesServiceBAutowiringParameter(ServiceB value)
        {
            _value = value;
        }

        public override bool CanSupplyValue(ParameterInfo pi, IComponentContext context, [NotNullWhen(true)] out Func<object?>? valueProvider)
        {
            if (pi.ParameterType == typeof(ServiceB))
            {
                valueProvider = () => _value;
                return true;
            }

            return base.CanSupplyValue(pi, context, out valueProvider);
        }
    }
}
