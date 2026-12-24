// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Lifetime;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// A matching-scope lifetime that shares an instance within the scope it is resolved from.
/// </summary>
internal sealed class OwnScopeLifetime : MatchingScopeLifetime, IComponentLifetime
{
    ISharingLifetimeScope IComponentLifetime.FindScope(ISharingLifetimeScope mostNestedVisibleScope) => mostNestedVisibleScope;
}
