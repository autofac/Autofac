// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// Provides a fallback <see cref="IWidget"/> only if looking it up finds nothing else.
/// </summary>
internal sealed class FallbackWidgetSource : IRegistrationSource
{
    public bool IsAdapterForIndividualComponents => false;

    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        if (service is not TypedService { ServiceType: var type } || type != typeof(IWidget) || registrationAccessor(service).Any())
        {
            return Array.Empty<IComponentRegistration>();
        }

        return new[] { RegistrationBuilder.ForDelegate<IWidget>((c, p) => new Widget("fallback")).CreateRegistration() };
    }
}
