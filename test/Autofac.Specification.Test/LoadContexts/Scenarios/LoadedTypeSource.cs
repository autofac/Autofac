// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Registration;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// Provides <see cref="Type"/> as <see cref="object"/>, as a per-scope source that finds plugin types
/// might.
/// </summary>
internal sealed class LoadedTypeSource : IRegistrationSource, IPerScopeRegistrationSource
{
    public Type? Type
    {
        get; set;
    }

    public bool IsAdapterForIndividualComponents => false;

    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        if (Type is null || service is not TypedService { ServiceType: var type } || type != typeof(object))
        {
            return Array.Empty<IComponentRegistration>();
        }

        return new[] { RegistrationBuilder.ForType(Type).As<object>().CreateRegistration() };
    }
}
