// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Reflection;
using Autofac.Builder;
using Autofac.Core;
using Autofac.Features.Indexed;
using Autofac.Features.OpenGenerics;

namespace Autofac.Specification.Test;

internal static class Assertions
{
    public static void AssertRegistered<TService>(this IComponentContext context)
        where TService : notnull
    {
        Assert.True(context.IsRegistered<TService>());
    }

    public static void AssertRegistered<TService>(this IComponentContext context, string service)
        where TService : notnull
    {
        Assert.True(context.IsRegisteredWithName<TService>(service));
    }

    public static void AssertNotRegistered<TService>(this IComponentContext context)
        where TService : notnull
    {
        Assert.False(context.IsRegistered<TService>());
    }

    public static void AssertNotRegistered<TService>(this IComponentContext context, string service)
        where TService : notnull
    {
        Assert.False(context.IsRegisteredWithName<TService>(service));
    }

    public static void AssertSharing<TComponent>(this IComponentContext context, InstanceSharing sharing)
    {
        var cr = context.RegistrationFor<TComponent>();
        Assert.Equal(sharing, cr.Sharing);
    }

    public static void AssertLifetime<TComponent, TLifetime>(this IComponentContext context)
    {
        var cr = context.RegistrationFor<TComponent>();
        Assert.IsType<TLifetime>(cr.Lifetime);
    }

    public static void AssertOwnership<TComponent>(this IComponentContext context, InstanceOwnership ownership)
    {
        var cr = context.RegistrationFor<TComponent>();
        Assert.Equal(ownership, cr.Ownership);
    }

    public static IComponentRegistration RegistrationFor<TComponent>(this IComponentContext context)
    {
        return RegistrationFor(context, typeof(TComponent));
    }

    public static IComponentRegistration RegistrationFor(this IComponentContext context, Type componentType)
    {
        Assert.True(context.ComponentRegistry.TryGetRegistration(new TypedService(componentType), out var r));
        return r;
    }

    /// <summary>
    /// Looks at all registrations for <typeparamref name="TService"/> and validates that <typeparamref name="TFirstComponent"/> is not overridden by <typeparamref name="TLastComponent"/>.
    /// </summary>
    /// <param name="context">The context with registrations to inspect.</param>
    public static void AssertComponentRegistrationOrder<TService, TFirstComponent, TLastComponent>(this IComponentContext context)
    {
        var forService = new TypedService(typeof(TService));
        var firstComponent = typeof(TFirstComponent);
        var lastComponent = typeof(TLastComponent);

        var registrations = context.ComponentRegistry.RegistrationsFor(forService);

        var types = registrations.LookForComponents(new[] { firstComponent, lastComponent }).ToArray();
        Assert.True(types.Length == 2);

        var foundFirst = types[0] == firstComponent;
        var foundLast = types[1] == lastComponent;

        Assert.True(foundFirst);
        Assert.True(foundLast);
    }

    private static IEnumerable<Type> LookForComponents(this IEnumerable<IComponentRegistration> registrations, IEnumerable<Type> types)
    {
        return registrations
            .Select(registration => types.FirstOrDefault(type => registration.Activator.LimitType == type))
            .OfType<Type>();
    }
}
