// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NET5_0_OR_GREATER
using Autofac.Core;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// Throws when queried for a service whose type arguments come from a collectible assembly.
/// </summary>
internal sealed class ThrowForLoadedTypeSource : IRegistrationSource
{
    public bool IsAdapterForIndividualComponents => false;

    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        if (service is IServiceWithType { ServiceType: var type } && type.GetGenericArguments().Any(argument => argument.Assembly.IsCollectible))
        {
            throw new InvalidOperationException();
        }

        return Array.Empty<IComponentRegistration>();
    }
}

#endif
