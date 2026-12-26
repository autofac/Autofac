// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Specification.Test.Startup.Scenarios;

/// <summary>
/// Begins a child scope with a registration of its own while it starts.
/// </summary>
public sealed class BeginsChildScope : IStartable
{
    private readonly ILifetimeScope _scope;

    public BeginsChildScope(ILifetimeScope scope)
    {
        _scope = scope;
    }

    public void Start()
    {
        using var child = _scope.BeginLifetimeScope("child", b => b.RegisterType<object>());
    }
}
