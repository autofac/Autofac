// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Features.Metadata;

namespace Autofac.Specification.Test.Registration;

public class RegistrationEventTestsFromLifetimeEventTests
{
    [Fact]
    public void RegisteredCanModifyRegistrations()
    {
        var marker = "marker";
        var builder = new ContainerBuilder();
        builder
            .RegisterType<object>()
            .OnRegistered(e =>
            {
                e.ComponentRegistration.Metadata[marker] = marker;
            });

        var container = builder.Build();

        var obj = container.Resolve<Meta<object>>();
        Assert.Equal(marker, obj.Metadata[marker]);
    }

    [Fact]
    public void RegisteredRaisedOnContainerBuild()
    {
        var registeredRaised = 0;
        var builder = new ContainerBuilder();
        builder.RegisterType<object>().OnRegistered(e => registeredRaised++);
        using var container = builder.Build();
        Assert.Equal(1, registeredRaised);
    }
}
