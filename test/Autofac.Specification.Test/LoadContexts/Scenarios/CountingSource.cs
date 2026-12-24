// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// Counts how many times it is queried for one service type, and provides nothing.
/// </summary>
internal sealed class CountingSource : IRegistrationSource
{
    private readonly Type _serviceType;

    public CountingSource(Type serviceType) => _serviceType = serviceType;

    public int Queries
    {
        get; private set;
    }

    public bool IsAdapterForIndividualComponents => false;

    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        if (service is TypedService { ServiceType: var type } && type == _serviceType)
        {
            Queries++;
        }

        return Array.Empty<IComponentRegistration>();
    }
}
