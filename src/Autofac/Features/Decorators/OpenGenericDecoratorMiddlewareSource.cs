// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Activators.Reflection;
using Autofac.Core.Registration;
using Autofac.Core.Resolving.Pipeline;
using Autofac.Features.OpenGenerics;

namespace Autofac.Features.Decorators;

/// <summary>
/// Service middleware source that enables open generic decorators.
/// </summary>
internal sealed class OpenGenericDecoratorMiddlewareSource : IServiceMiddlewareSource
{
    private readonly DecoratorService _decoratorService;
    private readonly RegistrationData _registrationData;
    private readonly Service[] _services;
    private readonly ReflectionActivatorData _activatorData;
    private readonly IResolvePipelineBuilder _pipelineBuilder;
    private readonly Type[] _openServiceTypes;

    /// <summary>
    /// Initializes a new instance of the <see cref="OpenGenericDecoratorMiddlewareSource"/> class.
    /// </summary>
    /// <param name="decoratorService">The decorator service.</param>
    /// <param name="registrationData">The registration data for the decorator.</param>
    /// <param name="activatorData">The activator data for the decorator.</param>
    /// <param name="pipelineBuilder">
    /// The decorator's resolve pipeline, copied into each closed decorator registration. It must not change
    /// afterward, because it is copied on whichever thread first resolves each closed service.
    /// </param>
    public OpenGenericDecoratorMiddlewareSource(DecoratorService decoratorService, RegistrationData registrationData, ReflectionActivatorData activatorData, IResolvePipelineBuilder pipelineBuilder)
    {
        _decoratorService = decoratorService ?? throw new ArgumentNullException(nameof(decoratorService));
        _registrationData = registrationData ?? throw new ArgumentNullException(nameof(registrationData));
        _activatorData = activatorData ?? throw new ArgumentNullException(nameof(activatorData));
        _pipelineBuilder = pipelineBuilder ?? throw new ArgumentNullException(nameof(pipelineBuilder));

        // The source is created when the container is built, so the services no longer change.
        _services = registrationData.Services.ToArray();
        OpenGenericServiceBinder.EnforceBindable(activatorData.ImplementationType, _services);
        _openServiceTypes = OpenGenericServiceBinder.GetOpenServiceTypes(_services);
    }

    /// <inheritdoc/>
    [UnconditionalSuppressMessage(
        "AOT",
        "IL3050:RequiresDynamicCode",
        Justification = "This middleware source is only ever added to the container by the [RequiresDynamicCode] RegisterGenericDecorator API, so the dynamic-code requirement has already been surfaced to the caller at registration time. The resolve-time binding here cannot be reached without that opt-in.")]
    public void ProvideMiddleware(Service service, IComponentRegistryServices availableServices, IResolvePipelineBuilder pipelineBuilder)
    {
        if (service is IServiceWithType swt && OpenGenericServiceBinder.IsClosedFromAny(swt.ServiceType, _openServiceTypes))
        {
            var closedDecoratorService = new DecoratorService(swt.ServiceType, _decoratorService.Condition);

            // Try to bind to the service.
            if (OpenGenericServiceBinder.TryBindOpenGenericTypedService(closedDecoratorService, _services, _activatorData.ImplementationType, out var constructedImplementationType, out var services))
            {
                // Create a new closed-generic registration.
                var registration = new ComponentRegistration(
                    Guid.NewGuid(),
                    new ReflectionActivator(constructedImplementationType, _activatorData.ConstructorFinder, _activatorData.ConstructorSelector, _activatorData.ConfiguredParameters, _activatorData.ConfiguredProperties),
                    _registrationData.Lifetime,
                    _registrationData.Sharing,
                    _registrationData.Ownership,
                    _pipelineBuilder.Clone(),
                    services,
                    _registrationData.Metadata);

                // Build the resolve pipeline so we can invoke it.
                registration.BuildResolvePipeline(availableServices);

                // Add our closed decorator middleware to the pipeline.
                pipelineBuilder.Use(new DecoratorMiddleware(closedDecoratorService, registration), MiddlewareInsertionMode.StartOfPhase);
            }
        }
    }
}
