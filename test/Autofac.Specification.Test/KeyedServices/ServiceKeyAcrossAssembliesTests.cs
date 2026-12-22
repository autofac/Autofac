// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Reflection;
using System.Reflection.Emit;
using Autofac.Test.Scenarios.KeyedBaseTypes;
using Autofac.Test.Scenarios.KeyedDerivedTypes;

namespace Autofac.Specification.Test.KeyedServices;

// Issue #1525: Autofac skips scanning members declared in an assembly whose metadata has no
// reference to ServiceKeyAttribute. These tests split each keyed type across assemblies, with
// and without that reference, so the key still has to arrive through the skipped path.
public class ServiceKeyAcrossAssembliesTests
{
    [Fact]
    public void ResolveKeyedClosedGenericOfKeyAwareDefinitionWithTypeArgumentFromOtherAssembly()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<DerivedAssemblyDependency>();
        builder.RegisterGeneric(typeof(KeyAwareGenericService<>)).Keyed("generic-definition", typeof(KeyAwareGenericService<>));
        using var container = builder.Build();

        var service = container.ResolveKeyed<KeyAwareGenericService<DerivedAssemblyDependency>>("generic-definition");

        Assert.Equal("generic-definition", service.Key);
        Assert.NotNull(service.Value);
    }

    [Fact]
    public void ResolveKeyedClosedGenericWithKeyAwareBaseAndTypeArgumentFromOtherAssembly()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<BaseAssemblyDependency>();
        builder.RegisterType<GenericDerivedFromRequiredKeyAwareBase<BaseAssemblyDependency>>().Keyed<GenericDerivedFromRequiredKeyAwareBase<BaseAssemblyDependency>>("generic-derived");
        using var container = builder.Build();

        var service = container.ResolveKeyed<GenericDerivedFromRequiredKeyAwareBase<BaseAssemblyDependency>>("generic-derived");

        Assert.Equal("generic-derived", service.Key);
        Assert.NotNull(service.Value);
    }

    [Fact]
    public void ResolveKeyedServiceDeclaredInDynamicAssembly()
    {
        var keyedType = EmitKeyedType();
        var builder = new ContainerBuilder();
        builder.RegisterType(keyedType).Keyed<object>("dynamic");
        using var container = builder.Build();

        var instance = container.ResolveKeyed<object>("dynamic");

        Assert.Equal("dynamic", keyedType.GetField("Key")!.GetValue(instance));
    }

    [Fact]
    public void ResolveKeyedServiceIgnoresServiceKeyConstructorParameterOnBaseClassInOtherAssembly()
    {
        // The base constructor parameter carries [ServiceKey], but the derived constructor
        // passes its own literal, so the key must not reach it.
        var builder = new ContainerBuilder();
        builder.RegisterType<DerivedPassingLiteralToKeyAwareConstructorBase>().Keyed<DerivedPassingLiteralToKeyAwareConstructorBase>("ignored-key");
        using var container = builder.Build();

        var service = container.ResolveKeyed<DerivedPassingLiteralToKeyAwareConstructorBase>("ignored-key");

        Assert.Equal("literal-from-derived", service.Key);
    }

    [Fact]
    public void ResolveKeyedServiceWithBaseClassFromAssemblyWithoutReference()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<KeyedUriBuilder>().Keyed<UriBuilder>("uri");
        using var container = builder.Build();

        var instance = Assert.IsType<KeyedUriBuilder>(container.ResolveKeyed<UriBuilder>("uri"));

        Assert.Equal("uri", instance.Key);
    }

    [Fact]
    public void ResolveKeyedServiceWithRequiredServiceKeyPropertyOnBaseClassInOtherAssembly()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<DerivedFromRequiredKeyAwareBase>().Keyed<DerivedFromRequiredKeyAwareBase>("inherited-required");
        using var container = builder.Build();

        var service = container.ResolveKeyed<DerivedFromRequiredKeyAwareBase>("inherited-required");

        Assert.Equal("inherited-required", service.Key);
    }

    [Fact]
    public void ResolveKeyedServiceWithServiceKeyPropertyOnBaseClassInOtherAssembly()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<DerivedFromKeyAwarePropertyBase>().Keyed<DerivedFromKeyAwarePropertyBase>("inherited-property").PropertiesAutowired();
        using var container = builder.Build();

        var service = container.ResolveKeyed<DerivedFromKeyAwarePropertyBase>("inherited-property");

        Assert.Equal("inherited-property", service.Key);
    }

    private static Type EmitKeyedType()
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("ServiceKeyDynamic"), AssemblyBuilderAccess.Run);
        var type = assembly.DefineDynamicModule("ServiceKeyDynamic").DefineType("DynamicKeyed", TypeAttributes.Public | TypeAttributes.Sealed);
        var field = type.DefineField("Key", typeof(object), FieldAttributes.Public);
        var constructor = type.DefineConstructor(MethodAttributes.Public, CallingConventions.Standard, new[] { typeof(object) });
        constructor.DefineParameter(1, ParameterAttributes.None, "key")
            .SetCustomAttribute(new CustomAttributeBuilder(typeof(ServiceKeyAttribute).GetConstructor(Type.EmptyTypes)!, Array.Empty<object>()));

        var il = constructor.GetILGenerator();
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Call, typeof(object).GetConstructor(Type.EmptyTypes)!);
        il.Emit(OpCodes.Ldarg_0);
        il.Emit(OpCodes.Ldarg_1);
        il.Emit(OpCodes.Stfld, field);
        il.Emit(OpCodes.Ret);

        return type.CreateType();
    }

    private sealed class KeyedUriBuilder : UriBuilder
    {
        public KeyedUriBuilder([ServiceKey] string key) => Key = key;

        public string Key
        {
            get;
        }
    }
}
