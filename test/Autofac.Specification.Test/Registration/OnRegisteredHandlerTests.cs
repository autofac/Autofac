// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Specification.Test.Registration;

public class OnRegisteredHandlerTests
{
    [Fact]
    public void OnRegisteredHandlerReceivesTheRegistrationInTheContainer()
    {
        var builder = new ContainerBuilder();
        IComponentRegistration? registered = null;
        builder.RegisterType<object>().OnRegistered(e => registered = e.ComponentRegistration);

        using var container = builder.Build();

        Assert.NotNull(registered);
        Assert.Same(registered, container.ComponentRegistry.RegistrationsFor(new TypedService(typeof(object))).Single());
    }
}
