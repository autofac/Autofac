// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Specification.Test.Util;

namespace Autofac.Specification.Test.LifetimeScopes;

public class LifetimeScopeTestsFromSingleInstanceTests
{
    [Fact]
    public void SingletonsCanBeRegisteredInNestedScope()
    {
        var rootScope = new ContainerBuilder().Build();
        var nestedScope = rootScope.BeginLifetimeScope(cb => cb.RegisterType<DisposeTracker>().SingleInstance());

        var dt = nestedScope.Resolve<DisposeTracker>();
        var dt1 = nestedScope.Resolve<DisposeTracker>();
        Assert.Same(dt, dt1);
    }
}
