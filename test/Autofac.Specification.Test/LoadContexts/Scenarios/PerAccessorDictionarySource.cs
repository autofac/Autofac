// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Collections.Concurrent;
using Autofac.Builder;
using Autofac.Core;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// Provides a single-instance <see cref="Repo{T}"/> and keeps one registration for each registry accessor
/// it is asked through, in a dictionary that compares the accessors as delegates.
/// </summary>
internal sealed class PerAccessorDictionarySource : IRegistrationSource
{
    private readonly ConcurrentDictionary<Func<Service, IEnumerable<ServiceRegistration>>, IComponentRegistration> _registrations = new();

    public bool IsAdapterForIndividualComponents => false;

    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        if (service is not TypedService { ServiceType: { IsGenericType: true } type } || type.GetGenericTypeDefinition() != typeof(Repo<>))
        {
            return Array.Empty<IComponentRegistration>();
        }

        return new[] { _registrations.GetOrAdd(registrationAccessor, _ => RegistrationBuilder.ForType(type).SingleInstance().CreateRegistration()) };
    }
}
