// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Registration;
using Autofac.Core.Resolving.Pipeline;

namespace Autofac.Specification.Test.Pipelines;

public class PipelineTests
{
    [Fact]
    public void MiddlewareSourceLookingUpItsServiceAddsEachMiddlewareAndRegistrationOnce()
    {
        // Issue #1500: the lookup provides the rest of the service's middleware and queries its
        // registration sources, so none of that is done again when the source returns.
        var own = new CountingMiddleware();
        var later = new CountingMiddleware();
        var builder = new ContainerBuilder();
        builder.RegisterSource(new ObjectSource());
        builder.ComponentRegistryBuilder.AddServiceMiddlewareSource(new LookUpMiddlewareSource(throwAfterLookup: false, addBeforeLookup: own));
        builder.ComponentRegistryBuilder.AddServiceMiddlewareSource(new FixedMiddlewareSource(later));
        using var container = builder.Build();

        container.Resolve<object>();

        Assert.Equal(1, own.Calls);
        Assert.Equal(1, later.Calls);
        Assert.Single(container.ComponentRegistry.RegistrationsFor(new TypedService(typeof(object))));
    }

    [Fact]
    public void MiddlewareSourceLookingUpItsServiceIsAskedAgainWhenALaterSourceThrows()
    {
        // Issue #1500: the lookup asks the later sources, so when one of them throws, the source that
        // made the lookup has built nothing and must be asked again for what it adds afterward.
        var before = new CountingMiddleware();
        var after = new CountingMiddleware();
        var builder = new ContainerBuilder();
        builder.RegisterType<object>();
        builder.ComponentRegistryBuilder.AddServiceMiddlewareSource(new LookUpMiddlewareSource(throwAfterLookup: false, addBeforeLookup: before, addAfterLookup: after));
        builder.ComponentRegistryBuilder.AddServiceMiddlewareSource(new FixedMiddlewareSource(new CountingMiddleware()));
        builder.ComponentRegistryBuilder.AddServiceMiddlewareSource(new ThrowOnceMiddlewareSource(new CountingMiddleware()));
        using var container = builder.Build();

        Assert.Throws<InvalidOperationException>(() => container.IsRegistered<object>());
        container.Resolve<object>();

        var middleware = container.ComponentRegistry.ServiceMiddlewareFor(new TypedService(typeof(object)));
        Assert.Single(middleware, m => ReferenceEquals(m, before));
        Assert.Single(middleware, m => ReferenceEquals(m, after));
    }

    [Fact]
    public void MiddlewareSourceThatThrowsIsAskedAgainWithoutDoublingItsMiddleware()
    {
        // Issue #1500: what a middleware source added before it threw is removed, so asking it again
        // doesn't add it twice.
        var marker = new CountingMiddleware();
        var builder = new ContainerBuilder();
        builder.RegisterType<object>();
        builder.ComponentRegistryBuilder.AddServiceMiddlewareSource(new ThrowOnceMiddlewareSource(marker));
        using var container = builder.Build();

        Assert.Throws<InvalidOperationException>(() => container.IsRegistered<object>());
        container.Resolve<object>();

        Assert.Equal(1, marker.Calls);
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
    /// For <see cref="object"/>, optionally adds middleware before and after looking the service up,
    /// each time it is asked. Only the first time does it look the service up, and optionally throw.
    /// </summary>
    private sealed class LookUpMiddlewareSource : IServiceMiddlewareSource
    {
        private readonly bool _throwAfterLookup;

        private readonly IResolveMiddleware? _addBeforeLookup;

        private readonly IResolveMiddleware? _addAfterLookup;

        private int _queries;

        public LookUpMiddlewareSource(bool throwAfterLookup, IResolveMiddleware? addBeforeLookup = null, IResolveMiddleware? addAfterLookup = null)
        {
            _throwAfterLookup = throwAfterLookup;
            _addBeforeLookup = addBeforeLookup;
            _addAfterLookup = addAfterLookup;
        }

        public void ProvideMiddleware(Service service, IComponentRegistryServices availableServices, IResolvePipelineBuilder pipelineBuilder)
        {
            if (service is not TypedService { ServiceType: var type } || type != typeof(object))
            {
                return;
            }

            if (_addBeforeLookup is not null)
            {
                pipelineBuilder.Use(_addBeforeLookup);
            }

            var first = ++_queries == 1;
            if (first)
            {
                _ = availableServices.IsRegistered(service);
            }

            if (_addAfterLookup is not null)
            {
                pipelineBuilder.Use(_addAfterLookup);
            }

            if (first && _throwAfterLookup)
            {
                throw new InvalidOperationException();
            }
        }
    }

    /// <summary>
    /// Provides a new registration for <see cref="object"/> each time it is queried.
    /// </summary>
    private sealed class ObjectSource : IRegistrationSource
    {
        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is TypedService { ServiceType: var type } && type == typeof(object))
            {
                yield return RegistrationBuilder.ForType<object>().CreateRegistration();
            }
        }
    }

    /// <summary>
    /// For <see cref="object"/>, adds middleware each time it is asked, and throws the first time.
    /// </summary>
    private sealed class ThrowOnceMiddlewareSource : IServiceMiddlewareSource
    {
        private readonly IResolveMiddleware _middleware;

        private int _queries;

        public ThrowOnceMiddlewareSource(IResolveMiddleware middleware) => _middleware = middleware;

        public void ProvideMiddleware(Service service, IComponentRegistryServices availableServices, IResolvePipelineBuilder pipelineBuilder)
        {
            if (service is TypedService { ServiceType: var type } && type == typeof(object))
            {
                pipelineBuilder.Use(_middleware);
                if (++_queries == 1)
                {
                    throw new InvalidOperationException();
                }
            }
        }
    }
}
