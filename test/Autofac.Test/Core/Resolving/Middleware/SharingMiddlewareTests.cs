// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Test.Core.Resolving.Middleware;

public class SharingMiddlewareTests
{
    // Used by one test only, so no other test has already compiled its constructor.
    private class SharedComponent
    {
    }

    // Issue #1558: compiling under the scope's lock would make first resolves of other shared components wait.
    [Fact]
    public void Execute_ConstructorNotCompiled()
    {
        // Held so the weakly held shared set can't be collected and replaced between lookups.
        var cacheSet = ReflectionCacheSet.Shared;
        var ci = typeof(SharedComponent).GetConstructors().Single();
        Func<object?[], object>? invokerUnderLock = null;
        var builder = new ContainerBuilder();
        builder.RegisterType<SharedComponent>()
            .OnPreparing(_ => invokerUnderLock = cacheSet.Internal.ConstructorBinderFactory[ci])
            .SingleInstance();
        using var container = builder.Build();

        container.Resolve<SharedComponent>();

        Assert.NotNull(invokerUnderLock);
        Assert.Same(cacheSet.Internal.ConstructorBinderFactory[ci], invokerUnderLock);
    }
}
