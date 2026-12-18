// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Registration;
using Autofac.Core.Resolving.Pipeline;

namespace Autofac.Specification.Test.Pipelines;

public class PipelineTests
{
    [Fact]
    public void MiddlewareSourceLookingUpItsServiceAddsLaterMiddlewareOnce()
    {
        // Issue #1500: the lookup provides the rest of the service's middleware, so it isn't provided
        // again when the source returns.
        var marker = new CountingMiddleware();
        var builder = new ContainerBuilder();
        builder.RegisterType<object>();
        builder.ComponentRegistryBuilder.AddServiceMiddlewareSource(new LookUpMiddlewareSource(throwAfterLookup: false));
        builder.ComponentRegistryBuilder.AddServiceMiddlewareSource(new FixedMiddlewareSource(marker));
        using var container = builder.Build();

        container.Resolve<object>();

        Assert.Equal(1, marker.Calls);
        Assert.Single(container.ComponentRegistry.ServiceMiddlewareFor(new TypedService(typeof(object))), m => ReferenceEquals(m, marker));
    }

    [Fact]
    public void MiddlewareSourceThatThrowsAfterLookingUpItsServiceKeepsLaterMiddleware()
    {
        // Issue #1500: the lookup provides the rest of the service's middleware, which must be kept
        // when the source that made it throws, so a child scope inherits it too.
        var marker = new CountingMiddleware();
        var builder = new ContainerBuilder();
        builder.RegisterType<object>();
        builder.ComponentRegistryBuilder.AddServiceMiddlewareSource(new LookUpMiddlewareSource(throwAfterLookup: true));
        builder.ComponentRegistryBuilder.AddServiceMiddlewareSource(new FixedMiddlewareSource(marker));
        using var container = builder.Build();

        Assert.Throws<InvalidOperationException>(() => container.IsRegistered<object>());
        container.Resolve<object>();
        using var child = container.BeginLifetimeScope(b => b.RegisterType<string>());
        child.Resolve<object>();

        Assert.Equal(2, marker.Calls);
        Assert.Single(child.ComponentRegistry.ServiceMiddlewareFor(new TypedService(typeof(object))), m => ReferenceEquals(m, marker));
    }

    [Fact]
    public void MiddlewareSourceThatThrowsAfterLookingUpItsServiceLeavesOutWhatItAddedAfterwards()
    {
        // Issue #1500: the lookup builds the service pipeline, so middleware the source adds after it
        // isn't run by the container, and a child scope mustn't run it either.
        var late = new CountingMiddleware();
        var builder = new ContainerBuilder();
        builder.RegisterType<object>();
        builder.ComponentRegistryBuilder.AddServiceMiddlewareSource(new LookUpMiddlewareSource(throwAfterLookup: true, addAfterLookup: late));
        using var container = builder.Build();

        Assert.Throws<InvalidOperationException>(() => container.IsRegistered<object>());
        container.Resolve<object>();
        using var child = container.BeginLifetimeScope(b => b.RegisterType<string>());
        child.Resolve<object>();

        Assert.Equal(0, late.Calls);
        Assert.DoesNotContain(late, child.ComponentRegistry.ServiceMiddlewareFor(new TypedService(typeof(object))));
    }

    [Fact]
    public void SharedComponentWhosePipelineSetsNoInstanceThrows()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<object>().SingleInstance();

        // Runs after sharing but skips the registration pipeline, so no instance is ever set.
        builder.RegisterServiceMiddleware<object>(PipelinePhase.ServicePipelineEnd, (context, next) => { });
        var container = builder.Build();

        var ex = Assert.Throws<DependencyResolutionException>(() => container.Resolve<object>());

        var inner = Assert.IsType<InvalidOperationException>(ex.GetBaseException());
        Assert.Equal("Instance null after pipeline invoke.", inner.Message);
    }

    private sealed class CountingMiddleware : IResolveMiddleware
    {
        public int Calls
        {
            get; private set;
        }

        public PipelinePhase Phase => PipelinePhase.ResolveRequestStart;

        public void Execute(ResolveRequestContext context, Action<ResolveRequestContext> next)
        {
            Calls++;
            next(context);
        }
    }

    private sealed class FixedMiddlewareSource : IServiceMiddlewareSource
    {
        private readonly IResolveMiddleware _middleware;

        public FixedMiddlewareSource(IResolveMiddleware middleware) => _middleware = middleware;

        public void ProvideMiddleware(Service service, IComponentRegistryServices availableServices, IResolvePipelineBuilder pipelineBuilder)
        {
            if (service is TypedService { ServiceType: var type } && type == typeof(object))
            {
                pipelineBuilder.Use(_middleware);
            }
        }
    }

    /// <summary>
    /// The first time it is asked for <see cref="object"/>, looks it up, then optionally adds
    /// middleware and throws.
    /// </summary>
    private sealed class LookUpMiddlewareSource : IServiceMiddlewareSource
    {
        private readonly bool _throwAfterLookup;

        private readonly IResolveMiddleware? _addAfterLookup;

        private int _queries;

        public LookUpMiddlewareSource(bool throwAfterLookup, IResolveMiddleware? addAfterLookup = null)
        {
            _throwAfterLookup = throwAfterLookup;
            _addAfterLookup = addAfterLookup;
        }

        public void ProvideMiddleware(Service service, IComponentRegistryServices availableServices, IResolvePipelineBuilder pipelineBuilder)
        {
            if (service is TypedService { ServiceType: var type } && type == typeof(object) && ++_queries == 1)
            {
                _ = availableServices.IsRegistered(service);
                if (_addAfterLookup is not null)
                {
                    pipelineBuilder.Use(_addAfterLookup);
                }

                if (_throwAfterLookup)
                {
                    throw new InvalidOperationException();
                }
            }
        }
    }
}
