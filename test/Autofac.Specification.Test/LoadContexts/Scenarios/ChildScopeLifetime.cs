// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// A custom lifetime that shares an instance in a child of the scope it is first asked from, which is
/// not an ancestor of that scope. The child registers a <see cref="Marker"/>.
/// </summary>
internal sealed class ChildScopeLifetime : IComponentLifetime, IDisposable
{
    private ILifetimeScope? _scope;

    public ISharingLifetimeScope FindScope(ISharingLifetimeScope mostNestedVisibleScope)
    {
        _scope ??= mostNestedVisibleScope.BeginLifetimeScope(b => b.RegisterType<Marker>());
        return (ISharingLifetimeScope)_scope;
    }

    public void Dispose() => _scope?.Dispose();
}
