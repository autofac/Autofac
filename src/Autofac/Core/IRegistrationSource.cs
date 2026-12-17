// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Core;

/// <summary>
/// Allows registrations to be made on-the-fly when unregistered
/// services are requested (lazy registrations.)
/// </summary>
public interface IRegistrationSource
{
    /// <summary>
    /// Gets a value indicating whether the registrations provided by this source are 1:1 adapters on top
    /// of other components (e.g., Meta, Func, or Owned).
    /// </summary>
    bool IsAdapterForIndividualComponents
    {
        get;
    }

    /// <summary>
    /// Retrieve registrations for an unregistered service, to be used
    /// by the container.
    /// </summary>
    /// <param name="service">The service that was requested.</param>
    /// <param name="registrationAccessor">A function that will return existing registrations for a service.</param>
    /// <returns>Registrations providing the service.</returns>
    /// <remarks>
    /// <para>
    /// A source is queried once for each service, and what it returns is added only for <paramref name="service"/>.
    /// A component that also exposes other services is not added for them: each of those services queries the
    /// source itself. Components that do not expose <paramref name="service"/> are ignored.
    /// </para>
    /// <para>
    /// A component shared by several services, such as a single instance, must be returned as the same
    /// registration for each of them. A source that creates a new registration on every call gives each
    /// service its own component.
    /// </para>
    /// </remarks>
    IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor);
}
