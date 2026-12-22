// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core;
using Autofac.Specification.Test.Scenarios.RegistrationSources;

namespace Autofac.Specification.Test.RegistrationSources;

public sealed class RegistrationSourceTests
{
    private interface IFirst
    {
    }

    private interface ISecond
    {
    }

    private interface IGenericFirst<T>
    {
    }

    private interface IGenericSecond<T>
    {
    }

    [Fact]
    public void ComponentASourceReturnsForAnotherServiceIsNotAddedForIt()
    {
        // Issue #1500: a component is added only for the service the source was queried for, so a
        // source that answers one service cannot add or replace another's components.
        var builder = new ContainerBuilder();
        builder.RegisterType<SecondOnly>().As<ISecond>().PreserveExistingDefaults();
        builder.RegisterSource(new FirstOnlySource());
        using var container = builder.Build();

        Assert.IsType<SecondOnly>(container.Resolve<ISecond>());
        Assert.IsType<BothServices>(container.Resolve<IFirst>());

        Assert.IsType<SecondOnly>(container.Resolve<ISecond>());
        Assert.Single(container.Resolve<IEnumerable<ISecond>>());
    }

    [Fact]
    public void ComponentASourceReturnsThatDoesNotExposeTheServiceIsIgnored()
    {
        // Issue #1500: a component that doesn't expose the service the source was queried for isn't
        // added, even for the services it does expose.
        var builder = new ContainerBuilder();
        builder.RegisterSource(new MisdirectedSource());
        using var container = builder.Build();

        Assert.False(container.IsRegistered<IFirst>());
        Assert.False(container.IsRegistered<ISecond>());
        Assert.False(container.IsRegistered<BothServices>());
    }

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

    [Fact]
    public void SourceAddedToAnotherContainerGivesItItsOwnRegistrations()
    {
        // Issue #1500: an open generic source keeps the registration it made for each service set, but
        // only for the registry it made it for.
        var firstBuilder = new ContainerBuilder();
        firstBuilder.RegisterGeneric(typeof(GenericBoth<>)).As(typeof(IGenericFirst<>)).As(typeof(IGenericSecond<>)).SingleInstance();
        using var first = firstBuilder.Build();
        var fromFirst = first.Resolve<IGenericFirst<int>>();
        var source = first.ComponentRegistry.Sources.Single(s => s.ToString()!.Contains(typeof(GenericBoth<>).Name, StringComparison.Ordinal));

        var secondBuilder = new ContainerBuilder();
        secondBuilder.RegisterSource(source);
        var pipelinesBuilt = 0;
        secondBuilder.ComponentRegistryBuilder.Registered += (sender, e) =>
        {
            if (e.ComponentRegistration.Activator.LimitType == typeof(GenericBoth<int>))
            {
                e.ComponentRegistration.PipelineBuilding += (s, p) => pipelinesBuilt++;
            }
        };
        using var second = secondBuilder.Build();

        var fromSecond = second.Resolve<IGenericFirst<int>>();

        Assert.NotSame(fromFirst, fromSecond);
        Assert.Same(fromSecond, second.Resolve<IGenericSecond<int>>());
        Assert.Equal(1, pipelinesBuilt);
    }

    [Fact]
    public void SourceCreatingARegistrationPerQueryGivesEachServiceItsOwnComponent()
    {
        // Issue #1500: each service queries the source itself, so a shared component needs the
        // same registration for each.
        var builder = new ContainerBuilder();
        builder.RegisterSource(new BothServicesSource(shareRegistration: false));
        using var container = builder.Build();

        Assert.NotSame(container.Resolve<IFirst>(), container.Resolve<ISecond>());
        Assert.Equal(2, container.ComponentRegistry.Registrations.Count(r => r.Activator.LimitType == typeof(BothServices)));
    }

    [Fact]
    public void SourceLookingUpItsServiceSeesWhatItAlreadyReturned()
    {
        // Issue #1500: each registration is added as the source returns it, so a source that looks up
        // the service partway through sees the registrations it already returned.
        var builder = new ContainerBuilder();
        builder.RegisterSource(new SelfLookupSource());
        using var container = builder.Build();

        Assert.Equal(2, container.Resolve<IEnumerable<ISecond>>().Count());
    }

    [Fact]
    public void SourceReturningOneRegistrationForEachServiceSharesOneComponent()
    {
        var builder = new ContainerBuilder();
        builder.RegisterSource(new BothServicesSource(shareRegistration: true));
        using var container = builder.Build();

        Assert.Same(container.Resolve<IFirst>(), container.Resolve<ISecond>());
        Assert.Single(container.ComponentRegistry.Registrations, r => r.Activator.LimitType == typeof(BothServices));
    }

    private sealed class BothServices : IFirst, ISecond
    {
    }

    private sealed class GenericBoth<T> : IGenericFirst<T>, IGenericSecond<T>
    {
    }

    private sealed class BothServicesSource : IRegistrationSource
    {
        private readonly bool _shareRegistration;
        private IComponentRegistration? _registration;

        public BothServicesSource(bool shareRegistration)
        {
            _shareRegistration = shareRegistration;
        }

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is not IServiceWithType { ServiceType: var type } || (type != typeof(IFirst) && type != typeof(ISecond)))
            {
                return Array.Empty<IComponentRegistration>();
            }

            var registration = _shareRegistration ? _registration ??= Create() : Create();
            return new[] { registration };

            static IComponentRegistration Create()
                => RegistrationBuilder.ForType<BothServices>().As<IFirst, ISecond>().SingleInstance().CreateRegistration();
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

    private sealed class FirstOnlySource : IRegistrationSource
    {
        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is IServiceWithType { ServiceType: var type } && type == typeof(IFirst))
            {
                yield return RegistrationBuilder.ForType<BothServices>().As<IFirst, ISecond>().CreateRegistration();
            }
        }
    }

    /// <summary>
    /// Answers <see cref="IFirst"/> with a component that exposes other services instead.
    /// </summary>
    private sealed class MisdirectedSource : IRegistrationSource
    {
        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is IServiceWithType { ServiceType: var type } && type == typeof(IFirst))
            {
                yield return RegistrationBuilder.ForType<BothServices>().As<ISecond>().AsSelf().CreateRegistration();
            }
        }
    }

    private sealed class SecondOnly : ISecond
    {
    }

    /// <summary>
    /// Provides <see cref="ISecond"/>, and a second registration for it only if a lookup made after
    /// returning the first one sees it.
    /// </summary>
    private sealed class SelfLookupSource : IRegistrationSource
    {
        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is not IServiceWithType { ServiceType: var type } || type != typeof(ISecond))
            {
                yield break;
            }

            var first = RegistrationBuilder.ForType<SecondOnly>().As<ISecond>().CreateRegistration();
            yield return first;

            if (registrationAccessor(service).Any(r => ReferenceEquals(r.Registration, first)))
            {
                yield return RegistrationBuilder.ForType<SecondOnly>().As<ISecond>().CreateRegistration();
            }
        }
    }
}
