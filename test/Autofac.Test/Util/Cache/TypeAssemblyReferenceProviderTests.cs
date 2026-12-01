// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core;
using Autofac.Features.Indexed;
using Autofac.Util.Cache;

namespace Autofac.Test.Util.Cache;

public class TypeAssemblyReferenceProviderTests
{
    [Fact]
    public void GetAllReferencedAssemblies_MemberInfo()
    {
        var memberInfo = typeof(PropertyOwner<ContainerBuilder>).GetProperty(nameof(PropertyOwner<ContainerBuilder>.Property));
        Assert.NotNull(memberInfo);

        var expectedResults = new[] { typeof(ContainerBuilder), typeof(PropertyOwner<>) };

        var set = TypeAssemblyReferenceProvider.GetAllReferencedAssemblies(memberInfo);

        Assert.Distinct(set);
        Assert.Equal(expectedResults.Length, set.Count());

        foreach (var item in expectedResults)
        {
            Assert.Contains(item, expectedResults);
        }
    }

    [Theory]
    [InlineData(typeof(string), new[] { typeof(string) })]
    [InlineData(typeof(IEnumerable<ContainerBuilder>), new[] { typeof(IEnumerable<>), typeof(ContainerBuilder) })]
    [InlineData(typeof(IEnumerable<>), new[] { typeof(IEnumerable<>) })]
    [InlineData(typeof(IEnumerable<ContainerBuilder[]>), new[] { typeof(IEnumerable<>), typeof(ContainerBuilder) })]
    [InlineData(typeof(IEnumerable<IIndex<int, Assert>>), new[] { typeof(IEnumerable<>), typeof(IIndex<,>), typeof(Assert) })]
    [InlineData(typeof(DerivedClass), new[] { typeof(DerivedClass), typeof(RegistrationBuilder<,,>), typeof(Assert) })]
    [InlineData(typeof(GenericDerivedClass<Assert>), new[] { typeof(DerivedClass), typeof(RegistrationBuilder<,,>), typeof(Assert), typeof(object) })]
    [InlineData(typeof(DerivedClassFromGenericAbstract), new[] { typeof(DerivedClassFromGenericAbstract) })]
    public void GetAllReferencedAssemblies_Type(Type inputType, Type[] expandedTypeAssemblies)
    {
        Assert.NotNull(expandedTypeAssemblies);
        var set = TypeAssemblyReferenceProvider.GetAllReferencedAssemblies(inputType);

        Assert.Distinct(set);
        Assert.Equal(expandedTypeAssemblies.Length, set.Count());

        foreach (var item in expandedTypeAssemblies)
        {
            Assert.Contains(item, expandedTypeAssemblies);
        }
    }

    private abstract class GenericAbstractClass<T>
        where T : class
    {
    }

    private class DerivedClassFromGenericAbstract : GenericAbstractClass<DerivedClassFromGenericAbstract>
    {
    }

    private class DerivedClass
        : RegistrationBuilder<Assert, SimpleActivatorData, SingleRegistrationStyle>
    {
        public DerivedClass(Service defaultService, SimpleActivatorData activatorData, SingleRegistrationStyle style)
            : base(defaultService, activatorData, style)
        {
        }
    }

    private class GenericDerivedClass<T>
        : RegistrationBuilder<IIndex<T, object>, SimpleActivatorData, SingleRegistrationStyle>
    {
        public GenericDerivedClass(Service defaultService, SimpleActivatorData activatorData, SingleRegistrationStyle style)
            : base(defaultService, activatorData, style)
        {
        }
    }

    private class PropertyOwner<T>
    {
        public string? Property
        {
            get; set;
        }
    }
}
