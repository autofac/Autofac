// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Registration;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// Stands in for an application's per-scope source that finds plugin types when it is asked, such as one
/// that searches the loaded assemblies.
/// </summary>
/// <remarks>
/// It provides one component for the service it was given, and only while <see cref="Provides"/> is
/// set, so a test can turn it off to see what the container kept from an earlier lookup.
/// </remarks>
public sealed class SwitchablePerScopeSource : IRegistrationSource, IPerScopeRegistrationSource
{
    private readonly Type _serviceType;

    public SwitchablePerScopeSource(Type serviceType) => _serviceType = serviceType;

    /// <summary>
    /// Gets or sets a value indicating whether the source provides its component.
    /// </summary>
    public bool Provides
    {
        get; set;
    }

    public bool IsAdapterForIndividualComponents => false;

    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        if (!Provides || service is not TypedService { ServiceType: var type } || type != _serviceType)
        {
            return Array.Empty<IComponentRegistration>();
        }

        return new[] { RegistrationBuilder.ForDelegate((c, p) => new object()).As(service).CreateRegistration() };
    }
}
