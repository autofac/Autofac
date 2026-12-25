// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// Provides a <see cref="Pipeline"/> built from how many <see cref="IWidget"/> registrations it finds.
/// </summary>
internal sealed class PipelineSource : IRegistrationSource
{
    public bool IsAdapterForIndividualComponents => false;

    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        if (service is not TypedService { ServiceType: var type } || type != typeof(Pipeline))
        {
            return Array.Empty<IComponentRegistration>();
        }

        var widgets = registrationAccessor(new TypedService(typeof(IWidget))).Count();
        return new[] { RegistrationBuilder.ForDelegate((c, p) => new Pipeline(widgets)).CreateRegistration() };
    }
}
