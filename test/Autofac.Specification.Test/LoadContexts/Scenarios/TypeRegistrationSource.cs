// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// Provides a registration of the type it is given, for that type.
/// </summary>
internal sealed class TypeRegistrationSource : IRegistrationSource
{
    private readonly Type _type;

    public TypeRegistrationSource(Type type) => _type = type;

    public bool IsAdapterForIndividualComponents => false;

    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        if (service is not TypedService { ServiceType: var type } || type != _type)
        {
            return Array.Empty<IComponentRegistration>();
        }

        return new[] { RegistrationBuilder.ForType(_type).CreateRegistration() };
    }
}
