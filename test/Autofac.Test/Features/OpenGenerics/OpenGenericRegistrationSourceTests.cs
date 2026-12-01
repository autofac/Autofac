// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Reflection;
using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Resolving.Pipeline;
using Autofac.Features.OpenGenerics;
using Autofac.Test.Util;

namespace Autofac.Test.Features.OpenGenerics;

public class OpenGenericRegistrationSourceTests
{
    private interface I<T>
    {
    }

    private class A1<T> : DisposeTracker, I<T>
    {
    }

    [Fact]
    public void Ctor_ServiceNotInInheritanceChain()
    {
        Assert.Throws<ArgumentException>(() => ConstructSource(typeof(HaveTwoParameters<,>), typeof(IUnrelated)));
    }

    private class AWithNew<T> : I<T>
        where T : new()
    {
    }

    [Fact]
    public void Ctor_ServiceWithoutTypeParameters()
    {
        Assert.Throws<ArgumentException>(() => ConstructSource(typeof(HaveTwoParameters<,>), typeof(IHaveNoParameters)));
    }

    private class PWithNew
    {
    }

    [Fact]
    public void RegistrationsFor_ClassConstraintBroken()
    {
        Assert.False(CanGenerateActivatorForI<int>(typeof(AWithClass<>)));
    }

    private class AWithDisposable<T> : I<T>
        where T : IDisposable
    {
    }

    [Fact]
    public void RegistrationsFor_ClassConstraintMet()
    {
        Assert.True(CanGenerateActivatorForI<string>(typeof(AWithClass<>)));
    }

    [Fact]
    public void RegistrationsFor_ClosedService()
    {
        var g = ConstructSource(typeof(A1<>), typeof(I<>));

        var r = g
            .RegistrationsFor(new TypedService(typeof(I<int>)), s => null!)
            .Single();

        Assert.Equal(
            typeof(I<int>),
            r.Services.Cast<TypedService>().Single().ServiceType);

        var container = new ContainerBuilder().Build();
        var invoker = r.Activator.GetPipelineInvoker(container.ComponentRegistry);

        var activatedInstance = invoker(container, Factory.NoParameters);
        Assert.IsType<A1<int>>(activatedInstance);
    }

    private class AWithClass<T> : I<T>
        where T : class
    {
    }

    [Fact]
    public void RegistrationsFor_CodependentTypeConstraints()
    {
        var g = ConstructSource(typeof(Repository<,>));

        var rs = g.RegistrationsFor(new TypedService(typeof(Repository<EntityOfInt, int>)), s => null!);

        Assert.Single(rs);
    }

    [Fact]
    public void RegistrationsFor_ConstructorConstraintBroken()
    {
        Assert.False(CanGenerateActivatorForI<string>(typeof(AWithNew<>)));
    }

    private class AWithValue<T> : I<T>
        where T : struct
    {
    }

    [Fact]
    public void RegistrationsFor_ConstructorConstraintMet()
    {
        Assert.True(CanGenerateActivatorForI<PWithNew>(typeof(AWithNew<>)));
    }

    [Fact]
    public void RegistrationsFor_MultipleGenericParameters()
    {
        var g = ConstructSource(typeof(TwoParams<,>));

        var rs = g.RegistrationsFor(new TypedService(typeof(TwoParams<int, string>)), s => null!);

        Assert.Single(rs);
    }

    private static bool CanGenerateActivatorForI<TClosing>(Type implementor)
    {
        var g = ConstructSource(implementor, typeof(I<>));

        var rs = g.RegistrationsFor(new TypedService(typeof(I<TClosing>)), s => null!);

        return rs.Count() == 1;
    }

    private interface ITwoParams<T, TU>
    {
    }

    private class TwoParams<T, TU> : ITwoParams<T, TU>
    {
    }

    [Fact]
    public void RegistrationsFor_MultipleGenericParametersMappedFromService()
    {
        var g = ConstructSource(typeof(TwoParams<,>), typeof(ITwoParams<,>));

        var rs = g.RegistrationsFor(new TypedService(typeof(ITwoParams<int, string>)), s => null!);

        Assert.Single(rs);
    }

    [Fact]
    public void RegistrationsFor_ServiceMissingImplementationParameters()
    {
        Assert.False(SourceCanSupply<IHaveTwoParameters<int, int>>(typeof(HaveTwoParameters<,>)));
    }

    private interface IEntity<TId>
    {
    }

    private class EntityOfInt : IEntity<int>
    {
    }

    private class Repository<T, TId>
        where T : IEntity<TId>
    {
    }

    [Fact]
    public void RegistrationsFor_ServiceWithExtraParameters()
    {
        Assert.True(SourceCanSupply<IHaveThreeParameters<int, string, string>>(typeof(HaveTwoParameters<,>)));
    }

    private interface IHaveNoParameters
    {
    }

    private interface IHaveOneParameter<T>
    {
    }

    private interface IHaveTwoParameters<T, TU>
    {
    }

    private interface IHaveThreeParameters<T, TU, TV>
    {
    }

    private class HaveTwoParameters<T, TU> : IHaveThreeParameters<T, TU, TU>, IHaveTwoParameters<T, T>, IHaveOneParameter<T>, IHaveNoParameters
    {
    }

    private interface IUnrelated
    {
    }

    [Fact]
    public void RegistrationsFor_ServiceWithMismatchedParameters()
    {
        Assert.True(!SourceCanSupply<IHaveThreeParameters<int, string, decimal>>(typeof(HaveTwoParameters<,>)));
    }

    [Fact]
    public void RegistrationsFor_ServiceWithoutEnoughParameters()
    {
        Assert.False(SourceCanSupply<IHaveOneParameter<int>>(typeof(HaveTwoParameters<,>)));
    }

    [Fact]
    public void RegistrationsFor_TypeConstraintBroken()
    {
        Assert.False(CanGenerateActivatorForI<string>(typeof(AWithDisposable<>)));
    }

    [Fact]
    public void RegistrationsFor_TypeConstraintMet()
    {
        Assert.True(CanGenerateActivatorForI<DisposeTracker>(typeof(AWithDisposable<>)));
    }

    [Fact]
    public void RegistrationsFor_ValueConstraintBroken()
    {
        Assert.False(CanGenerateActivatorForI<string>(typeof(AWithValue<>)));
    }

    [Fact]
    public void RegistrationsFor_ValueConstraintMet()
    {
        Assert.True(CanGenerateActivatorForI<int>(typeof(AWithValue<>)));
    }

    private static bool SourceCanSupply<TClosedService>(Type component)
    {
        var service = typeof(TClosedService).GetGenericTypeDefinition();
        var source = ConstructSource(component, service);

        var closedServiceType = typeof(TClosedService);
        var registrations = source.RegistrationsFor(new TypedService(closedServiceType), s => Enumerable.Empty<ServiceRegistration>()).ToList();
        if (registrations.Count != 1)
        {
            return false;
        }

        var registration = registrations.Single();

        var container = new ContainerBuilder().Build();

        var invoker = registration.Activator.GetPipelineInvoker(container.ComponentRegistry);

        var instance = invoker(container, Factory.NoParameters);

        Assert.True(closedServiceType.GetTypeInfo().IsAssignableFrom(instance.GetType().GetTypeInfo()));
        return true;
    }

    private static OpenGenericRegistrationSource ConstructSource(Type component, Type? service = null)
    {
        return new OpenGenericRegistrationSource(
            new RegistrationData(new TypedService(service ?? component)),
            new ResolvePipelineBuilder(PipelineType.Registration),
            new ReflectionActivatorData(component));
    }
}
