// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Registration;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// A per-scope source that provides an object for one service while told to, as one that finds a load
/// context's types when it is asked would.
/// </summary>
public sealed class SwitchablePerScopeSource : IRegistrationSource, IPerScopeRegistrationSource
{
    private readonly Type _serviceType;

    public SwitchablePerScopeSource(Type serviceType) => _serviceType = serviceType;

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
