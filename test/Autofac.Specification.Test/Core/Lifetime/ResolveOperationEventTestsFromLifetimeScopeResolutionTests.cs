// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Specification.Test.Core.Lifetime;

public class ResolveOperationEventTestsFromLifetimeScopeResolutionTests
{
    private interface ITest
    {
    }

    private class Test : ITest
    {
    }

    [Fact]
    public void ResolveEventsAreRaisedForCachedSharedInstances()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<Test>().As<ITest>().SingleInstance();
        using var container = builder.Build();
        var singleton = container.Resolve<ITest>();
        using var scope = container.BeginLifetimeScope();

        var requestedServices = new List<Service>();
        scope.ResolveOperationBeginning += (sender, args) =>
            args.ResolveOperation.ResolveRequestBeginning += (operation, requestArgs) => requestedServices.Add(requestArgs.RequestContext.Service);

        Assert.Same(singleton, scope.Resolve<ITest>());
        Assert.Equal(new TypedService(typeof(ITest)), Assert.Single(requestedServices));
    }
}
