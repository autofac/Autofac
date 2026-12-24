// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Registration;
using Autofac.Core.Resolving.Pipeline;

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

/// <summary>
/// Throws the first time it is asked about a service.
/// </summary>
internal sealed class ThrowOnceMiddlewareSource : IServiceMiddlewareSource
{
    private readonly Type _serviceType;
    private int _calls;

    public ThrowOnceMiddlewareSource(Type serviceType) => _serviceType = serviceType;

    public void ProvideMiddleware(Service service, IComponentRegistryServices availableServices, IResolvePipelineBuilder pipelineBuilder)
    {
        if (service is TypedService { ServiceType: var type } && type == _serviceType && Interlocked.Increment(ref _calls) == 1)
        {
            throw new InvalidOperationException();
        }
    }
}
