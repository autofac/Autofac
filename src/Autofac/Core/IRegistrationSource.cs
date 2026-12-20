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
    /// A source is queried for each service, and what it returns is added only for <paramref name="service"/>.
    /// A component that also exposes other services is not added for them: each of those services queries the
    /// source itself. Components that do not expose <paramref name="service"/> are ignored.
    /// </para>
    /// <para>
    /// A component shared by several services, such as a single instance, must be returned as the same
    /// registration for each of them. A source that creates a new registration on every call gives each
    /// service its own component.
    /// </para>
    /// <para>
    /// Keep such a registration for the registry that asked for it, because one source can serve several
    /// containers and child scopes, and a registration can't be added to more than one. Each registry
    /// passes its own <paramref name="registrationAccessor"/>, and a new one for each lookup made before
    /// it is complete, so keying what is kept weakly on that instance, for example with
    /// <see cref="System.Runtime.CompilerServices.ConditionalWeakTable{TKey, TValue}"/>, keeps registries
    /// apart and lets each release its registrations with it.
    /// </para>
    /// <para>
    /// Registrations are added as they are returned. A source can be stopped partway by a
    /// <see cref="DependencyResolutionException"/> that breaks a deadlock, when it looks up other
    /// services, or when a <c>Registered</c> or <c>PipelineBuilding</c> handler for one of its
    /// registrations resolves, while another thread is resolving. It is then queried again, and the
    /// registrations it had already returned are skipped by position. A load-context scope's lookup
    /// of its parent's registrations does the same after any exception, even one another source
    /// caught while looking up the same service. A source that returns more than one must return the
    /// same ones, in the same order, each time.
    /// </para>
    /// </remarks>
    IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor);
}
