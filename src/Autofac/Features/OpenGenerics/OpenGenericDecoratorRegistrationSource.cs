// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Globalization;
using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Activators.Reflection;
using Autofac.Core.Registration;
using Autofac.Core.Resolving.Pipeline;

namespace Autofac.Features.OpenGenerics;

/// <summary>
/// Registration source for handling open generic decorators.
/// </summary>
internal sealed class OpenGenericDecoratorRegistrationSource : IRegistrationSource
#if NETCOREAPP1_0_OR_GREATER
    , IReleaseCollectibleRegistrations
#endif
{
    private readonly RegistrationData _registrationData;
    private readonly Service[] _services;
    private readonly OpenGenericDecoratorActivatorData _activatorData;
    private readonly IResolvePipelineBuilder _existingPipeline;
    private readonly Type[] _openServiceTypes;

    /// <summary>
    /// Each service of a decorator exposing several is queried separately, and must get
    /// the same registration for each decorated component and closed service set.
    /// </summary>
    private readonly RegistryScopedRegistrations<(ServiceRegistration Decorated, Type Decorator, ServiceSet Services)>? _sharedDecorators;

    private readonly CollectibleSharedRegistrations<(ServiceRegistration Decorated, Type Decorator, ServiceSet Services)>? _collectibleSharedDecorators;

    /// <summary>
    /// Initializes a new instance of the <see cref="OpenGenericDecoratorRegistrationSource"/> class.
    /// </summary>
    /// <param name="registrationData">The registration data for the open generic.</param>
    /// <param name="existingPipelineBuilder">The pipeline for the existing open generic registration.</param>
    /// <param name="activatorData">The activator data.</param>
    public OpenGenericDecoratorRegistrationSource(
        RegistrationData registrationData,
        IResolvePipelineBuilder existingPipelineBuilder,
        OpenGenericDecoratorActivatorData activatorData)
    {
        if (registrationData == null)
        {
            throw new ArgumentNullException(nameof(registrationData));
        }

        if (activatorData == null)
        {
            throw new ArgumentNullException(nameof(activatorData));
        }

        // The source is created when the container is built, so the services no longer change.
        var services = registrationData.Services.ToArray();
        OpenGenericServiceBinder.EnforceBindable(activatorData.ImplementationType, services);

        if (services.Contains((Service)activatorData.FromService))
        {
            throw new ArgumentException(string.Format(CultureInfo.CurrentCulture, OpenGenericDecoratorRegistrationSourceResources.FromAndToMustDiffer, activatorData.FromService));
        }

        _registrationData = registrationData;
        _services = services;
        _activatorData = activatorData;
        _existingPipeline = existingPipelineBuilder;
        _openServiceTypes = OpenGenericServiceBinder.GetOpenServiceTypes(services);

        if (services.Length > 1)
        {
            _sharedDecorators = new RegistryScopedRegistrations<(ServiceRegistration Decorated, Type Decorator, ServiceSet Services)>();
            _collectibleSharedDecorators = new CollectibleSharedRegistrations<(ServiceRegistration Decorated, Type Decorator, ServiceSet Services)>();
        }
    }

    /// <inheritdoc/>
    public bool IsAdapterForIndividualComponents => true;

    /// <inheritdoc/>
    [UnconditionalSuppressMessage(
        "AOT",
        "IL3050:RequiresDynamicCode",
        Justification = "This registration source is only ever added to the container by the [RequiresDynamicCode] RegisterGenericDecorator API, so the dynamic-code requirement has already been surfaced to the caller at registration time. The resolve-time binding here cannot be reached without that opt-in.")]
    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        if (service == null)
        {
            throw new ArgumentNullException(nameof(service));
        }

        if (registrationAccessor == null)
        {
            throw new ArgumentNullException(nameof(registrationAccessor));
        }

        if (service is not IServiceWithType swt || !OpenGenericServiceBinder.IsClosedFromAny(swt.ServiceType, _openServiceTypes))
        {
            return Enumerable.Empty<IComponentRegistration>();
        }

        if (OpenGenericServiceBinder.TryBindOpenGenericTypedService(swt, _services, _activatorData.ImplementationType, out var constructedImplementationType, out var services))
        {
            // Every service of the set decorates the component closed from the decorated service, not
            // from whichever service was queried.
            var decoratedType = DecoratedTypeIn(services) ?? swt.ServiceType;
            var fromService = _activatorData.FromService.ChangeType(decoratedType);

            IComponentRegistration Create(ServiceRegistration cr) => RegistrationBuilder.CreateRegistration(
                Guid.NewGuid(),
                _registrationData,
                new ReflectionActivator(constructedImplementationType, _activatorData.ConstructorFinder, _activatorData.ConstructorSelector, AddDecoratedComponentParameter(fromService, decoratedType, cr, _activatorData.ConfiguredParameters), _activatorData.ConfiguredProperties),
                _existingPipeline,
                services);

            if (_sharedDecorators is null)
            {
                return registrationAccessor(fromService).Select(Create);
            }

            if (CollectibleService.TypeInvolvesCollectibleTypes(constructedImplementationType))
            {
                return registrationAccessor(fromService).Select(cr => _collectibleSharedDecorators!.GetOrAdd(registrationAccessor, (cr, constructedImplementationType, new ServiceSet(services)), key => Create(key.Decorated)));
            }

            return registrationAccessor(fromService).Select(cr => _sharedDecorators.GetOrAdd(registrationAccessor, (cr, constructedImplementationType, new ServiceSet(services)), key => Create(key.Decorated)));
        }

        return Enumerable.Empty<IComponentRegistration>();
    }

#if NETCOREAPP1_0_OR_GREATER
    /// <inheritdoc/>
    public void ReleaseCollectibleRegistrations(System.Runtime.Loader.AssemblyLoadContext loadContext)
        => _collectibleSharedDecorators?.Release(loadContext, static key => new[] { key.Decorator });
#endif

    /// <inheritdoc/>
    public override string ToString()
    {
        return string.Format(
            CultureInfo.CurrentCulture,
            OpenGenericDecoratorRegistrationSourceResources.OpenGenericDecoratorRegistrationSourceImplFromTo,
            _activatorData.ImplementationType.FullName,
            ((Service)_activatorData.FromService).Description,
            string.Join(", ", _registrationData.Services.Select(s => s.Description).ToArray()));
    }

    private static Parameter[] AddDecoratedComponentParameter(Service service, Type decoratedParameterType, ServiceRegistration decoratedComponent, IList<Parameter> configuredParameters)
    {
        var parameter = new ResolvedParameter(
            (pi, c) => pi.ParameterType == decoratedParameterType,
            (pi, c) => c.ResolveComponent(new ResolveRequest(service, decoratedComponent, Enumerable.Empty<Parameter>())));

        var resultArray = new Parameter[configuredParameters.Count + 1];
        resultArray[0] = parameter;
        for (var i = 0; i < configuredParameters.Count; i++)
        {
            resultArray[i + 1] = configuredParameters[i];
        }

        return resultArray;
    }

    private Type? DecoratedTypeIn(Service[] services)
    {
        var openDecoratedType = _activatorData.FromService.ServiceType;
        foreach (var service in services)
        {
            if (service is IServiceWithType { ServiceType: { IsGenericType: true } closed } && closed.GetGenericTypeDefinition() == openDecoratedType)
            {
                return closed;
            }
        }

        return null;
    }
}
