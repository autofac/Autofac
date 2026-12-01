// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Activators.ProvidedInstance;
using Autofac.Core.Activators.Reflection;
using Autofac.Core.Lifetime;
using Autofac.Core.Registration;
using Autofac.Util;

namespace Autofac.Specification.Test;

internal static class Factory
{
    public static IComponentRegistration CreateSingletonRegistration<T>(T instance)
        where T : notnull
    {
        return RegistrationBuilder
            .ForDelegate((c, p) => instance)
            .SingleInstance()
            .CreateRegistration();
    }

    public static IComponentRegistration CreateSingletonObjectRegistration(object instance)
    {
        return CreateSingletonRegistration(instance);
    }

    public static ReflectionActivator CreateReflectionActivator(Type implementation)
    {
        return CreateReflectionActivator(
            implementation,
            NoParameters);
    }

    public static ReflectionActivator CreateReflectionActivator(Type implementation, IEnumerable<Parameter> parameters)
    {
        return CreateReflectionActivator(
            implementation,
            parameters,
            NoProperties);
    }

    public static ReflectionActivator CreateReflectionActivator(Type implementation, IEnumerable<Parameter> parameters, IEnumerable<Parameter> properties)
    {
        return new ReflectionActivator(
            implementation,
            new DefaultConstructorFinder(),
            new MostParametersConstructorSelector(),
            parameters,
            properties);
    }

    public static ReflectionActivator CreateReflectionActivator(Type implementation, IConstructorFinder customFinder)
    {
        return new ReflectionActivator(
            implementation,
            customFinder,
            new MostParametersConstructorSelector(),
            NoParameters,
            NoProperties);
    }

    public static ReflectionActivator CreateReflectionActivator(Type implementation, IConstructorSelector customSelector)
    {
        return new ReflectionActivator(
            implementation,
            new DefaultConstructorFinder(),
            customSelector,
            NoParameters,
            NoProperties);
    }

    public static IContainer CreateEmptyContainer()
    {
        return new ContainerBuilder().Build();
    }

    public static readonly IEnumerable<Parameter> NoParameters = Enumerable.Empty<Parameter>();

    public static readonly IEnumerable<Parameter> NoProperties = Enumerable.Empty<Parameter>();
}
