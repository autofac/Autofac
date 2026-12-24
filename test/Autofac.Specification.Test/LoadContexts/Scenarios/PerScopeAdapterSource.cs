// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Registration;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// Stands in for an application's adapter that is also a per-scope source, and provides nothing.
/// </summary>
internal sealed class PerScopeAdapterSource : IRegistrationSource, IPerScopeRegistrationSource
{
    public bool IsAdapterForIndividualComponents => true;

    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        => Array.Empty<IComponentRegistration>();
}
