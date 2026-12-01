// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Activators.Delegate;
using Autofac.Core.Lifetime;
using Autofac.Core.Registration;
using Autofac.Features.Decorators;
using Autofac.Specification.Test.Scenarios.RegistrationSources;

namespace Autofac.Specification.Test.LifetimeScopes;

public class LifetimeScopeTestsFromLifetimeScopeResolutionTests
{
    private interface ITest
    {
    }

    private class Test : ITest
    {
    }

    private class SimplifiedRegistrationSource : IRegistrationSource
    {
        private readonly ITest _instance;

        public bool IsAdapterForIndividualComponents
        {
            get;
        }

        public SimplifiedRegistrationSource(ITest instance) => _instance = instance;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            // Important that DecoratorService is not included here.
            if (service is not IServiceWithType serviceWithType || service is DecoratorService)
            {
                yield break;
            }

            if (IsTestType(serviceWithType.ServiceType))
            {
                yield return CreateRegistration(service, serviceWithType.ServiceType, (c, p) => _instance);
            }
        }

        private static bool IsTestType(Type serviceType) => typeof(ITest).IsAssignableFrom(serviceType);

        [SuppressMessage("CA2000", "CA2000", Justification = "The registration disposes of the activator automatically.")]
        private static ComponentRegistration CreateRegistration(Service service, Type serviceType, Func<IComponentContext, IEnumerable<Parameter>, object> factory)
            => new(
                Guid.NewGuid(),
                new DelegateActivator(serviceType, factory),
                CurrentScopeLifetime.Instance,
                InstanceSharing.None,
                InstanceOwnership.OwnedByLifetimeScope,
                new[] { service },
                new Dictionary<string, object?>());
    }

    [Fact]
    public void AdaptersInNestedScopeOverrideAdaptersInParent()
    {
        const string ParentInstance = "p";
        const string ChildInstance = "c";

        var builder = new ContainerBuilder();
        builder.ComponentRegistryBuilder.AddRegistrationSource(new ObjectRegistrationSource(ParentInstance));

        var parent = builder.Build();
        var child = parent.BeginLifetimeScope(lifetimeScopeBuilder =>
                lifetimeScopeBuilder.RegisterSource(new ObjectRegistrationSource(ChildInstance)));
        var fromChild = child.Resolve<object>();
        Assert.Same(ChildInstance, fromChild);
    }

    [Fact]
    public void RegistrationSourcesAreIsolatedToLifetimeScopes()
    {
        // Issue #1071 - Custom registration source implementations need to account for DecoratorService.
        var container = new ContainerBuilder().Build();

        var scope1RegisteredInstance = new Test();
        var scope2RegisteredInstance = new Test();

        using var scope1 = container.BeginLifetimeScope(builder => builder.RegisterSource(new SimplifiedRegistrationSource(scope1RegisteredInstance)));
        var scope1ResolvedInstance = scope1.Resolve<ITest>();
        Assert.Same(scope1RegisteredInstance, scope1ResolvedInstance);

        using var scope2 = scope1.BeginLifetimeScope(builder => builder.RegisterSource(new SimplifiedRegistrationSource(scope2RegisteredInstance)));
        var scope2ResolvedInstance = scope2.Resolve<ITest>();
        Assert.Same(scope2RegisteredInstance, scope2ResolvedInstance);
    }
}
