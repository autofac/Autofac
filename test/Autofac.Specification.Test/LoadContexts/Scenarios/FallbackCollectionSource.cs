// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// Provides an empty <see cref="IEnumerable{T}"/> of <see cref="object"/> only if looking it up finds
/// nothing else.
/// </summary>
internal sealed class FallbackCollectionSource : IRegistrationSource
{
    public bool IsAdapterForIndividualComponents => false;

    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        if (service is not TypedService { ServiceType: var type } || type != typeof(IEnumerable<object>) || registrationAccessor(service).Any())
        {
            return Array.Empty<IComponentRegistration>();
        }

        return new[] { RegistrationBuilder.ForDelegate<IEnumerable<object>>((c, p) => Array.Empty<object>()).CreateRegistration() };
    }
}
