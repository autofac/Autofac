// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// A custom lifetime that shares an instance in the root scope, in place of a built-in one.
/// </summary>
internal sealed class RootFindingLifetime : IComponentLifetime
{
    public ISharingLifetimeScope FindScope(ISharingLifetimeScope mostNestedVisibleScope) => mostNestedVisibleScope.RootLifetimeScope;
}
