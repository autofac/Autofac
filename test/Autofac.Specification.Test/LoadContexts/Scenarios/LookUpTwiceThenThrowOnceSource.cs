// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Globalization;
using Autofac.Core;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// The first time it is queried for one service type, looks it up twice and throws.
/// </summary>
internal sealed class LookUpTwiceThenThrowOnceSource : IRegistrationSource
{
    private readonly Type _serviceType;
    private int _queries;

    public LookUpTwiceThenThrowOnceSource(Type serviceType) => _serviceType = serviceType;

    public bool IsAdapterForIndividualComponents => false;

    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        if (service is TypedService { ServiceType: var type } && type == _serviceType && Interlocked.Increment(ref _queries) == 1)
        {
            var found = registrationAccessor(service).Count() + registrationAccessor(service).Count();
            throw new InvalidOperationException(found.ToString(CultureInfo.InvariantCulture));
        }

        return Array.Empty<IComponentRegistration>();
    }
}
