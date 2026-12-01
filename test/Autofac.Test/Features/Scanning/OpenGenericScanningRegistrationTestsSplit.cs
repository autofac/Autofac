// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Globalization;
using System.Reflection;
using Autofac.Test.Scenarios.ScannedAssembly;
using Autofac.Test.Scenarios.ScannedAssembly.MetadataAttributeScanningScenario;

namespace Autofac.Test.Features.Scanning;

public class OpenGenericScanningRegistrationTestsSplit
{
    [Fact]
    public void AssignableToNullTypeProvidedThrowsException()
    {
        var cb = new ContainerBuilder();
        Assert.Throws<ArgumentNullException>(() => cb.RegisterAssemblyOpenGenericTypes(typeof(ICommand<>).GetTypeInfo().Assembly)
            .AssignableTo(null!));

        Assert.Throws<ArgumentNullException>(() => cb.RegisterAssemblyOpenGenericTypes(typeof(ICommand<>).GetTypeInfo().Assembly)
            .AssignableTo(typeof(RedoOpenGenericCommand<>), (object)null!));

        Assert.Throws<ArgumentNullException>(() => cb.RegisterAssemblyOpenGenericTypes(typeof(ICommand<>).GetTypeInfo().Assembly)
            .AssignableTo(null!, "serviceKey"));

        Assert.Throws<ArgumentNullException>(() => cb.RegisterAssemblyOpenGenericTypes(typeof(ICommand<>).GetTypeInfo().Assembly)
            .AssignableTo(null!, t => t));
    }

    [Theory]
    [InlineData(typeof(ICloseCommand))]
    [InlineData(typeof(CloseCommand))]
    public void AssignableToClosedTypeProvidedNoneOpenGenericSourceRegistered(Type closedType)
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyOpenGenericTypes(typeof(ICommand<>).GetTypeInfo().Assembly)
            .AssignableTo(closedType);
        var c = cb.Build();

        Assert.False(c.RegisteredAnyOpenGenericTypeFromScanningAssembly());
    }

    [Fact]
    public void WhenMetadataNotFoundThrowException()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyOpenGenericTypes(typeof(ICommand<>).GetTypeInfo().Assembly)
                .Where(t => t == typeof(OpenGenericScannedComponentWithName<>))
                .WithMetadataFrom<ICloseCommand>();

        var ex = Assert.Throws<ArgumentException>(() => cb.Build());

        Assert.Equal(
            string.Format(CultureInfo.CurrentCulture, RegistrationExtensionsResources.MetadataAttributeNotFound, typeof(ICloseCommand), typeof(OpenGenericScannedComponentWithName<>)),
            ex.Message);
    }

    [Fact]
    public void WhenMultipleMetadataAttributesSameTypeThrowException()
    {
        var cb = new ContainerBuilder();
        cb.RegisterAssemblyOpenGenericTypes(typeof(ICommand<>).GetTypeInfo().Assembly)
                .Where(t => t == typeof(OpenGenericScannedComponentWithMultipleNames<>))
                .WithMetadataFrom<IHaveName>();

        var ex = Assert.Throws<ArgumentException>(() => cb.Build());

        Assert.Equal(
            string.Format(CultureInfo.CurrentCulture, RegistrationExtensionsResources.MultipleMetadataAttributesSameType, typeof(IHaveName), typeof(OpenGenericScannedComponentWithMultipleNames<>)),
            ex.Message);
    }

    [Fact]
    public void InNamespaceNullProvidedThrowException()
    {
        var cb = new ContainerBuilder();
        var ex = Assert.Throws<ArgumentNullException>(() =>
            cb.RegisterAssemblyOpenGenericTypes(typeof(ICommand<>).GetTypeInfo().Assembly).InNamespace(ns: ""));

        Assert.Equal("ns", ex.ParamName);
    }
}
