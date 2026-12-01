// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NET5_0_OR_GREATER
using System.Reflection;
using System.Runtime.Loader;
using Autofac.Core;
using Autofac.Features.ResolveAnything;

namespace Autofac.Specification.Test;

public class LifetimeScopeTests
{
    [Fact]
    public void CannotUseDefaultLoadContextForNewLifetimeScope()
    {
        var container = new ContainerBuilder().Build();

        Assert.Throws<InvalidOperationException>(() => container.BeginLoadContextLifetimeScope(AssemblyLoadContext.Default, _ => { }));
    }
}

#endif
