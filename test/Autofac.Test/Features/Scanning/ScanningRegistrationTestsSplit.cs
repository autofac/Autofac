// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Reflection;
using Autofac.Test.Scenarios.ScannedAssembly;

namespace Autofac.Test.Features.Scanning;

public class ScanningRegistrationTestsSplit
{
    [Fact]
    public void AsClosedTypesOfNullTypeProvidedThrowsException()
    {
        var cb = new ContainerBuilder();
        Assert.Throws<ArgumentNullException>(() => cb.RegisterAssemblyTypes(typeof(ICommand<>).GetTypeInfo().Assembly).
            AsClosedTypesOf(null!));
    }
}
