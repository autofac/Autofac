// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Registration;

namespace Autofac.Test;

public class ModuleTests
{
    internal class ObjectModule : Module
    {
        protected override void Load(ContainerBuilder builder)
        {
            builder.RegisterInstance(new Service1());
        }
    }

    [Fact]
    public void LoadsRegistrations()
    {
        using var builder = Factory.CreateEmptyComponentRegistryBuilder();
        new ObjectModule().Configure(builder);
        var registry = builder.Build();

        Assert.True(registry.IsRegistered(new TypedService(typeof(Service1))));
    }

    [Fact]
    public void DetectsNullComponentRegistryArgument()
    {
        Assert.Throws<ArgumentNullException>(() => new ObjectModule().Configure(null!));
    }

    internal class AttachingModule : Module
    {
        public IList<IComponentRegistration> Registrations { get; set; } = new List<IComponentRegistration>();

        protected override void AttachToComponentRegistration(IComponentRegistryBuilder componentRegistry, IComponentRegistration registration)
        {
            base.AttachToComponentRegistration(componentRegistry, registration);
            Registrations.Add(registration);
        }
    }

    [Fact]
    public void ModifiedScopesHaveTheirOwnDelegate()
    {
        var attachingModule = new AttachingModule();
        Assert.Empty(attachingModule.Registrations);

        var builder = new ContainerBuilder();
        builder.RegisterModule(attachingModule);

        using (var container = builder.Build())
        {
            Assert.NotNull(container.ComponentRegistry.Properties[MetadataKeys.RegisteredPropertyKey]);
            using (container.BeginLifetimeScope(c =>
            {
                c.RegisterCallback(outerBuilder =>
                {
                    Assert.Equal(
                        container.ComponentRegistry.Properties[MetadataKeys.RegisteredPropertyKey],
                        outerBuilder.Properties[MetadataKeys.RegisteredPropertyKey]);

                    outerBuilder.Registered += (s, e) => { };

                    Assert.NotEqual(
                        container.ComponentRegistry.Properties[MetadataKeys.RegisteredPropertyKey],
                        outerBuilder.Properties[MetadataKeys.RegisteredPropertyKey]);
                });
                c.RegisterCallback(outerBuilder =>
                {
                    container.ComponentRegistry.Properties.TryGetValue(MetadataKeys.RegistrationSourceAddedPropertyKey, out var containerSourceAdded);
                    outerBuilder.Properties.TryGetValue(MetadataKeys.RegistrationSourceAddedPropertyKey, out var scopeSourceAdded);
                    Assert.Equal(containerSourceAdded, scopeSourceAdded);

                    outerBuilder.RegistrationSourceAdded += (s, e) => { };

                    Assert.NotEqual(
                        container.ComponentRegistry.Properties[MetadataKeys.RegisteredPropertyKey],
                        outerBuilder.Properties[MetadataKeys.RegisteredPropertyKey]);
                });

                c.RegisterType(typeof(Service1));
            }))
            {
                // Intentionally empty - testing module registration behavior.
            }
        }
    }

    internal class RegistryBuilderCapturingModule : Module
    {
        public IComponentRegistryBuilder? First
        {
            get; private set;
        }

        public IComponentRegistryBuilder? Second
        {
            get; private set;
        }

        public List<IComponentRegistration> Seen { get; } = new();

        protected override void Load(ContainerBuilder builder)
        {
            First = builder.ComponentRegistryBuilder;
            Second = builder.ComponentRegistryBuilder;
            First.Registered += (sender, e) => Seen.Add(e.ComponentRegistration);
            builder.RegisterType<Service1>();
        }
    }

    [Fact]
    public void ModuleBuilderHasItsOwnRegistryBuilderSharingTheProperties()
    {
        // The module's builder is created without a registry builder of its own; the one it
        // exposes is created on first use, and must stay the same object afterwards.
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();
        var module = new RegistryBuilderCapturingModule();

        module.Configure(registryBuilder);

        Assert.NotNull(module.First);
        Assert.Same(module.First, module.Second);
        Assert.NotSame(registryBuilder, module.First);
        Assert.Same(registryBuilder.Properties, module.First.Properties);
    }

    [Fact]
    public void HandlerAddedThroughModuleBuilderRegistryBuilderSeesTheModuleRegistrations()
    {
        // Registered handlers live in the shared properties, so one added through the module
        // builder's registry builder is raised by the registry being configured.
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();
        var module = new RegistryBuilderCapturingModule();

        module.Configure(registryBuilder);
        registryBuilder.Build();

        var registration = Assert.Single(module.Seen);
        Assert.Equal(typeof(Service1), registration.Activator.LimitType);
    }

    // #1446: A module that overrides neither hook (the common case that caused the
    // O(N^2) performance issue) must not subscribe to the registry events at all.
    internal class NoHookModule : Module
    {
        protected override void Load(ContainerBuilder builder)
        {
            builder.RegisterType<Service1>();
        }
    }

    [Fact]
    public void ModuleWithoutHookDoesNotSubscribeToRegisteredEvent()
    {
        // #1446: Subscribing replays every existing registration, so a module that
        // does not override AttachToComponentRegistration must not subscribe.
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();

        new NoHookModule().Configure(registryBuilder);

        var hasRegisteredHandler =
            registryBuilder.Properties.TryGetValue(MetadataKeys.RegisteredPropertyKey, out var registeredValue)
            && registeredValue is not null;

        Assert.False(hasRegisteredHandler);
    }

    [Fact]
    public void ModuleWithoutHookDoesNotSubscribeToRegistrationSourceAddedEvent()
    {
        // #1446: A module that does not override AttachToRegistrationSource must not
        // subscribe to the RegistrationSourceAdded event.
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();

        new NoHookModule().Configure(registryBuilder);

        var hasSourceHandler =
            registryBuilder.Properties.TryGetValue(MetadataKeys.RegistrationSourceAddedPropertyKey, out var sourceValue)
            && sourceValue is not null;

        Assert.False(hasSourceHandler);
    }

    // A module that overrides only AttachToComponentRegistration.
    internal class ComponentRegistrationHookModule : Module
    {
        public IList<IComponentRegistration> Seen { get; } = new List<IComponentRegistration>();

        protected override void AttachToComponentRegistration(
            IComponentRegistryBuilder componentRegistry,
            IComponentRegistration registration)
        {
            Seen.Add(registration);
        }
    }

    [Fact]
    public void ModuleOverridingComponentRegistrationHookSubscribesToRegisteredEvent()
    {
        // #1446: A module that overrides AttachToComponentRegistration must still subscribe.
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();

        new ComponentRegistrationHookModule().Configure(registryBuilder);

        var hasRegisteredHandler =
            registryBuilder.Properties.TryGetValue(MetadataKeys.RegisteredPropertyKey, out var registeredValue)
            && registeredValue is not null;

        Assert.True(hasRegisteredHandler);
    }

    [Fact]
    public void ModuleOverridingOnlyComponentRegistrationHookDoesNotSubscribeToRegistrationSourceAddedEvent()
    {
        // #1446: the two detection paths are independent - overriding only the
        // component-registration hook must not subscribe to the source-added event.
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();

        new ComponentRegistrationHookModule().Configure(registryBuilder);

        var hasSourceHandler =
            registryBuilder.Properties.TryGetValue(MetadataKeys.RegistrationSourceAddedPropertyKey, out var sourceValue)
            && sourceValue is not null;

        Assert.False(hasSourceHandler);
    }

    // A module that overrides only AttachToRegistrationSource.
    internal class RegistrationSourceHookModule : Module
    {
        public IList<IRegistrationSource> Seen { get; } = new List<IRegistrationSource>();

        protected override void AttachToRegistrationSource(
            IComponentRegistryBuilder componentRegistry,
            IRegistrationSource registrationSource)
        {
            Seen.Add(registrationSource);
        }
    }

    [Fact]
    public void ModuleOverridingRegistrationSourceHookSubscribesToRegistrationSourceAddedEvent()
    {
        // #1446: A module that overrides AttachToRegistrationSource must still subscribe.
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();

        new RegistrationSourceHookModule().Configure(registryBuilder);

        var hasSourceHandler =
            registryBuilder.Properties.TryGetValue(MetadataKeys.RegistrationSourceAddedPropertyKey, out var sourceValue)
            && sourceValue is not null;

        Assert.True(hasSourceHandler);
    }

    [Fact]
    public void ModuleOverridingOnlyRegistrationSourceHookDoesNotSubscribeToRegisteredEvent()
    {
        // #1446: the two detection paths are independent - overriding only the
        // source-added hook must not subscribe to the component-registered event.
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();

        new RegistrationSourceHookModule().Configure(registryBuilder);

        var hasRegisteredHandler =
            registryBuilder.Properties.TryGetValue(MetadataKeys.RegisteredPropertyKey, out var registeredValue)
            && registeredValue is not null;

        Assert.False(hasRegisteredHandler);
    }

    // Intermediate base class scenario: the override is declared on an abstract intermediate
    // class between Module and the concrete type, not directly on the concrete type.
    internal abstract class IntermediateModuleBase : Module
    {
        public IList<IComponentRegistration> Seen { get; } = new List<IComponentRegistration>();

        protected override void AttachToComponentRegistration(
            IComponentRegistryBuilder componentRegistry,
            IComponentRegistration registration)
        {
            Seen.Add(registration);
        }
    }

    internal class ConcreteIntermediateModule : IntermediateModuleBase
    {
        protected override void Load(ContainerBuilder builder)
        {
            builder.RegisterType<Service1>();
        }
    }

    [Fact]
    public void ModuleInheritingHookFromIntermediateBaseSubscribesToRegisteredEvent()
    {
        // #1446: a module whose override is declared on an intermediate base class must subscribe.
        using var registryBuilder = Factory.CreateEmptyComponentRegistryBuilder();

        new ConcreteIntermediateModule().Configure(registryBuilder);

        var hasRegisteredHandler =
            registryBuilder.Properties.TryGetValue(MetadataKeys.RegisteredPropertyKey, out var registeredValue)
            && registeredValue is not null;

        Assert.True(hasRegisteredHandler);
    }

    private class Service1
    {
    }
}
