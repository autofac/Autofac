// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Core.Registration;

/// <summary>
/// Marks a per-scope source that a registry asks even during a load-context scope's lookup, once the
/// registry already provides the service.
/// </summary>
/// <remarks>
/// <para>
/// A load-context scope's lookup in its parent skips the parent's per-scope sources, because the scope
/// runs its own copies and the parent must not keep any of the scope's types. Once the parent has
/// registrations, a composite, or middleware for the service, though, that lookup completes the
/// parent's record of it, and a source skipped then is never asked about the service again. The
/// parent asks these sources during that lookup so it doesn't lose what they provide, such as the
/// service's implicit collection. The load-context scope doesn't import what they return.
/// </para>
/// <para>
/// Implement this only when what the source returns for a service depends on nothing but that service,
/// the registrations the registry already has, and how the source was configured. A source that finds
/// types anywhere else, such as in loaded assemblies, could make the parent keep the scope's types.
/// </para>
/// </remarks>
[SuppressMessage("Design", "CA1040:Avoid empty interfaces", Justification = "Marks the per-scope sources a registry may ask during a load-context scope's lookup.")]
internal interface ILoadContextSafeRegistrationSource : IPerScopeRegistrationSource
{
}
