// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Core.Registration;

/// <summary>
/// Marks a per-scope source whose registrations for a service depend only on that service, the
/// registrations already there, and how the source was configured, so a registry can ask it during a
/// scope-isolated lookup without keeping anything from that scope.
/// </summary>
[SuppressMessage("Design", "CA1040:Avoid empty interfaces", Justification = "Marks the per-scope sources a registry may ask during a scope-isolated lookup.")]
internal interface IServiceTypeRegistrationSource : IPerScopeRegistrationSource
{
}
