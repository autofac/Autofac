// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// Provides a <see cref="List{T}"/> only if looking up its element type finds it.
/// </summary>
internal sealed class LookUpElementSource : IRegistrationSource
{
    public bool IsAdapterForIndividualComponents => false;

    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        if (service is not TypedService { ServiceType: { IsGenericType: true } type } ||
            type.GetGenericTypeDefinition() != typeof(List<>) ||
            !registrationAccessor(new TypedService(type.GetGenericArguments()[0])).Any())
        {
            return Array.Empty<IComponentRegistration>();
        }

        return new[] { RegistrationBuilder.ForDelegate((c, p) => new object()).As(service).CreateRegistration() };
    }
}
