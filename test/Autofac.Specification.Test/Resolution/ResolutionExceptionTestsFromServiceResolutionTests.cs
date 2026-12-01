// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core.Registration;
using Autofac.Specification.Test.Util;

namespace Autofac.Specification.Test.Resolution;

public class ResolutionExceptionTestsFromServiceResolutionTests
{
    [Fact]
    public void ResolvingUnregisteredServiceDescribesTheServiceInTheException()
    {
        using var target = Factory.CreateEmptyContainer();
        var ex = Assert.Throws<ComponentNotRegisteredException>(() => target.Resolve<object>());
        Assert.Contains("System.Object", ex.Message, StringComparison.Ordinal);
    }
}
