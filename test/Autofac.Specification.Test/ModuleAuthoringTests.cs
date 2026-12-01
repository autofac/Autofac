// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Reflection;
using Autofac.Core;
using Autofac.Core.Registration;

namespace Autofac.Specification.Test;

public class ModuleAuthoringTests
{
    internal class AttachingModule : Module
    {
        public IList<IComponentRegistration> Registrations { get; set; } = new List<IComponentRegistration>();

        protected override void AttachToComponentRegistration(IComponentRegistryBuilder componentRegistry, IComponentRegistration registration)
        {
            base.AttachToComponentRegistration(componentRegistry, registration);
            Registrations.Add(registration);
        }
    }

    internal class ModuleExposingThisAssembly : Module
    {
        public Assembly ModuleThisAssembly
        {
            get
            {
                return ThisAssembly;
            }
        }
    }

    internal class ModuleIndirectlyExposingThisAssembly : ModuleExposingThisAssembly
    {
    }

    internal class PropertySetModule : Module
    {
        protected override void Load(ContainerBuilder builder)
        {
            // Increment a counter to show use of existing properties.
            var count = (int)builder.Properties["count"]!;
            count++;
            builder.Properties["count"] = count;

            if (!builder.Properties.ContainsKey("prop"))
            {
                // If Add is called twice, it'll throw.
                builder.Properties.Add("prop", "value");
            }
        }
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

    internal class NullRegistrationSource : IRegistrationSource
    {
        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            return Enumerable.Empty<IComponentRegistration>();
        }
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

    private class Service1
    {
    }

    private class Service2
    {
    }

    [Fact]
    public void AttachesToRegistrations()
    {
        var attachingModule = new AttachingModule();
        Assert.Empty(attachingModule.Registrations);

        var builder = new ContainerBuilder();
        builder.RegisterType(typeof(Service1));
        builder.RegisterModule(attachingModule);
        builder.RegisterInstance("Hello!");

        var container = builder.Build();

        Assert.Equal(container.ComponentRegistry.Registrations.Count(), attachingModule.Registrations.Count);
    }

    [Fact]
    public void AttachesToRegistrationsInScope()
    {
        var attachingModule = new AttachingModule();
        Assert.Empty(attachingModule.Registrations);

        var builder = new ContainerBuilder();
        builder.RegisterModule(attachingModule);

        using (var container = builder.Build())
        using (var scope = container.BeginLifetimeScope(c => c.RegisterType(typeof(Service1))))
        {
            var expected = container.ComponentRegistry.Registrations.Count() + scope.ComponentRegistry.Registrations.Count();
            Assert.Equal(expected, attachingModule.Registrations.Count);
        }
    }

    [Fact]
    public void AttachesToRegistrationsInNestedScope()
    {
        var attachingModule = new AttachingModule();
        Assert.Empty(attachingModule.Registrations);

        var builder = new ContainerBuilder();
        builder.RegisterModule(attachingModule);

        using (var container = builder.Build())
        using (var outerScope = container.BeginLifetimeScope(c => c.RegisterType(typeof(Service1))))
        using (var innerScope = outerScope.BeginLifetimeScope(c => c.RegisterType(typeof(Service2))))
        {
            var expected = container.ComponentRegistry.Registrations.Count()
                + outerScope.ComponentRegistry.Registrations.Count() + innerScope.ComponentRegistry.Registrations.Count();
            Assert.Equal(expected, attachingModule.Registrations.Count);
        }
    }

    [Fact]
    public void TheAssemblyExposedByThisAssemblyIsTheOneContainingTheConcreteModuleClass()
    {
        var module = new ModuleExposingThisAssembly();
        Assert.Same(typeof(ModuleExposingThisAssembly).GetTypeInfo().Assembly, module.ModuleThisAssembly);
    }

    [Fact]
    public void IndirectlyDerivedModulesCannotUseThisAssembly()
    {
        var module = new ModuleIndirectlyExposingThisAssembly();
        Assert.Throws<InvalidOperationException>(() => { _ = module.ModuleThisAssembly; });
    }

    [Fact]
    public void CanUseBuilderPropertyBag()
    {
        var builder = new ContainerBuilder();
        builder.Properties["count"] = 0;

        // Registering the module twice helps test whether
        // we can do things like detecting duplicates.
        builder.RegisterModule<PropertySetModule>();
        builder.RegisterModule<PropertySetModule>();

        var container = builder.Build();
        Assert.Equal(2, container.ComponentRegistry.Properties["count"]);
        Assert.Equal("value", builder.Properties["prop"]);
    }

    [Fact]
    public void ModuleOverridingComponentRegistrationHookStillReceivesRegistrations()
    {
        // #1446: regression guard - the overridden hook must still fire for registrations.
        var module = new ComponentRegistrationHookModule();
        var builder = new ContainerBuilder();
        builder.RegisterModule(module);
        builder.RegisterType<Service1>();

        using var container = builder.Build();

        Assert.NotEmpty(module.Seen);
    }

    [Fact]
    public void ModuleOverridingRegistrationSourceHookStillReceivesSources()
    {
        // #1446: regression guard - the overridden hook must still fire for sources.
        var module = new RegistrationSourceHookModule();
        var builder = new ContainerBuilder();
        builder.RegisterModule(module);
        builder.RegisterSource(new NullRegistrationSource());

        using var container = builder.Build();

        Assert.NotEmpty(module.Seen);
    }

    [Fact]
    public void ModuleInheritingHookFromIntermediateBaseStillReceivesRegistrations()
    {
        // #1446: the override-detection uses DeclaringType != typeof(Module), so an
        // override inherited from an intermediate base class must still fire.
        var module = new ConcreteIntermediateModule();
        var builder = new ContainerBuilder();
        builder.RegisterModule(module);
        builder.RegisterType<Service2>();

        using var container = builder.Build();

        Assert.NotEmpty(module.Seen);
    }
}
