// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Core.Registration;

/// <summary>
/// Indicates that a registration source operates per-scope, and should not provide
/// registrations for requests from child scopes.
/// </summary>
/// <remarks>
/// A load-context scope no longer treats these sources differently from any other child scope.
/// For a service that involves a collectible load context, it runs the sources above itself, so
/// a source that finds types in that context doesn't need this marker.
/// </remarks>
[SuppressMessage("Design", "CA1040:Avoid empty interfaces", Justification = "Need a marker interface of per-scope registration sources")]
public interface IPerScopeRegistrationSource
{
}
