// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Resolving.Pipeline;
using Autofac.Features.Metadata;

namespace Autofac.Specification.Test.Registration;

public class RegistrationEventTests
{
    [Fact]
    public void ComponentRegisteredDuringResolveRaisesTheRegisteredEvent()
    {
        var activatedInstances = new List<object>();

        var builder = new ContainerBuilder();
        builder.RegisterCallback(x => x.Registered += (o, registration) =>
        {
            registration.ComponentRegistration.ConfigurePipeline(builder =>
                builder.Use(PipelinePhase.Activation, (context, next) =>
                {
                    next(context);

                    activatedInstances.Add(context.Instance!);
                }));
        });

        builder.RegisterGeneric(typeof(Repository<>)).As(typeof(IRepository<>));
        builder.RegisterType<Controller>().PropertiesAutowired();

        var container = builder.Build();
        var controller = container.Resolve<Controller>();
        controller.UseTheRepository();

        Assert.Contains(activatedInstances, instance => instance is Controller);
        Assert.Contains(activatedInstances, instance => instance is IRepository<object>);
    }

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

    private interface IRepository<T>
    {
    }

    private class Repository<T> : IRepository<T>
    {
    }

    private class Controller
    {
        public Lazy<IRepository<object>>? TheRepository
        {
            get; set;
        }

        public void UseTheRepository()
        {
            Assert.NotNull(TheRepository);
            Assert.NotNull(TheRepository.Value);
        }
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
