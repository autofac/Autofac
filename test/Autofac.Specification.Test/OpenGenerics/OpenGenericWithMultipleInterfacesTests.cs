// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Specification.Test.OpenGenerics;

public class OpenGenericWithMultipleInterfacesTests
{
    private interface IHandler<in T>
    {
        void Handle(T input);
    }

    private interface IFirstService<T>
    {
    }

    private interface ISecondService<T>
    {
    }

    private interface IPairFirst<T, TU>
    {
    }

    private interface IPairSecond<T, TU>
    {
    }

    private class BothServices<T> : IFirstService<T>, ISecondService<T>
    {
    }

    private class ReversedPair<T, TU> : IPairFirst<T, TU>, IPairSecond<TU, T>
    {
    }

    private class SharingProbeSource : IRegistrationSource
    {
        public bool IsAdapterForIndividualComponents => false;

        public InstanceSharing? Sharing
        {
            get; private set;
        }

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is TypedService { ServiceType: var type } && type == typeof(SharingProbeSource))
            {
                Sharing = registrationAccessor(new TypedService(typeof(ISecondService<int>))).Single().Registration.Sharing;
            }

            return Array.Empty<IComponentRegistration>();
        }
    }

    private class FirstInterfaceIsDocument<TDocument> :
        IHandler<TDocument>,
        IHandler<List<TDocument>>
    {
        public void Handle(TDocument input) => throw new NotImplementedException();

        public void Handle(List<TDocument> input) => throw new NotImplementedException();
    }

    private class FirstInterfaceIsListOfDocument<TDocument> :
        IHandler<List<TDocument>>,
        IHandler<TDocument>
    {
        public void Handle(TDocument input) => throw new NotImplementedException();

        public void Handle(List<TDocument> input) => throw new NotImplementedException();
    }

    [Theory]
    [InlineData(typeof(FirstInterfaceIsDocument<>), typeof(IHandler<object>), typeof(FirstInterfaceIsDocument<object>), false)]
    [InlineData(typeof(FirstInterfaceIsDocument<>), typeof(IHandler<object>), typeof(FirstInterfaceIsDocument<object>), true)]
    [InlineData(typeof(FirstInterfaceIsDocument<>), typeof(IHandler<List<object>>), typeof(FirstInterfaceIsDocument<List<object>>), false)]
    [InlineData(typeof(FirstInterfaceIsDocument<>), typeof(IHandler<List<object>>), typeof(FirstInterfaceIsDocument<List<object>>), true)]
    [InlineData(typeof(FirstInterfaceIsListOfDocument<>), typeof(IHandler<object>), typeof(FirstInterfaceIsListOfDocument<object>), false)]
    [InlineData(typeof(FirstInterfaceIsListOfDocument<>), typeof(IHandler<object>), typeof(FirstInterfaceIsListOfDocument<object>), true)]
    [InlineData(typeof(FirstInterfaceIsListOfDocument<>), typeof(IHandler<List<object>>), typeof(FirstInterfaceIsListOfDocument<List<object>>), false)]
    [InlineData(typeof(FirstInterfaceIsListOfDocument<>), typeof(IHandler<List<object>>), typeof(FirstInterfaceIsListOfDocument<List<object>>), true)]
    public void CorrectClosedGenericTypeResolvedWhenMultipleInterfacesImplemented(
        Type openGenericType,
        Type serviceType,
        Type resolvedType,
        bool registerAsImplementedInterfaces = false)
    {
        using var container = CreateContainerWithOpenGeneric(openGenericType, registerAsImplementedInterfaces);

        var instance = container.Resolve(serviceType);

        Assert.IsType(resolvedType, instance);
    }

    [Fact]
    public void LifetimeSetAfterAnInquiryDuringBuildApplies()
    {
        // Issue #1500: a registration made while the container is still being configured is not
        // kept, so configuration applied after the inquiry is used.
        var builder = new ContainerBuilder();
        var registration = builder.RegisterGeneric(typeof(BothServices<>)).As(typeof(IFirstService<>)).As(typeof(ISecondService<>));
        builder.RegisterCallback(registry =>
        {
            Assert.True(registry.IsRegistered(new TypedService(typeof(IFirstService<int>))));
            registration.SingleInstance();
        });
        using var container = builder.Build();

        Assert.Same(container.Resolve<IFirstService<int>>(), container.Resolve<ISecondService<int>>());
    }

    [Fact]
    public void LifetimeSetAfterAnInquiryDuringBuildIsSeenByTheNextInquiry()
    {
        // Issue #1500: each inquiry made while the container is being configured sees the
        // configuration as it is then, not a registration kept from an earlier inquiry.
        var builder = new ContainerBuilder();
        var registration = builder.RegisterGeneric(typeof(BothServices<>)).As(typeof(IFirstService<>)).As(typeof(ISecondService<>));
        var probe = new SharingProbeSource();
        builder.RegisterSource(probe);
        builder.RegisterCallback(registry =>
        {
            Assert.True(registry.IsRegistered(new TypedService(typeof(IFirstService<int>))));
            registration.SingleInstance();
        });
        builder.RegisterCallback(registry => registry.IsRegistered(new TypedService(typeof(SharingProbeSource))));
        using var container = builder.Build();

        Assert.Equal(InstanceSharing.Shared, probe.Sharing);
    }

    [Fact]
    public void ServicesBindingTheSameTypeInDifferentArgumentOrdersAreEachRegistered()
    {
        // Issue #1500: one closed implementation type can expose different service sets, depending on
        // which service closed it.
        var builder = new ContainerBuilder();
        builder.RegisterGeneric(typeof(ReversedPair<,>))
            .As(typeof(IPairFirst<,>), typeof(IPairSecond<,>))
            .Keyed("first", typeof(IPairFirst<,>))
            .Keyed("second", typeof(IPairSecond<,>));
        using var container = builder.Build();

        Assert.IsType<ReversedPair<int, string>>(container.Resolve<IPairFirst<int, string>>());
        Assert.IsType<ReversedPair<int, string>>(container.Resolve<IPairSecond<string, int>>());
    }

    private static IContainer CreateContainerWithOpenGeneric(Type type, bool registerAsImplementedInterfaces = false)
    {
        var builder = new ContainerBuilder();

        if (registerAsImplementedInterfaces)
        {
            builder.RegisterGeneric(type).AsImplementedInterfaces();
        }
        else
        {
            builder.RegisterGeneric(type).As(typeof(IHandler<>));
        }

        return builder.Build();
    }
}
