// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Collections.ObjectModel;
using System.Reflection;
using Autofac.Core;
using Autofac.Specification.Test.PropertyInjection.Scenarios;
using Autofac.Specification.Test.Scenarios.WithProperty;

namespace Autofac.Specification.Test.PropertyInjection;

public class PropertyInjectionTests
{
    public enum SimpleEnumeration
    {
        A,
        B,
    }

    [Fact]
    public void CircularPropertyInjectionRunsWhenAnotherComponentsActivatedHandlerThrows()
    {
        // Issue #1547
        var throwOnce = true;
        var builder = new ContainerBuilder();
        builder.RegisterInstance("Value");
        builder.RegisterType<PropertyOwnerWithDependency>()
            .SingleInstance()
            .PropertiesAutowired(PropertyWiringOptions.AllowCircularDependencies);
        builder.RegisterType<OwnerDependency>()
            .OnActivated(_ =>
            {
                if (throwOnce)
                {
                    throwOnce = false;
                    throw new InvalidOperationException();
                }
            });
        using var container = builder.Build();

        Assert.Throws<DependencyResolutionException>(() => container.Resolve<PropertyOwnerWithDependency>());

        Assert.Equal("Value", container.Resolve<PropertyOwnerWithDependency>().Value);
    }

    [Fact]
    public void DecoratedInstanceWithPropertyInjectionAllowingCircularReferencesStillInjects()
    {
        var val = "Value";

        var builder = new ContainerBuilder();
        builder.RegisterInstance(val);
        builder.RegisterType<DecoratedService>().As<IMyService>().PropertiesAutowired(PropertyWiringOptions.AllowCircularDependencies);
        builder.RegisterDecorator<ServiceDecorator, IMyService>();

        var container = builder.Build();
        var instance = container.Resolve<IMyService>();

        instance.AssertProp();
    }

    [Fact]
    public void EnumPropertiesCanBeAutowired()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<EnumProperty>().PropertiesAutowired();
        builder.Register(c => SimpleEnumeration.B);
        var container = builder.Build();
        var withE = container.Resolve<EnumProperty>();
        Assert.Equal(SimpleEnumeration.B, withE.Value);
    }

    [Fact]
    public void InjectPropertiesAllowsSeparationOfConstructorAndPropertyParameters()
    {
        // Issue #289 tried to get parameters to work as passed in directly to resolve
        // but issue #789 found a problem with trying to do that. Now it's just
        // manual property injection that allows parameters.
        var builder = new ContainerBuilder();
        builder.RegisterType<ConstructorParamNotAttachedToProperty>().WithParameter(TypedParameter.From("ctor"));
        var container = builder.Build();

        var instance = container.Resolve<ConstructorParamNotAttachedToProperty>();
        Assert.Null(instance.Name);
        container.InjectProperties(instance, new NamedPropertyParameter("Name", "value"));
        Assert.Equal("value", instance.Name);
    }

    [Fact]
    public void InjectPropertiesOverwritesSetProperties()
    {
        const string Str = "test";

        var cb = new ContainerBuilder();
        cb.RegisterInstance(Str);
        var c = cb.Build();

        var obj = new HasPublicSetterWithDefaultValue();
        c.InjectProperties(obj);
        Assert.Equal(Str, obj.Val);
    }

    [Fact]
    public void InjectPropertiesWithDelegateSelectorAllowsPrivateSet()
    {
        const string Str = "test";

        var cb = new ContainerBuilder();
        cb.RegisterInstance(Str);
        var c = cb.Build();

        var obj = new HasMixedVisibilityProperties();

        Assert.Null(obj.PublicString);
        Assert.Null(obj.PrivateStringAccessor());
        c.InjectProperties(obj, new DelegatePropertySelector((p, _) => p.GetCustomAttributes<InjectAttribute>().Any()));
        Assert.Null(obj.PublicString);
        Assert.Equal(Str, obj.PrivateStringAccessor());
    }

    [Fact]
    public void InjectPropertiesWithPropertySelectorAllowsPrivateSet()
    {
        const string Str = "test";

        var cb = new ContainerBuilder();
        cb.RegisterInstance(Str);
        var c = cb.Build();

        var obj = new HasMixedVisibilityProperties();

        Assert.Null(obj.PublicString);
        Assert.Null(obj.PrivateStringAccessor());
        c.InjectProperties(obj, new InjectAttributePropertySelector());
        Assert.Null(obj.PublicString);
        Assert.Equal(Str, obj.PrivateStringAccessor());
    }

    [Fact]
    public void InjectUnsetPropertiesSkipsSetProperties()
    {
        const string Str = "test";

        var cb = new ContainerBuilder();
        cb.RegisterInstance(Str);
        var c = cb.Build();

        var obj = new HasPublicSetter()
        {
            Val = "set",
        };

        c.InjectUnsetProperties(obj);
        Assert.Equal("set", obj.Val);
    }

    [Fact]
    public void InjectUnsetPropertiesUsesPublicOnly()
    {
        const string Str = "test";

        var cb = new ContainerBuilder();
        cb.RegisterInstance(Str);
        var c = cb.Build();

        var obj = new HasMixedVisibilityProperties();

        Assert.Null(obj.PublicString);
        Assert.Null(obj.PrivateStringAccessor());
        c.InjectUnsetProperties(obj);
        Assert.Equal(Str, obj.PublicString);
        Assert.Null(obj.PrivateStringAccessor());
    }

    [Fact]
    public void ParameterForConstructorShouldNotAttachToProperty()
    {
        // Issue #789: If the parameters automatically flow from resolve
        // to property injection when PropertiesAutowired isn't specified
        // then properties get inadvertently resolved.
        var cb = new ContainerBuilder();
        cb.RegisterType<ConstructorParamNotAttachedToProperty>();
        var container = cb.Build();
        var resolved = container.Resolve<ConstructorParamNotAttachedToProperty>(TypedParameter.From("test"));
        Assert.Equal("test", resolved._id);
        Assert.Null(resolved.Name);
    }

    [Fact]
    public void PropertiesAutowiredAsksDefaultPropertySelectorSubclass()
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance("registered");
        builder.RegisterType<HasRequiredProperty>().WithProperty(nameof(HasRequiredProperty.Required), "configured").PropertiesAutowired(new RejectsAllPropertySelector());
        var container = builder.Build();

        var instance = container.Resolve<HasRequiredProperty>();

        Assert.Null(instance.Optional);
    }

    [Fact]
    public void PropertiesAutowiredCanSetBaseClassProperties()
    {
        // Issue #2 from Autofac.Configuration - Ensure properties in base classes can be set by config.
        var val = "Value";

        var builder = new ContainerBuilder();
        builder.RegisterInstance(val);
        builder.RegisterType<HasPublicSetterDerived>().PropertiesAutowired();

        var container = builder.Build();

        var instance = container.Resolve<HasPublicSetterDerived>();

        Assert.NotNull(instance);
        Assert.Equal(val, instance.Val);
    }

    [Fact]
    public void PropertiesAutowiredDoesNotSetNonPublicSetter()
    {
        var val = "Value";

        var builder = new ContainerBuilder();
        builder.RegisterInstance(val);
        builder.RegisterType<HasProtectedSetterWithDefaultValue>().PropertiesAutowired();

        var container = builder.Build();

        var instance = container.Resolve<HasProtectedSetterWithDefaultValue>();

        Assert.NotNull(instance);
        Assert.Equal("Default", instance.Val);
    }

    [Fact]
    public void PropertiesAutowiredDoesNotSetRequiredProperty()
    {
        // Issue #1369: The default selector ignores required properties; the cached check must too.
        var builder = new ContainerBuilder();
        builder.RegisterInstance("registered");
        builder.Register(_ => new HasRequiredProperty { Required = "lambda" }).PropertiesAutowired();
        var container = builder.Build();

        var instance = container.Resolve<HasRequiredProperty>();

        Assert.Equal("lambda", instance.Required);
        Assert.Equal("registered", instance.Optional);
    }

    [Fact]
    public void PropertiesAutowiredDoesNotSetStaticSetter()
    {
        var val = "Value";

        // Clear it out before the test runs
        HasStaticSetter.Val = null;

        var builder = new ContainerBuilder();
        builder.RegisterInstance(val);
        builder.RegisterType<HasStaticSetter>().PropertiesAutowired();

        var container = builder.Build();

        var instance = container.Resolve<HasStaticSetter>();

        Assert.NotNull(instance);
        Assert.Null(HasStaticSetter.Val);
    }

    [Fact]
    public void PropertiesAutowiredOverwritesSetProperties()
    {
        var val = "Value";

        var builder = new ContainerBuilder();
        builder.RegisterInstance(val);
        builder.RegisterType<HasPublicSetterWithDefaultValue>().PropertiesAutowired();

        var container = builder.Build();

        var instance = container.Resolve<HasPublicSetterWithDefaultValue>();

        Assert.NotNull(instance);
        Assert.Equal(val, instance.Val);
    }

    [Fact]
    public void PropertiesAutowiredPreservingSetValuesSkipsPropertyThatThrowsOnGet()
    {
        // Issue #799: a property whose getter throws is treated as set.
        var builder = new ContainerBuilder();
        builder.RegisterInstance("registered");
        builder.RegisterType<HasThrowingGetter>().PropertiesAutowired(PropertyWiringOptions.PreserveSetValues);
        var container = builder.Build();

        var instance = container.Resolve<HasThrowingGetter>();

        Assert.False(instance.ThrowingSetterCalled);
        Assert.Equal("registered", instance.Unset);
    }

    [Fact]
    public void PropertiesAutowiredSetsUnsetPublicSetter()
    {
        var val = "Value";

        var builder = new ContainerBuilder();
        builder.RegisterInstance(val);
        builder.RegisterType<HasPublicSetter>().PropertiesAutowired();
        var container = builder.Build();
        var instance = container.Resolve<HasPublicSetter>();
        Assert.NotNull(instance);
        Assert.Equal(val, instance.Val);
    }

    [Fact]
    public void PropertiesAutowiredSetsWriteOnlyPublicProperty()
    {
        var val = "Value";

        var builder = new ContainerBuilder();
        builder.RegisterInstance(val);
        builder.RegisterType<HasWriteOnlyProperty>().PropertiesAutowired();

        var container = builder.Build();
        var instance = container.Resolve<HasWriteOnlyProperty>();

        Assert.NotNull(instance);
        Assert.Equal(val, instance.GetVal());
    }

    [Fact]
    public void PropertiesAutowiredUsingDelegateSelector()
    {
        const string Str = "test";

        var cb = new ContainerBuilder();
        cb.Register(_ => new HasMixedVisibilityProperties())
            .PropertiesAutowired(new DelegatePropertySelector((p, _) => p.GetCustomAttributes<InjectAttribute>().Any()));
        cb.RegisterInstance(Str);

        var c = cb.Build();
        var obj = c.Resolve<HasMixedVisibilityProperties>();
        Assert.Null(obj.PublicString);
        Assert.Equal(Str, obj.PrivateStringAccessor());
    }

    [Fact]
    public void PropertiesAutowiredUsingInlineDelegate()
    {
        const string Str = "test";

        var cb = new ContainerBuilder();
        cb.RegisterType<HasMixedVisibilityProperties>()
            .PropertiesAutowired((propInfo, instance) => true);
        cb.RegisterInstance(Str); // Must register, otherwise delegate won't be called

        var c = cb.Build();
        var obj = c.Resolve<HasMixedVisibilityProperties>();

        Assert.Equal(Str, obj.PublicString);
        Assert.Equal(Str, obj.PrivateStringAccessor());
    }

    [Fact]
    public void PropertiesAutowiredUsingPropertySelector()
    {
        const string Str = "test";

        var cb = new ContainerBuilder();
        cb.Register(_ => new HasMixedVisibilityProperties())
            .PropertiesAutowired(new InjectAttributePropertySelector());
        cb.RegisterInstance(Str);

        var c = cb.Build();
        var obj = c.Resolve<HasMixedVisibilityProperties>();
        Assert.Null(obj.PublicString);
        Assert.Equal(Str, obj.PrivateStringAccessor());
    }

    [Fact]
    public void PropertiesAutowiredWithDelegateFactory()
    {
        // Issue #1275: A constructor parameter with the name 'value' messes
        // up property injection when used in conjunction with delegate factories.
        var cb = new ContainerBuilder();
        cb.RegisterType<CtorWithValueParameter>().PropertiesAutowired();
        var c = cb.Build();
        var factory = c.Resolve<CtorWithValueParameter.Factory>();
        Assert.NotNull(factory("test"));
    }

    [Fact]
    public void PropertiesNotSetIfNotSpecified()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<HasPublicSetter>();
        var container = builder.Build();
        var instance = container.Resolve<HasPublicSetter>();
        Assert.NotNull(instance);
        Assert.Null(instance.Val);
    }

    [Fact]
    public void PropertyInjectionPassesNamedParameterOfTheInstanceTypeBeingInjectedOnto()
    {
        var captured = Enumerable.Empty<Parameter>();
        var cb = new ContainerBuilder();
        cb.RegisterType<HasPublicSetter>().SingleInstance().PropertiesAutowired();
        cb.Register((context, parameters) =>
        {
            captured = parameters.ToArray();
            return "value";
        });

        var c = cb.Build();
        var instance = c.Resolve<HasPublicSetter>();
        var instanceType = captured.Named<Type>(ResolutionExtensions.PropertyInjectedInstanceTypeNamedParameter);
        Assert.Equal(instance.GetType(), instanceType);
    }

    [Fact]
    public void PropertyInjectionPassesTheInstanceTypeOfEachTypeBeingInjectedOnto()
    {
        // PR #645: property injection passes the type being injected onto; the cached parameter must be per type.
        var captured = new List<Type>();
        var cb = new ContainerBuilder();
        cb.RegisterType<HasPublicSetter>().PropertiesAutowired();
        cb.RegisterType<HasPublicSetterDerived>().PropertiesAutowired();
        cb.Register((context, parameters) =>
        {
            captured.Add(parameters.Named<Type>(ResolutionExtensions.PropertyInjectedInstanceTypeNamedParameter));
            return "value";
        });

        var c = cb.Build();
        c.Resolve<HasPublicSetter>();
        c.Resolve<HasPublicSetterDerived>();
        c.Resolve<HasPublicSetter>();

        Assert.Equal(new[] { typeof(HasPublicSetter), typeof(HasPublicSetterDerived), typeof(HasPublicSetter) }, captured);
    }

    [Fact]
    public void PropertySpecifiedAsResolveParameterWhenAutowired()
    {
        // Issue #289 tried to get parameters to work as passed in directly to resolve
        // but issue #789 found a problem with trying to do that. Now it's just
        // manual property injection that allows parameters.
        var builder = new ContainerBuilder();
        builder.RegisterType<ConstructorParamNotAttachedToProperty>().WithParameter(TypedParameter.From("ctor")).PropertiesAutowired();
        var container = builder.Build();

        var instance = container.Resolve<ConstructorParamNotAttachedToProperty>(new NamedPropertyParameter("Name", "value"));
        Assert.Equal("ctor", instance._id);
        Assert.Equal("value", instance.Name);
    }

    [Fact]
    public void PropertySpecifiedAsResolveParameterWhenAutowiredMayBeBothConstructorAndProperty()
    {
        // Issue #289 tried to get parameters to work as passed in directly to resolve
        // but issue #789 found a problem with trying to do that. Now it's just
        // manual property injection that allows parameters.
        var builder = new ContainerBuilder();
        builder.RegisterType<ConstructorParamNotAttachedToProperty>().PropertiesAutowired();
        var container = builder.Build();

        var instance = container.Resolve<ConstructorParamNotAttachedToProperty>(TypedParameter.From("test"));
        Assert.Equal("test", instance._id);
        Assert.Equal("test", instance.Name);
    }

    [Fact]
    public void SetterInjectionIgnoresArraysOfNullableValueTypes()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<HasNullableValueTypeArray>().PropertiesAutowired();
        var container = builder.Build();

        var instance = container.Resolve<HasNullableValueTypeArray>();

        Assert.Equal(new double?[] { null, 0.1, null }, instance.DoubleArray);
    }

    [Fact]
    public void SetterInjectionIgnoresArraysOfValueTypes()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<HasValueTypeArray>().PropertiesAutowired();
        var container = builder.Build();

        var instance = container.Resolve<HasValueTypeArray>();

        Assert.Equal(new byte[] { 1, 2, 3 }, instance.ByteArray);
    }

    [Fact]
    public void SetterInjectionIgnoresCollectionsOfNullableValueTypes()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<HasNullableValueTypeCollection>().PropertiesAutowired();
        var container = builder.Build();

        var instance = container.Resolve<HasNullableValueTypeCollection>();

        var expected = new ReadOnlyCollection<double?>(new double?[] { null, 0.1, null });
        Assert.Equal(expected, instance.DoubleCollectionInterface);
        Assert.Equal(expected, instance.DoubleCollection);
    }

    [Fact]
    public void SetterInjectionIgnoresCollectionsOfValueTypes()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<HasValueTypeCollection>().PropertiesAutowired();
        var container = builder.Build();

        var instance = container.Resolve<HasValueTypeCollection>();

        var expected = new Collection<byte> { 1, 2, 3 };
        Assert.Equal(expected, instance.ByteCollectionInterface);
        Assert.Equal(expected, instance.ByteCollection);
    }

    private class ConstructorParamNotAttachedToProperty
    {
        [SuppressMessage("SA1401", "SA1401", Justification = "Field access used in test.")]
        public string _id;

        public ConstructorParamNotAttachedToProperty(string id)
        {
            _id = id;
        }

        public string? Name
        {
            get; set;
        }
    }

    private class OwnerDependency
    {
    }

    private class PropertyOwnerWithDependency
    {
        public PropertyOwnerWithDependency(OwnerDependency dependency)
        {
        }

        public string? Value
        {
            get; set;
        }
    }

    private class HasRequiredProperty
    {
        public required string Required
        {
            get; set;
        }

        public string? Optional
        {
            get; set;
        }
    }

    private class HasThrowingGetter
    {
        public bool ThrowingSetterCalled
        {
            get; private set;
        }

        public string Throwing
        {
            get => throw new InvalidOperationException();
            set => ThrowingSetterCalled = value is not null;
        }

        public string? Unset
        {
            get; set;
        }
    }

    private class RejectsAllPropertySelector : DefaultPropertySelector
    {
        public RejectsAllPropertySelector()
            : base(false)
        {
        }

        public override bool InjectProperty(PropertyInfo propertyInfo, object instance) => false;
    }

    private class EnumProperty
    {
        public SimpleEnumeration Value
        {
            get; set;
        }
    }

    private class SplitAccess
    {
        public bool GetterCalled
        {
            get; set;
        }

        public bool SetterCalled
        {
            get; set;
        }

        public string? Value
        {
            private get
            {
                GetterCalled = true;
                return null;
            }

            set
            {
                SetterCalled = true;
                _ = value;
            }
        }
    }

    private interface IMyService
    {
        void AssertProp();
    }

    private sealed class DecoratedService : IMyService
    {
        public string? Prop
        {
            get; set;
        }

        public void AssertProp()
        {
            if (Prop is null)
            {
                throw new InvalidOperationException();
            }
        }
    }

    private sealed class ServiceDecorator : IMyService
    {
        private readonly IMyService _decorating;

        public ServiceDecorator(IMyService decorating)
        {
            _decorating = decorating;
        }

        public void AssertProp()
        {
            _decorating.AssertProp();
        }
    }

#if NET5_0_OR_GREATER
    private class HasInitOnlyProperties
    {
        public string? InjectedString
        {
            get; init;
        }
    }

    [Fact]
    public void CanInjectInitOnlyProperties()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<HasInitOnlyProperties>().PropertiesAutowired();
        builder.Register(context => "hello world");
        var container = builder.Build();

        var instance = container.Resolve<HasInitOnlyProperties>();

        Assert.Equal("hello world", instance.InjectedString);
    }
#endif

    [Fact]
    public void SetterInjectionIgnoresListsOfNullableValueTypes()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<HasNullableValueTypeList>().PropertiesAutowired();
        var container = builder.Build();

        var instance = container.Resolve<HasNullableValueTypeList>();

        var expected = new List<double?> { null, 0.1, null };
        Assert.Equal(expected, instance.DoubleListInterface);
        Assert.Equal(expected, instance.DoubleList);
    }

    [Fact]
    public void SetterInjectionIgnoresListsOfValueTypes()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<HasValueTypeList>().PropertiesAutowired();
        var container = builder.Build();

        var instance = container.Resolve<HasValueTypeList>();

        var expected = new List<byte> { 1, 2, 3 };
        Assert.Equal(expected, instance.ByteListInterface);
        Assert.Equal(expected, instance.ByteList);
    }

    [Fact]
    public void SetterInjectionPrivateGet()
    {
        var val = "Value";

        var builder = new ContainerBuilder();
        builder.RegisterInstance(val);
        builder.RegisterType<SplitAccess>().PropertiesAutowired();

        var container = builder.Build();
        var instance = container.Resolve<SplitAccess>();

        Assert.NotNull(instance);
        Assert.True(instance.SetterCalled);
        Assert.False(instance.GetterCalled);
    }

    [Fact]
    public void WithPropertyDelegateAllowsNullValue()
    {
        // Issue 1427: WithProperty should consistently allow null values.
        var builder = new ContainerBuilder();
        builder.RegisterType<HasPublicSetter>().WithProperty(t => t.Val, null);
        var container = builder.Build();
        var instance = container.Resolve<HasPublicSetter>();
        Assert.Null(instance.Val);
    }

    [Fact]
    public void WithPropertyExpressionSetsProperties()
    {
        const string A = "Hello";
        const bool B = true;
        var builder = new ContainerBuilder();

        builder.RegisterType<WithProps>()
            .WithProperty(x => x.A, A)
            .WithProperty(x => x.B, B);

        var container = builder.Build();
        var result = container.Resolve<WithProps>();

        Assert.Equal(A, result.A);
        Assert.Equal(B, result.B);
    }

    [Fact]
    public void WithPropertyNamedAllowsNullValue()
    {
        // Issue 1427: WithProperty should consistently allow null values.
        var builder = new ContainerBuilder();
        builder.RegisterType<HasPublicSetter>().WithProperty(nameof(HasPublicSetter.Val), null);
        var container = builder.Build();
        var instance = container.Resolve<HasPublicSetter>();
        Assert.Null(instance.Val);
    }

    [Fact]
    public void WithPropertyTypedAllowsNullValue()
    {
        // Issue 1427: WithProperty should consistently allow null values.
        var builder = new ContainerBuilder();
        builder.RegisterType<HasPublicSetter>().WithProperty(TypedParameter.From<string>(null!));
        var container = builder.Build();
        var instance = container.Resolve<HasPublicSetter>();
        Assert.Null(instance.Val);
    }

    private class HasNullableValueTypeArray
    {
        public HasNullableValueTypeArray()
        {
            DoubleArray = new double?[] { null, 0.1, null };
        }

        [SuppressMessage("CA1819", "CA1819", Justification = "Handles specific test case of an array property.")]
        public double?[] DoubleArray
        {
            get; set;
        }
    }

    private class HasNullableValueTypeCollection
    {
        public HasNullableValueTypeCollection()
        {
            DoubleCollection = new ReadOnlyCollection<double?>(new double?[] { null, 0.1, null });
            DoubleCollectionInterface = DoubleCollection;
        }

        public ReadOnlyCollection<double?> DoubleCollection
        {
            get; set;
        }

        public IReadOnlyCollection<double?> DoubleCollectionInterface
        {
            get; set;
        }
    }

    private class HasNullableValueTypeList
    {
        public HasNullableValueTypeList()
        {
            DoubleList = new List<double?> { null, 0.1, null };
            DoubleListInterface = DoubleList;
        }

        public List<double?> DoubleList
        {
            get; set;
        }

        public IList<double?> DoubleListInterface
        {
            get; set;
        }
    }

    private class HasValueTypeArray
    {
        public HasValueTypeArray()
        {
            ByteArray = new byte[] { 1, 2, 3 };
        }

        public byte[] ByteArray
        {
            get; set;
        }
    }

    private class HasValueTypeCollection
    {
        public HasValueTypeCollection()
        {
            ByteCollection = new Collection<byte> { 1, 2, 3 };
            ByteCollectionInterface = ByteCollection;
        }

        public Collection<byte> ByteCollection
        {
            get; set;
        }

        public ICollection<byte> ByteCollectionInterface
        {
            get; set;
        }
    }

    private class HasValueTypeList
    {
        public HasValueTypeList()
        {
            ByteList = new List<byte> { 1, 2, 3 };
            ByteListInterface = ByteList;
        }

        public List<byte> ByteList
        {
            get; set;
        }

        public IList<byte> ByteListInterface
        {
            get; set;
        }
    }
}
