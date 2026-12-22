// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Features.ResolveAnything;

namespace Autofac.Test.Features.ResolveAnything;

public class AnyConcreteTypeNotAlreadyRegisteredSourceTests
{
    private interface IInterfaceType
    {
    }

    private abstract class AbstractType
    {
    }

    [Theory]
    [InlineData(typeof(string))]
    [InlineData(typeof(IInterfaceType))]
    [InlineData(typeof(AbstractType))]
    [InlineData(typeof(Delegate))]
    [InlineData(typeof(MulticastDelegate))]
    [InlineData(typeof(Tuple<>))]
    public void RegistrationsFor_IgnoredServiceType(Type serviceType)
    {
        var source = new AnyConcreteTypeNotAlreadyRegisteredSource();
        var service = new TypedService(serviceType);
        Assert.False(source.RegistrationsFor(service, s => Enumerable.Empty<ServiceRegistration>()).Any(), $"Failed: {serviceType}");
    }
}
