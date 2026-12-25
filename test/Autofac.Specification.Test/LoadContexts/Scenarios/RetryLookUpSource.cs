// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// Looks up <see cref="IEnumerable{T}"/> of <see cref="object"/> when queried for it, and again if that
/// throws, and provides nothing.
/// </summary>
internal sealed class RetryLookUpSource : IRegistrationSource
{
    public bool IsAdapterForIndividualComponents => false;

    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        if (service is TypedService { ServiceType: var type } && type == typeof(IEnumerable<object>))
        {
            try
            {
                _ = registrationAccessor(service).Any();
            }
            catch (InvalidOperationException)
            {
                _ = registrationAccessor(service).Any();
            }
        }

        return Array.Empty<IComponentRegistration>();
    }
}
