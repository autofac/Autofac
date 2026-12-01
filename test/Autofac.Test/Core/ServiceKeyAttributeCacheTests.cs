// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Reflection;
using System.Reflection.Emit;
using Autofac.Core;
using Autofac.Test.Scenarios.KeyedBaseTypes;
using Autofac.Test.Scenarios.KeyedDerivedTypes;

namespace Autofac.Test.Core;

public class ServiceKeyAttributeCacheTests
{
    [Fact]
    public void ParameterHasServiceKey_FindsConstructorParameter()
    {
        var constructor = typeof(NeedsConstructorKey).GetConstructors().Single();
        var parameter = constructor.GetParameters().Single();

        Assert.True(ServiceKeyAttributeCache.ParameterHasServiceKey(parameter));
    }

    [Fact]
    public void ParameterHasServiceKey_NullParameter()
    {
        Assert.Throws<ArgumentNullException>(() => ServiceKeyAttributeCache.ParameterHasServiceKey(null!));
    }

    [Fact]
    public void PropertyHasServiceKey_FindsProperty()
    {
        var property = typeof(NeedsPropertyKey).GetProperty(nameof(NeedsPropertyKey.Dependency))!;
        var setterParameter = property.SetMethod!.GetParameters().Single();

        Assert.True(ServiceKeyAttributeCache.PropertyHasServiceKey(property));
        Assert.True(ServiceKeyAttributeCache.ParameterHasServiceKey(setterParameter));
    }

    [Fact]
    public void PropertyHasServiceKey_NullProperty()
    {
        Assert.Throws<ArgumentNullException>(() => ServiceKeyAttributeCache.PropertyHasServiceKey(null!));
    }

    [Fact]
    public void TypeMayDeclareServiceKey_AssemblyThatReferencesAttribute()
    {
        Assert.True(ServiceKeyAttributeCache.TypeMayDeclareServiceKey(typeof(NeedsConstructorKey)));
        Assert.True(ServiceKeyAttributeCache.TypeMayDeclareServiceKey(typeof(RequiredKeyAwareBase)));
    }

#if NET5_0_OR_GREATER
    [Fact]
    public void TypeMayDeclareServiceKey_AssemblyWithoutReference()
    {
        Assert.False(ServiceKeyAttributeCache.TypeMayDeclareServiceKey(typeof(Uri)));
        Assert.False(ServiceKeyAttributeCache.TypeMayDeclareServiceKey(typeof(Assert)));
        Assert.False(ServiceKeyAttributeCache.TypeMayDeclareServiceKey(typeof(DerivedFromRequiredKeyAwareBase)));
    }
#endif

    [Fact]
    public void TypeMayDeclareServiceKey_AutofacAssembly()
    {
        Assert.True(ServiceKeyAttributeCache.TypeMayDeclareServiceKey(typeof(ContainerBuilder)));
    }

#if NET5_0_OR_GREATER
    [Fact]
    public void TypeMayDeclareServiceKey_ClearedWithAssembly()
    {
        var assembly = typeof(Uri).Assembly;
        var cache = ReflectionCacheSet.Shared.Internal.ServiceKeyReferenceByAssembly;

        ServiceKeyAttributeCache.TypeMayDeclareServiceKey(typeof(Uri));
        Assert.True(cache.ContainsKey(assembly));

        ReflectionCacheSet.Shared.Clear((_, assemblies) => assemblies.Contains(assembly));

        Assert.False(cache.ContainsKey(assembly));
    }

    [Fact]
    public void TypeMayDeclareServiceKey_ClosedGenericOfDefinitionWithoutReference()
    {
        Assert.False(ServiceKeyAttributeCache.TypeMayDeclareServiceKey(typeof(List<NeedsConstructorKey>)));
        Assert.False(ServiceKeyAttributeCache.TypeMayDeclareServiceKey(typeof(GenericDerivedFromRequiredKeyAwareBase<BaseAssemblyDependency>)));
    }
#endif

    [Fact]
    public void TypeMayDeclareServiceKey_ClosedGenericOfDefinitionWithReference()
    {
        // A closed generic's members are declared in its definition's assembly, whatever the
        // type arguments' assemblies reference.
        Assert.True(ServiceKeyAttributeCache.TypeMayDeclareServiceKey(typeof(KeyAwareGenericService<DerivedAssemblyDependency>)));
    }

    [Fact]
    public void TypeMayDeclareServiceKey_DynamicAssembly()
    {
        Assert.True(ServiceKeyAttributeCache.TypeMayDeclareServiceKey(EmitKeyedType()));
    }

    [Fact]
    public void TypeMayDeclareServiceKey_EveryLoadedType()
    {
        // The guard is safe only if it never rules out a type whose declared members carry
        // the attribute. Check that over every type loaded in the test process, including the
        // keyed types declared in this assembly and the keyed scenario assemblies.
        const BindingFlags DeclaredMembers = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        var ruledOut = 0;
        var keyed = 0;

        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            foreach (var type in GetLoadableTypes(assembly))
            {
                bool declaresAttribute;

                try
                {
                    declaresAttribute =
                        type.GetConstructors(DeclaredMembers).SelectMany(c => c.GetParameters()).Any(ServiceKeyAttributeCache.ParameterHasServiceKey) ||
                        type.GetProperties(DeclaredMembers).Any(ServiceKeyAttributeCache.PropertyHasServiceKey);
                }
                catch (Exception ex) when (ex is TypeLoadException or FileNotFoundException or FileLoadException)
                {
                    // Some test-host types apply attributes their runtime cannot load, so their
                    // members cannot be inspected by the existing scan either.
                    continue;
                }

                if (declaresAttribute)
                {
                    keyed++;
                }

                if (!ServiceKeyAttributeCache.TypeMayDeclareServiceKey(type))
                {
                    ruledOut++;
                    Assert.False(declaresAttribute, $"{type} declares [ServiceKey] but its assembly was ruled out.");
                }
            }
        }

#if NET5_0_OR_GREATER
        Assert.NotEqual(0, ruledOut);
#endif
        Assert.NotEqual(0, keyed);
    }

    [Fact]
    public void TypeMayDeclareServiceKey_NonRuntimeType()
    {
        Assert.True(ServiceKeyAttributeCache.TypeMayDeclareServiceKey(new TypeDelegator(typeof(Uri))));
    }

    [Fact]
    public void TypeMayDeclareServiceKey_NullType()
    {
        Assert.Throws<ArgumentNullException>(() => ServiceKeyAttributeCache.TypeMayDeclareServiceKey(null!));
    }

    private static IEnumerable<Type> GetLoadableTypes(Assembly assembly)
    {
        try
        {
            return assembly.GetTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            return ex.Types.OfType<Type>();
        }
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

    private sealed class NeedsConstructorKey
    {
        public NeedsConstructorKey([ServiceKey] object key)
        {
            Key = key;
        }

        public object Key
        {
            get;
        }
    }

    private sealed class NeedsPropertyKey
    {
        [ServiceKey]
        public object Dependency { get; set; } = default!;
    }
}
