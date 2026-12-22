// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Globalization;
using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Registration;
using Autofac.Core.Resolving.Pipeline;
using Autofac.Features.Decorators;
using Autofac.Features.LightweightAdapters;
using Autofac.Features.OpenGenerics;
using Autofac.Util;

namespace Autofac;

/// <content>
/// Adds registration syntax to the <see cref="ContainerBuilder"/> type.
/// </content>
[SuppressMessage("Microsoft.Maintainability", "CA1506:AvoidExcessiveClassCoupling", Justification = "RegistrationBuilder is where all registration syntax lives.")]
public static partial class RegistrationExtensions
{
    private const string GenericDecoratorDynamicCodeWarning = "Registering an open generic decorator constructs closed generic types at runtime via MakeGenericType, which may require dynamic code generation when closed over value types and is not compatible with native AOT.";

    /// <summary>
    /// Decorate all components implementing service <typeparamref name="TService"/>
    /// using the provided <paramref name="decorator"/> function.
    /// The <paramref name="fromKey"/> and <paramref name="toKey"/> parameters must be different values.
    /// </summary>
    /// <typeparam name="TService">Service type being decorated.</typeparam>
    /// <param name="builder">Container builder.</param>
    /// <param name="decorator">Function decorating a component instance that provides
    /// <typeparamref name="TService"/>, given the context and parameters.</param>
    /// <param name="fromKey">Service key or name associated with the components being decorated.</param>
    /// <param name="toKey">Service key or name given to the decorated components.</param>
    /// <returns>The decorator registration for continued configuration.</returns>
    public static IRegistrationBuilder<TService, LightweightAdapterActivatorData, DynamicRegistrationStyle>
        RegisterDecorator<TService>(
            this ContainerBuilder builder,
            Func<IComponentContext, IEnumerable<Parameter>, TService, TService> decorator,
            object fromKey,
            object? toKey = null)
        where TService : notnull
    {
        if (builder == null)
        {
            throw new ArgumentNullException(nameof(builder));
        }

        if (decorator == null)
        {
            throw new ArgumentNullException(nameof(decorator));
        }

        return LightweightAdapterRegistrationExtensions.RegisterDecorator(builder, decorator, fromKey, toKey);
    }

    /// <summary>
    /// Decorate all components implementing service <typeparamref name="TService"/>
    /// using the provided <paramref name="decorator"/> function.
    /// The <paramref name="fromKey"/> and <paramref name="toKey"/> parameters must be different values.
    /// </summary>
    /// <typeparam name="TService">Service type being decorated.</typeparam>
    /// <param name="builder">Container builder.</param>
    /// <param name="decorator">Function decorating a component instance that provides
    /// <typeparamref name="TService"/>, given the context.</param>
    /// <param name="fromKey">Service key or name associated with the components being decorated.</param>
    /// <param name="toKey">Service key or name given to the decorated components.</param>
    /// <returns>The decorator registration for continued configuration.</returns>
    public static IRegistrationBuilder<TService, LightweightAdapterActivatorData, DynamicRegistrationStyle>
        RegisterDecorator<TService>(
            this ContainerBuilder builder,
            Func<IComponentContext, TService, TService> decorator,
            object fromKey,
            object? toKey = null)
        where TService : notnull
    {
        if (builder == null)
        {
            throw new ArgumentNullException(nameof(builder));
        }

        if (decorator == null)
        {
            throw new ArgumentNullException(nameof(decorator));
        }

        return LightweightAdapterRegistrationExtensions.RegisterDecorator<TService>(builder, (c, p, f) => decorator(c, f), fromKey, toKey);
    }

    /// <summary>
    /// Decorate all components implementing service <typeparamref name="TService"/>
    /// using the provided <paramref name="decorator"/> function.
    /// The <paramref name="fromKey"/> and <paramref name="toKey"/> parameters must be different values.
    /// </summary>
    /// <typeparam name="TService">Service type being decorated.</typeparam>
    /// <param name="builder">Container builder.</param>
    /// <param name="decorator">Function decorating a component instance that provides
    /// <typeparamref name="TService"/>.</param>
    /// <param name="fromKey">Service key or name associated with the components being decorated.</param>
    /// <param name="toKey">Service key or name given to the decorated components.</param>
    /// <returns>The decorator registration for continued configuration.</returns>
    public static IRegistrationBuilder<TService, LightweightAdapterActivatorData, DynamicRegistrationStyle>
        RegisterDecorator<TService>(
            this ContainerBuilder builder,
            Func<TService, TService> decorator,
            object fromKey,
            object? toKey = null)
        where TService : notnull
    {
        if (builder == null)
        {
            throw new ArgumentNullException(nameof(builder));
        }

        if (decorator == null)
        {
            throw new ArgumentNullException(nameof(decorator));
        }

        return LightweightAdapterRegistrationExtensions.RegisterDecorator<TService>(builder, (c, p, f) => decorator(f), fromKey, toKey);
    }

    /// <summary>
    /// Decorate all components implementing service <typeparamref name="TService"/>
    /// with decorator service <typeparamref name="TDecorator"/>.
    /// </summary>
    /// <typeparam name="TDecorator">Service type of the decorator. Must accept a parameter
    /// of type <typeparamref name="TService"/>, which will be set to the instance being decorated.</typeparam>
    /// <typeparam name="TService">Service type being decorated.</typeparam>
    /// <param name="builder">Container builder.</param>
    /// <param name="condition">A function that when provided with an <see cref="IDecoratorContext"/> instance determines if the decorator should be applied.</param>
    /// <returns>A builder allowing the decorator registration to be configured.</returns>
    public static IDecoratorRegistrationBuilder<TDecorator> RegisterDecorator<[DynamicallyAccessedMembers(ActivatorMemberTypes.ActivatedType)] TDecorator, TService>(this ContainerBuilder builder, Func<IDecoratorContext, bool>? condition = null)
        where TDecorator : notnull, TService
    {
        if (builder == null)
        {
            throw new ArgumentNullException(nameof(builder));
        }

        return AddDecorator(builder, RegistrationBuilder.ForType<TDecorator>(), typeof(TService), condition);
    }

    /// <summary>
    /// Decorate all components implementing service <paramref name="serviceType"/>
    /// with decorator service <paramref name="decoratorType"/>.
    /// </summary>
    /// <param name="builder">Container builder.</param>
    /// <param name="decoratorType">Service type of the decorator. Must accept a parameter
    /// of type <paramref name="serviceType"/>, which will be set to the instance being decorated.</param>
    /// <param name="serviceType">Service type being decorated.</param>
    /// <param name="condition">A function that when provided with an <see cref="IDecoratorContext"/> instance determines if the decorator should be applied.</param>
    /// <returns>A builder allowing the decorator registration to be configured.</returns>
    /// <exception cref="ArgumentException">
    /// Thrown if <paramref name="decoratorType"/> is not assignable to <paramref name="serviceType"/>.
    /// </exception>
    public static IDecoratorRegistrationBuilder<object> RegisterDecorator(
        this ContainerBuilder builder,
        [DynamicallyAccessedMembers(ActivatorMemberTypes.ActivatedType)] Type decoratorType,
        Type serviceType,
        Func<IDecoratorContext, bool>? condition = null)
    {
        if (builder == null)
        {
            throw new ArgumentNullException(nameof(builder));
        }

        if (decoratorType == null)
        {
            throw new ArgumentNullException(nameof(decoratorType));
        }

        if (serviceType == null)
        {
            throw new ArgumentNullException(nameof(serviceType));
        }

        // The registration is not created until the container is built, so make the check creating it
        // would make here, for the error to point at this call.
        if (decoratorType != typeof(object) && !serviceType.IsAssignableFrom(decoratorType))
        {
            throw new ArgumentException(string.Format(CultureInfo.CurrentCulture, RegistrationBuilderResources.ComponentDoesNotSupportService, decoratorType, serviceType));
        }

        return AddDecorator(builder, RegistrationBuilder.ForType(decoratorType), serviceType, condition);
    }

    /// <summary>
    /// Decorate all components implementing service <typeparamref name="TService"/>
    /// using the provided <paramref name="decorator"/> function.
    /// </summary>
    /// <typeparam name="TService">Service type being decorated.</typeparam>
    /// <param name="builder">Container builder.</param>
    /// <param name="decorator">Function decorating a component instance that provides
    /// <typeparamref name="TService"/>, given the context, parameters and service to decorate.</param>
    /// <param name="condition">A function that when provided with an <see cref="IDecoratorContext"/> instance determines if the decorator should be applied.</param>
    /// <returns>A builder allowing the decorator registration to be configured.</returns>
    public static IDecoratorRegistrationBuilder<TService> RegisterDecorator<TService>(
        this ContainerBuilder builder,
        Func<IComponentContext, IEnumerable<Parameter>, TService, TService> decorator,
        Func<IDecoratorContext, bool>? condition = null)
        where TService : class
    {
        if (builder == null)
        {
            throw new ArgumentNullException(nameof(builder));
        }

        if (decorator == null)
        {
            throw new ArgumentNullException(nameof(decorator));
        }

        var rb = RegistrationBuilder.ForDelegate((c, p) => decorator(c, p, GetDecoratedInstance<TService>(p)));

        return AddDecorator(builder, rb, typeof(TService), condition);
    }

    /// <summary>
    /// Decorate all components implementing open generic service <paramref name="decoratedServiceType"/>.
    /// The <paramref name="fromKey"/> and <paramref name="toKey"/> parameters must be different values.
    /// </summary>
    /// <param name="builder">Container builder.</param>
    /// <param name="decoratorType">
    /// The type of the decorator. Must be an open generic type, and accept a parameter
    /// of type <paramref name="decoratedServiceType"/>, which will be set to the instance being decorated.
    /// </param>
    /// <param name="decoratedServiceType">Service type being decorated. Must be an open generic type.</param>
    /// <param name="fromKey">Service key or name associated with the components being decorated.</param>
    /// <param name="toKey">Service key or name given to the decorated components.</param>
    /// <returns>The decorator registration for continued configuration.</returns>
    [RequiresDynamicCode(GenericDecoratorDynamicCodeWarning)]
    public static IRegistrationBuilder<object, OpenGenericDecoratorActivatorData, DynamicRegistrationStyle>
        RegisterGenericDecorator(
            this ContainerBuilder builder,
            [DynamicallyAccessedMembers(ActivatorMemberTypes.ActivatedType)] Type decoratorType,
            Type decoratedServiceType,
            object fromKey,
            object? toKey = null)
    {
        if (builder == null)
        {
            throw new ArgumentNullException(nameof(builder));
        }

        if (decoratorType == null)
        {
            throw new ArgumentNullException(nameof(decoratorType));
        }

        if (decoratedServiceType == null)
        {
            throw new ArgumentNullException(nameof(decoratedServiceType));
        }

        return OpenGenericRegistrationExtensions.RegisterGenericDecorator(builder, decoratorType, decoratedServiceType, fromKey, toKey);
    }

    /// <summary>
    /// Decorate all components implementing open generic service <paramref name="serviceType"/>.
    /// </summary>
    /// <param name="builder">Container builder.</param>
    /// <param name="decoratorType">The type of the decorator. Must be an open generic type, and accept a parameter
    /// of type <paramref name="serviceType"/>, which will be set to the instance being decorated.</param>
    /// <param name="serviceType">Service type being decorated. Must be an open generic type.</param>
    /// <param name="condition">A function that when provided with an <see cref="IDecoratorContext"/> instance determines if the decorator should be applied.</param>
    /// <returns>
    /// A builder allowing the decorator registration to be configured. The configuration applies to the
    /// decorator for every closed type.
    /// </returns>
    [RequiresDynamicCode(GenericDecoratorDynamicCodeWarning)]
    public static IDecoratorRegistrationBuilder<object> RegisterGenericDecorator(
        this ContainerBuilder builder,
        [DynamicallyAccessedMembers(ActivatorMemberTypes.ActivatedType)] Type decoratorType,
        Type serviceType,
        Func<IDecoratorContext, bool>? condition = null)
    {
        if (builder == null)
        {
            throw new ArgumentNullException(nameof(builder));
        }

        if (decoratorType == null)
        {
            throw new ArgumentNullException(nameof(decoratorType));
        }

        if (serviceType == null)
        {
            throw new ArgumentNullException(nameof(serviceType));
        }

        var rb = OpenGenericRegistrationExtensions.CreateGenericBuilder(decoratorType);

        // The middleware source is not created until the container is built, so make the check creating it
        // would make here, for the error to point at this call.
        OpenGenericServiceBinder.EnforceBindable(decoratorType, new[] { new DecoratorService(serviceType) });

        var decoratorBuilder = new DecoratorRegistrationBuilder<object>(serviceType, rb.RegistrationData, rb.ResolvePipeline, condition, (crb, decoratorService) =>
        {
            rb.As(decoratorService);
            crb.AddServiceMiddlewareSource(new OpenGenericDecoratorMiddlewareSource(decoratorService, rb.RegistrationData, rb.ActivatorData, rb.ResolvePipeline.Clone()));
        });

        builder.RegisterCallback(decoratorBuilder.Register);
        return decoratorBuilder;
    }

    /// <summary>
    /// Sets the condition that determines whether a decorator is applied.
    /// </summary>
    /// <typeparam name="TLimit">The most specific type to which instances of the decorator can be cast.</typeparam>
    /// <param name="registration">The decorator registration.</param>
    /// <param name="condition">
    /// A function that, given an <see cref="IDecoratorContext"/>, returns <see langword="true"/> if the
    /// decorator should be applied.
    /// </param>
    /// <returns>The decorator registration, to allow continued configuration.</returns>
    /// <remarks>
    /// This replaces any earlier condition, including one passed to <c>RegisterDecorator</c>. To combine
    /// conditions, read and set <see cref="IDecoratorRegistrationBuilder{TLimit}.Condition"/>.
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// Thrown if <paramref name="registration"/> or <paramref name="condition"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown if the container has already been built.
    /// </exception>
    public static IDecoratorRegistrationBuilder<TLimit> WithCondition<TLimit>(this IDecoratorRegistrationBuilder<TLimit> registration, Func<IDecoratorContext, bool> condition)
    {
        if (registration == null)
        {
            throw new ArgumentNullException(nameof(registration));
        }

        registration.Condition = condition ?? throw new ArgumentNullException(nameof(condition));
        return registration;
    }

    /// <summary>
    /// Associates a metadata value with a decorator registration.
    /// </summary>
    /// <typeparam name="TLimit">The most specific type to which instances of the decorator can be cast.</typeparam>
    /// <param name="registration">The decorator registration.</param>
    /// <param name="key">Key of the metadata item.</param>
    /// <param name="value">Value of the metadata item.</param>
    /// <returns>The decorator registration, to allow continued configuration.</returns>
    /// <exception cref="ArgumentNullException">
    /// Thrown if <paramref name="registration"/> or <paramref name="key"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// Thrown if the registration already has metadata with the same <paramref name="key"/>.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown if the container has already been built.
    /// </exception>
    public static IDecoratorRegistrationBuilder<TLimit> WithMetadata<TLimit>(this IDecoratorRegistrationBuilder<TLimit> registration, string key, object? value)
    {
        if (registration == null)
        {
            throw new ArgumentNullException(nameof(registration));
        }

        if (key == null)
        {
            throw new ArgumentNullException(nameof(key));
        }

        registration.Metadata.Add(key, value);
        return registration;
    }

    /// <summary>
    /// Associates a set of metadata values with a decorator registration.
    /// </summary>
    /// <typeparam name="TLimit">The most specific type to which instances of the decorator can be cast.</typeparam>
    /// <param name="registration">The decorator registration.</param>
    /// <param name="properties">The metadata values to add.</param>
    /// <returns>The decorator registration, to allow continued configuration.</returns>
    /// <exception cref="ArgumentNullException">
    /// Thrown if <paramref name="registration"/> or <paramref name="properties"/> is <see langword="null"/>.
    /// </exception>
    /// <exception cref="ArgumentException">
    /// Thrown if the registration already has metadata with the same key as one of the <paramref name="properties"/>.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown if the container has already been built.
    /// </exception>
    public static IDecoratorRegistrationBuilder<TLimit> WithMetadata<TLimit>(this IDecoratorRegistrationBuilder<TLimit> registration, IEnumerable<KeyValuePair<string, object?>> properties)
    {
        if (registration == null)
        {
            throw new ArgumentNullException(nameof(registration));
        }

        if (properties == null)
        {
            throw new ArgumentNullException(nameof(properties));
        }

        var metadata = registration.Metadata;
        foreach (var property in properties)
        {
            metadata.Add(property.Key, property.Value);
        }

        return registration;
    }

    /// <summary>
    /// Finds the decorated instance, the first <see cref="TypedParameter"/> for the service type. Looked up without
    /// LINQ, which allocated an iterator and an enumerator on every decoration.
    /// </summary>
    /// <typeparam name="TService">The service type being decorated.</typeparam>
    /// <param name="parameters">The parameters passed to the decorator.</param>
    /// <returns>The decorated instance.</returns>
    internal static TService GetDecoratedInstance<TService>(IEnumerable<Parameter> parameters)
        where TService : class
    {
        // An array is looped over directly, which avoids allocating an enumerator for it.
        if (parameters is Parameter[] parameterArray)
        {
            foreach (var parameter in parameterArray)
            {
                if (IsInstanceParameter<TService>(parameter))
                {
                    return GetInstance<TService>(parameter);
                }
            }
        }
        else
        {
            foreach (var parameter in parameters)
            {
                if (IsInstanceParameter<TService>(parameter))
                {
                    return GetInstance<TService>(parameter);
                }
            }
        }

        throw DecoratorRequiresInstanceParameter<TService>();
    }

    private static bool IsInstanceParameter<TService>(Parameter parameter)
        => parameter is TypedParameter typedParameter && typedParameter.Type == typeof(TService);

    private static TService GetInstance<TService>(Parameter parameter)
        where TService : class
        => (TService?)((TypedParameter)parameter).Value ?? throw DecoratorRequiresInstanceParameter<TService>();

    private static DependencyResolutionException DecoratorRequiresInstanceParameter<TService>()
        => new(string.Format(CultureInfo.CurrentCulture, RegistrationExtensionsResources.DecoratorRequiresInstanceParameter, typeof(TService).Name));

    /// <summary>
    /// Creates the builder for a decorator registration, and registers the decorator once the container is built.
    /// </summary>
    /// <typeparam name="TLimit">The most specific type to which instances of the decorator can be cast.</typeparam>
    /// <typeparam name="TActivatorData">Activator data type.</typeparam>
    /// <param name="builder">Container builder.</param>
    /// <param name="registration">The registration builder for the decorator.</param>
    /// <param name="serviceType">Service type being decorated.</param>
    /// <param name="condition">A function that determines if the decorator should be applied.</param>
    /// <returns>A builder allowing the decorator registration to be configured.</returns>
    private static DecoratorRegistrationBuilder<TLimit> AddDecorator<TLimit, TActivatorData>(
        ContainerBuilder builder,
        IRegistrationBuilder<TLimit, TActivatorData, SingleRegistrationStyle> registration,
        Type serviceType,
        Func<IDecoratorContext, bool>? condition)
        where TActivatorData : IConcreteActivatorData
    {
        // Creating the registration clones the pipeline, so it waits for the build to pick up configuration.
        var decoratorBuilder = new DecoratorRegistrationBuilder<TLimit>(serviceType, registration.RegistrationData, registration.ResolvePipeline, condition, (crb, decoratorService) =>
        {
            var decoratorRegistration = registration.As(decoratorService).CreateRegistration();
            var middleware = new DecoratorMiddleware(decoratorService, decoratorRegistration);

            // ContainerBuilder.RegisterServiceMiddleware would queue another callback, too late to run.
            crb.AddServiceMiddlewareSource(new ServiceWithTypeMiddlewareSource(serviceType, middleware, MiddlewareInsertionMode.StartOfPhase));
            crb.Register(decoratorRegistration);
        });

        builder.RegisterCallback(decoratorBuilder.Register);
        return decoratorBuilder;
    }
}
