// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core.Lifetime;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// A matching-scope lifetime for the <c>"host"</c> tag that inherits how it finds the scope.
/// </summary>
internal sealed class HostSubclassLifetime : MatchingScopeLifetime
{
    public HostSubclassLifetime()
        : base("host")
    {
    }
}
