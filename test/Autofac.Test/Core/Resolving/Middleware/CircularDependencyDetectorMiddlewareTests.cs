// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core.Resolving.Middleware;
using Autofac.Core.Resolving.Pipeline;

namespace Autofac.Test.Core.Resolving;

public class CircularDependencyDetectorMiddlewareTests
{
    [Fact]
    public void Execute_OperationNotDependencyTracking()
    {
        var resolveRequestContextMock = Substitute.For<ResolveRequestContext>();
        var middleware =
            new CircularDependencyDetectorMiddleware(CircularDependencyDetectorMiddleware.DefaultMaxResolveDepth);

        middleware.Execute(resolveRequestContextMock, context => { });

        resolveRequestContextMock.Received();
    }
}
