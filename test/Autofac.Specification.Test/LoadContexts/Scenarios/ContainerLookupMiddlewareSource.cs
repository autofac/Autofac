// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Registration;
using Autofac.Core.Resolving.Pipeline;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// Looks the service up in a container it was given, then adds middleware that counts the resolves it
/// runs in.
/// </summary>
internal sealed class ContainerLookupMiddlewareSource : IServiceMiddlewareSource
{
    private readonly Type _serviceType;
    private int _runs;

    public ContainerLookupMiddlewareSource(Type serviceType) => _serviceType = serviceType;

    public IComponentContext? Container
    {
        get; set;
    }

    public int Runs => Volatile.Read(ref _runs);

    public void ProvideMiddleware(Service service, IComponentRegistryServices availableServices, IResolvePipelineBuilder pipelineBuilder)
    {
        if (service is not TypedService { ServiceType: var type } || type != _serviceType)
        {
            return;
        }

        Container?.ComponentRegistry.IsRegistered(service);
        pipelineBuilder.Use(PipelinePhase.ResolveRequestStart, (context, next) =>
        {
            Interlocked.Increment(ref _runs);
            next(context);
        });
    }
}
