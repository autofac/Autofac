// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Globalization;
using Autofac.Features.OpenGenerics;

namespace Autofac.Test.Features.OpenGenerics;

public class OpenGenericRegistrationExtensionsTestsSplit
{
    private interface IG<T>
    {
    }

    private class FG<T>
    {
    }

    [Fact]
    public void RegisterGenericRejectsNonOpenGenericTypes()
    {
        var cb = new ContainerBuilder();
        Assert.Throws<ArgumentException>(() => cb.RegisterGeneric(typeof(List<int>)));
    }

    [Fact]
    public void NonGenericServiceTypesAreRejected()
    {
        var cb = new ContainerBuilder();
        cb.RegisterGeneric(typeof(IList<>)).As(typeof(object));
        Assert.Throws<ArgumentException>(() =>
        {
            cb.Build();
        });
    }

    [Fact]
    public void WhenAnOpenGenericIsRegisteredAndItProvidesNoImplementationItShouldHaveAGoodError()
    {
        var cb = new ContainerBuilder();
        cb.RegisterGeneric(typeof(FG<>)).As(typeof(IG<>));

        var exception = Assert.Throws<InvalidOperationException>(() => cb.Build());

        var message = string.Format(CultureInfo.InvariantCulture, OpenGenericServiceBinderResources.ImplementorDoesntImplementService, typeof(FG<>).FullName, typeof(IG<>).FullName);
        Assert.Equal(message, exception.Message);
    }
}
