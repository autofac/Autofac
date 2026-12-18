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

    private class BothServices<T> : IFirstService<T>, ISecondService<T>
    {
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
