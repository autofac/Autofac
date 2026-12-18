// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Globalization;
using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Registration;

namespace Autofac.Features.LightweightAdapters;

/// <summary>
/// A registration source for registered adapters.
/// </summary>
internal sealed class LightweightAdapterRegistrationSource : IRegistrationSource
{
    private readonly RegistrationData _registrationData;
    private readonly LightweightAdapterActivatorData _activatorData;

    /// <summary>
    /// Issue #1500: each service of an adapter exposing several is queried separately, and must get
    /// the same registration for each adaptee.
    /// </summary>
    private readonly RegistryScopedRegistrations<ServiceRegistration>? _sharedAdapters;

    /// <summary>
    /// Initializes a new instance of the <see cref="LightweightAdapterRegistrationSource"/> class.
    /// </summary>
    /// <param name="registrationData">The registration data for the adapter.</param>
    /// <param name="activatorData">The activator data for the adapter.</param>
    public LightweightAdapterRegistrationSource(
        RegistrationData registrationData,
        LightweightAdapterActivatorData activatorData)
    {
        _registrationData = registrationData ?? throw new ArgumentNullException(nameof(registrationData));
        _activatorData = activatorData ?? throw new ArgumentNullException(nameof(activatorData));

        if (registrationData.Services.Contains(activatorData.FromService))
        {
            throw new ArgumentException(string.Format(CultureInfo.CurrentCulture, LightweightAdapterRegistrationSourceResources.FromAndToMustDiffer, activatorData.FromService));
        }

        if (registrationData.Services.Skip(1).Any())
        {
            _sharedAdapters = new RegistryScopedRegistrations<ServiceRegistration>();
        }
    }

    /// <inheritdoc/>
    public bool IsAdapterForIndividualComponents => true;

    /// <inheritdoc/>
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

        if (_registrationData.Services.Contains(service))
        {
            return registrationAccessor(_activatorData.FromService)
                .Select(r => _sharedAdapters is null ? CreateAdapter(r) : _sharedAdapters.GetOrAdd(registrationAccessor, r, CreateAdapter));
        }

        if (
            //// requested and adaptee are services with type
            //// not including decorators here
            //// and if this registration source contains requested service's type
            (service is IServiceWithType requestedServiceWithType && _activatorData.FromService is IServiceWithType adapteeServiceWithType) &&
            (requestedServiceWithType.ServiceType != adapteeServiceWithType.ServiceType) &&
            _registrationData.Services.OfType<IServiceWithType>().Any(s => s.ServiceType == requestedServiceWithType.ServiceType))
        {
            // we try to find registrations for the adaptee service but preserve info from the requested service e.g. keys
            var serviceToFind = requestedServiceWithType.ChangeType(adapteeServiceWithType.ServiceType);

            return registrationAccessor(serviceToFind)
                .Select(r =>
                {
                    var rb = RegistrationBuilder
                        .ForDelegate((c, p) => _activatorData.Adapter(
                            c, p, c.ResolveComponent(new ResolveRequest(serviceToFind, r, Enumerable.Empty<Parameter>()))))
                        .Targeting(r.Registration);

                    rb.RegistrationData.CopyFrom(_registrationData, true);

                    // we explicitly add requested service to the RegistrationData
                    rb.RegistrationData.AddService(service);

                    return rb.CreateRegistration();
                });
        }

        return Enumerable.Empty<IComponentRegistration>();
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return string.Format(
            CultureInfo.CurrentCulture,
            LightweightAdapterRegistrationSourceResources.AdapterFromToDescription,
            _activatorData.FromService.Description,
            string.Join(", ", _registrationData.Services.Select(s => s.Description).ToArray()));
    }

    private IComponentRegistration CreateAdapter(ServiceRegistration adaptee)
    {
        var rb = RegistrationBuilder
            .ForDelegate((c, p) => _activatorData.Adapter(
                c, Enumerable.Empty<Parameter>(), c.ResolveComponent(new ResolveRequest(_activatorData.FromService, adaptee, p))))
            .Targeting(adaptee.Registration)
            .InheritRegistrationOrderFrom(adaptee.Registration);

        rb.RegistrationData.CopyFrom(_registrationData, true);

        return rb.CreateRegistration();
    }
}
