// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Registration;
using Autofac.Core.Resolving.Pipeline;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// Adds middleware that counts the resolves it runs in, the first time it is asked about a service.
/// </summary>
internal sealed class AddOnceMiddlewareSource : IServiceMiddlewareSource
{
    private readonly Type _serviceType;
    private int _calls;
    private int _runs;

    public AddOnceMiddlewareSource(Type serviceType) => _serviceType = serviceType;

    public int Calls => Volatile.Read(ref _calls);

    public int Runs => Volatile.Read(ref _runs);

    public void ProvideMiddleware(Service service, IComponentRegistryServices availableServices, IResolvePipelineBuilder pipelineBuilder)
    {
        if (service is not TypedService { ServiceType: var type } || type != _serviceType || Interlocked.Increment(ref _calls) != 1)
        {
            return;
        }

        pipelineBuilder.Use(PipelinePhase.ResolveRequestStart, (context, next) =>
        {
            Interlocked.Increment(ref _runs);
            next(context);
        });
    }
}
