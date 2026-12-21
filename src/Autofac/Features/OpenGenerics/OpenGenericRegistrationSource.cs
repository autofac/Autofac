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
/// Generates activators for open generic types.
/// </summary>
internal sealed class OpenGenericRegistrationSource : IRegistrationSource
#if NETCOREAPP1_0_OR_GREATER
    , IReleaseCollectibleRegistrations
#endif
{
    private readonly RegistrationData _registrationData;
    private readonly Service[] _services;
    private readonly IResolvePipelineBuilder _existingPipelineBuilder;
    private readonly ReflectionActivatorData _activatorData;

    /// <summary>
    /// Each service of a closed set is queried separately, and must get the same
    /// registration. Created when the first set of more than one service is made.
    /// </summary>
    private RegistryScopedRegistrations<(Type Implementation, ServiceSet Services)>? _shared;

    /// <summary>
    /// The same sharing as <see cref="_shared"/>, for closed types from a collectible assembly.
    /// Cleared when the load-context scope that needed them ends.
    /// </summary>
    private CollectibleSharedRegistrations<(Type Implementation, ServiceSet Services)>? _collectibleShared;

    /// <summary>
    /// Initializes a new instance of the <see cref="OpenGenericRegistrationSource"/> class.
    /// </summary>
    /// <param name="registrationData">The registration data for the open generic.</param>
    /// <param name="existingPipelineBuilder">The pipeline for the existing open generic registration.</param>
    /// <param name="activatorData">The activator data.</param>
    public OpenGenericRegistrationSource(
        RegistrationData registrationData,
        IResolvePipelineBuilder existingPipelineBuilder,
        ReflectionActivatorData activatorData)
    {
        if (registrationData == null)
        {
            throw new ArgumentNullException(nameof(registrationData));
        }

        if (activatorData == null)
        {
            throw new ArgumentNullException(nameof(activatorData));
        }

        var services = registrationData.Services.ToArray();
        OpenGenericServiceBinder.EnforceBindable(activatorData.ImplementationType, services);

        _registrationData = registrationData;
        _services = services;
        _existingPipelineBuilder = existingPipelineBuilder;
        _activatorData = activatorData;
    }

    /// <inheritdoc/>
    public bool IsAdapterForIndividualComponents => false;

    /// <inheritdoc/>
    [UnconditionalSuppressMessage(
        "AOT",
        "IL3050:RequiresDynamicCode",
        Justification = "This registration source is only ever added to the container by the [RequiresDynamicCode] RegisterGeneric API, so the dynamic-code requirement has already been surfaced to the caller at registration time. The resolve-time binding here cannot be reached without that opt-in.")]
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

        if (service is not IServiceWithType swt ||
            !OpenGenericServiceBinder.TryBindOpenGenericTypedService(swt, _services, _activatorData.ImplementationType, out var constructedImplementationType, out var services))
        {
            return Array.Empty<IComponentRegistration>();
        }

        // Pass the pipeline builder from the original registration to the 'CreateRegistration'.
        // So the original registration will contain all of the pipeline stages originally added, plus anything we want to add.
        IComponentRegistration Create() => RegistrationBuilder.CreateRegistration(
            Guid.NewGuid(),
            _registrationData,
            new ReflectionActivator(constructedImplementationType, _activatorData.ConstructorFinder, _activatorData.ConstructorSelector, _activatorData.ConfiguredParameters, _activatorData.ConfiguredProperties),
            _existingPipelineBuilder,
            services);

        if (services.Length == 1)
        {
            return new[] { Create() };
        }

        var key = (constructedImplementationType, new ServiceSet(services));
        if (CollectibleService.TypeInvolvesCollectibleTypes(constructedImplementationType))
        {
            var collectibleShared = Volatile.Read(ref _collectibleShared) ?? Interlocked.CompareExchange(ref _collectibleShared, new(), null) ?? _collectibleShared;
            return new[] { collectibleShared.GetOrAdd(registrationAccessor, key, _ => Create()) };
        }

        var shared = Volatile.Read(ref _shared) ?? Interlocked.CompareExchange(ref _shared, new(), null) ?? _shared;
        return new[] { shared.GetOrAdd(registrationAccessor, key, _ => Create()) };
    }

#if NETCOREAPP1_0_OR_GREATER
    /// <inheritdoc/>
    public void ReleaseCollectibleRegistrations(System.Runtime.Loader.AssemblyLoadContext loadContext)
        => _collectibleShared?.Release(loadContext, static key => new[] { key.Implementation });
#endif

    /// <inheritdoc/>
    public override string ToString()
    {
        return string.Format(
            CultureInfo.CurrentCulture,
            OpenGenericRegistrationSourceResources.OpenGenericRegistrationSourceDescription,
            _activatorData.ImplementationType.FullName,
            string.Join(", ", _registrationData.Services.Select(s => s.Description).ToArray()));
    }
}
