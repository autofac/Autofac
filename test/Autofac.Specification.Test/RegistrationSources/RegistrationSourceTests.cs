// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Specification.Test.Scenarios.RegistrationSources;

namespace Autofac.Specification.Test.RegistrationSources;

public sealed class RegistrationSourceTests
{
    [Fact]
    public void RegisterSourceByTypeProvidesServices()
    {
        var builder = new ContainerBuilder();

        builder.RegisterSource<ObjectRegistrationSource>();

        using (var container = builder.Build())
        {
            var service = container.Resolve<object>();
            Assert.NotNull(service);
        }
    }

    [Fact]
    public void RegisteredSourceIsConsultedWhenContainerIsBuilt()
    {
        var source = new EmptyRegistrationSource();
        var builder = new ContainerBuilder();

        builder.RegisterSource(source);

        Assert.False(source.RegistrationsForCalled);
        using (var container = builder.Build())
        {
            Assert.True(source.RegistrationsForCalled);
        }
    }

    private sealed class EmptyRegistrationSource : IRegistrationSource
    {
        public bool RegistrationsForCalled
        {
            get; private set;
        }

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            RegistrationsForCalled = true;
            return Enumerable.Empty<IComponentRegistration>();
        }
    }
}
