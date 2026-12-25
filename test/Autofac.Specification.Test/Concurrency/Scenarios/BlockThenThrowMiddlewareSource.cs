// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Registration;
using Autofac.Core.Resolving.Pipeline;

namespace Autofac.Specification.Test.Concurrency.Scenarios;

/// <summary>
/// Waits to be released the first time it is asked for one service's middleware, then, if told to,
/// looks the service up, and throws. After that it adds middleware that counts the resolves it runs in.
/// </summary>
internal sealed class BlockThenThrowMiddlewareSource : IServiceMiddlewareSource, IDisposable
{
    private readonly Type _serviceType;
    private readonly bool _looksUpTheService;
    private int _calls;
    private int _runs;

    public BlockThenThrowMiddlewareSource(Type serviceType, bool looksUpTheService)
    {
        _serviceType = serviceType;
        _looksUpTheService = looksUpTheService;
    }

    public ManualResetEventSlim Entered { get; } = new();

    public ManualResetEventSlim Release { get; } = new();

    public int Runs => Volatile.Read(ref _runs);

    public void ProvideMiddleware(Service service, IComponentRegistryServices availableServices, IResolvePipelineBuilder pipelineBuilder)
    {
        if (service is not TypedService { ServiceType: var type } || type != _serviceType)
        {
            return;
        }

        if (Interlocked.Increment(ref _calls) == 1)
        {
            Entered.Set();
            Release.Wait(TimeSpan.FromSeconds(30));
            if (_looksUpTheService && availableServices.IsRegistered(service))
            {
                throw new InvalidOperationException("The service isn't registered in the container.");
            }

            throw new InvalidOperationException();
        }

        pipelineBuilder.Use(PipelinePhase.ResolveRequestStart, (context, next) =>
        {
            Interlocked.Increment(ref _runs);
            next(context);
        });
    }

    public void Dispose()
    {
        Entered.Dispose();
        Release.Dispose();
    }
}
