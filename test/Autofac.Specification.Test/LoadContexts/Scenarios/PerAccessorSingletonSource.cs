// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Runtime.CompilerServices;
using Autofac.Builder;
using Autofac.Core;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// Provides a single-instance <see cref="Repo{T}"/> and keeps one registration for each registry accessor
/// it is asked through, as the built-in open-generic and adapter sources do.
/// </summary>
internal sealed class PerAccessorSingletonSource : IRegistrationSource
{
    private readonly ConditionalWeakTable<Func<Service, IEnumerable<ServiceRegistration>>, IComponentRegistration> _registrations = new();

    public bool IsAdapterForIndividualComponents => false;

    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        if (service is not TypedService { ServiceType: { IsGenericType: true } type } || type.GetGenericTypeDefinition() != typeof(Repo<>))
        {
            return Array.Empty<IComponentRegistration>();
        }

        return new[] { _registrations.GetValue(registrationAccessor, _ => RegistrationBuilder.ForType(type).SingleInstance().CreateRegistration()) };
    }
}
