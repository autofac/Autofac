// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Registration;
using Autofac.Core.Resolving.Pipeline;
using Autofac.Specification.Test.Util;

namespace Autofac.Specification.Test.LifetimeEvents;

public class LifetimeEventTests
{
    [Fact]
    public void ActivatedAllowsMethodInjection()
    {
        var pVal = 12;
        var builder = new ContainerBuilder();
        builder.RegisterType<MethodInjection>()
            .InstancePerLifetimeScope()
            .OnActivated(e => e.Instance.Method(pVal));
        var container = builder.Build();
        var scope = container.BeginLifetimeScope();
        var invokee = scope.Resolve<MethodInjection>();
        Assert.Equal(pVal, invokee.Param);
    }

    [Fact]
    public void ActivatedAllowsTaskReturningHandler()
    {
        var pVal = 12;
        var builder = new ContainerBuilder();
        builder.RegisterType<MethodInjection>()
            .InstancePerLifetimeScope()
            .OnActivated(async e =>
            {
                await Task.Delay(1);
                e.Instance.Method(pVal);
            });

        var container = builder.Build();
        var scope = container.BeginLifetimeScope();
        var invokee = scope.Resolve<MethodInjection>();
        Assert.Equal(pVal, invokee.Param);
    }

    [Fact]
    public void ActivatedCanReceiveParameters()
    {
        const int Provided = 12;
        var passed = 0;

        var builder = new ContainerBuilder();
        builder.RegisterType<object>()
            .OnActivated(e => passed = e.Parameters.TypedAs<int>());
        var container = builder.Build();

        container.Resolve<object>(TypedParameter.From(Provided));
        Assert.Equal(Provided, passed);
    }

    [Fact]
    public void ActivatedHandlerExceptionDoesNotSkipOtherComponentsHandlers()
    {
        // Issue #1547
        var throwOnce = true;
        var builder = new ContainerBuilder();
        builder.RegisterType<ActivatedConsumer>()
            .SingleInstance()
            .OnActivated(e => e.Instance.Initialized = true);
        builder.RegisterType<ActivatedDependency>()
            .OnActivated(_ =>
            {
                if (throwOnce)
                {
                    throwOnce = false;
                    throw new InvalidOperationException();
                }
            });
        using var container = builder.Build();

        var exception = Assert.Throws<DependencyResolutionException>(() => container.Resolve<ActivatedConsumer>());

        Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.True(container.Resolve<ActivatedConsumer>().Initialized);
    }

    [Fact]
    public void ActivatedHandlerExceptionDoesNotSkipTheComponentsOtherHandlers()
    {
        // Issue #1547
        var throwOnce = true;
        var builder = new ContainerBuilder();
        builder.RegisterType<ActivatedDependency>().SingleInstance();
        builder.RegisterType<ActivatedConsumer>()
            .SingleInstance()
            .OnActivated(_ =>
            {
                if (throwOnce)
                {
                    throwOnce = false;
                    throw new InvalidOperationException();
                }
            })
            .OnActivated(e => e.Instance.Initialized = true);
        using var container = builder.Build();

        Assert.Throws<DependencyResolutionException>(() => container.Resolve<ActivatedConsumer>());

        Assert.True(container.Resolve<ActivatedConsumer>().Initialized);
    }

    [Fact]
    public void ActivatedHandlerExceptionsDuringNestedResolvesDoNotStopLaterResolves()
    {
        // Issue #1547: each failed nested resolve must not leave the operation deeper than it is.
        var lastHandlerRan = false;
        var builder = new ContainerBuilder();
        builder.RegisterType<ActivatedDependency>().OnActivated(_ => throw new InvalidOperationException());
        var consumer = builder.RegisterType<AService>();
        for (var i = 0; i < 60; i++)
        {
            consumer.OnActivated(e => e.Context.Resolve<ActivatedDependency>());
        }

        consumer.OnActivated(e =>
        {
            e.Context.Resolve<BService>();
            lastHandlerRan = true;
        });
        builder.RegisterType<BService>();
        using var container = builder.Build();

        Assert.Throws<DependencyResolutionException>(() => container.Resolve<AService>());

        Assert.True(lastHandlerRan);
    }

    [Fact]
    public void ActivatedHandlerExceptionsAreAllReported()
    {
        // Issue #1547
        var dependencyException = new InvalidOperationException();
        var consumerException = new InvalidOperationException();
        var builder = new ContainerBuilder();
        builder.RegisterType<ActivatedConsumer>().OnActivated(_ => throw consumerException);
        builder.RegisterType<ActivatedDependency>().OnActivated(_ => throw dependencyException);
        using var container = builder.Build();

        var exception = Assert.Throws<DependencyResolutionException>(() => container.Resolve<ActivatedConsumer>());

        var aggregate = Assert.IsType<AggregateException>(exception.InnerException);
        Assert.Equal(new Exception[] { dependencyException, consumerException }, aggregate.InnerExceptions);
    }

    [Fact]
    public void ActivatedOnlyRaisedForAttachedRegistrations()
    {
        var activatedRaised = new List<IComponentRegistration>();
        var activatedInstances = new List<IService>();
        var cb = new ContainerBuilder();
        cb.RegisterType<AService>()
            .As<IService>();
        cb.RegisterType<BService>()
            .As<IService>()
            .OnActivated(e =>
            {
                activatedRaised.Add(e.Component);
                activatedInstances.Add(e.Instance);
            });
        var container = cb.Build();
        container.Resolve<IEnumerable<IService>>();
        Assert.Single(activatedRaised);
        Assert.Equal(typeof(BService), activatedRaised[0].Activator.LimitType);
        Assert.Single(activatedInstances);
        Assert.IsType<BService>(activatedInstances[0]);
    }

    [Fact]
    public void ActivatedRaisedForEachResolveInstancePerDependency()
    {
        var activatedRaised = 0;
        var cb = new ContainerBuilder();
        cb.RegisterType<AService>().OnActivated(e => activatedRaised++);
        var container = cb.Build();
        container.Resolve<AService>();
        Assert.Equal(1, activatedRaised);
        container.Resolve<AService>();
        Assert.Equal(2, activatedRaised);
        using (var inner = container.BeginLifetimeScope())
        {
            container.Resolve<AService>();
            Assert.Equal(3, activatedRaised);
        }
    }

    [Fact]
    public void ActivatedRaisedForFirstResolveInEachLifetimeScope()
    {
        var activatedRaised = 0;
        var cb = new ContainerBuilder();
        cb.RegisterType<AService>()
            .InstancePerLifetimeScope()
            .OnActivated(e => activatedRaised++);
        var container = cb.Build();
        container.Resolve<AService>();
        Assert.Equal(1, activatedRaised);
        container.Resolve<AService>();
        Assert.Equal(1, activatedRaised);
        using (var innerScope = container.BeginLifetimeScope())
        {
            innerScope.Resolve<AService>();
            Assert.Equal(2, activatedRaised);
            innerScope.Resolve<AService>();
            Assert.Equal(2, activatedRaised);
        }

        container.Resolve<AService>();
        Assert.Equal(2, activatedRaised);
    }

    [Fact]
    public void ActivatedRaisedOnceSingleInstance()
    {
        var activatedRaised = 0;
        var cb = new ContainerBuilder();
        cb.RegisterType<AService>()
            .SingleInstance()
            .OnActivated(e => activatedRaised++);
        var container = cb.Build();
        container.Resolve<AService>();
        Assert.Equal(1, activatedRaised);
        container.Resolve<AService>();
        Assert.Equal(1, activatedRaised);
        using (var inner = container.BeginLifetimeScope())
        {
            container.Resolve<AService>();
            Assert.Equal(1, activatedRaised);
        }
    }

    [Fact]
    public void ActivatingCanReceiveParameters()
    {
        const int Provided = 12;
        var passed = 0;

        var builder = new ContainerBuilder();
        builder.RegisterType<object>()
            .OnActivating(e => passed = e.Parameters.TypedAs<int>());
        var container = builder.Build();

        container.Resolve<object>(TypedParameter.From(Provided));
        Assert.Equal(Provided, passed);
    }

    [Fact]
    public void ActivatingOnlyRaisedForAttachedRegistrations()
    {
        var activatingRaised = new List<IComponentRegistration>();
        var cb = new ContainerBuilder();
        cb.RegisterType<AService>()
            .As<IService>()
            .OnActivating(e =>
            {
                activatingRaised.Add(e.Component);
            });
        cb.RegisterType<BService>()
            .As<IService>();
        var container = cb.Build();
        container.Resolve<IEnumerable<IService>>();
        Assert.Single(activatingRaised);
        Assert.Equal(typeof(AService), activatingRaised[0].Activator.LimitType);
    }

    [Fact]
    public void ActivatingRaisedForEachResolveInstancePerDependency()
    {
        var activatingRaised = 0;
        var cb = new ContainerBuilder();
        cb.RegisterType<AService>().OnActivating(e => activatingRaised++);
        var container = cb.Build();
        container.Resolve<AService>();
        Assert.Equal(1, activatingRaised);
        container.Resolve<AService>();
        Assert.Equal(2, activatingRaised);
        using (var inner = container.BeginLifetimeScope())
        {
            container.Resolve<AService>();
            Assert.Equal(3, activatingRaised);
        }
    }

    [Fact]
    public void ActivatingRaisedForFirstResolveInEachLifetimeScope()
    {
        var activatingRaised = 0;
        var cb = new ContainerBuilder();
        cb.RegisterType<AService>()
            .InstancePerLifetimeScope()
            .OnActivating(e => activatingRaised++);
        var container = cb.Build();
        container.Resolve<AService>();
        Assert.Equal(1, activatingRaised);
        container.Resolve<AService>();
        Assert.Equal(1, activatingRaised);
        using (var innerScope = container.BeginLifetimeScope())
        {
            innerScope.Resolve<AService>();
            Assert.Equal(2, activatingRaised);
            innerScope.Resolve<AService>();
            Assert.Equal(2, activatingRaised);
        }

        container.Resolve<AService>();
        Assert.Equal(2, activatingRaised);
    }

    [Fact]
    public void ActivatingRaisedOnceSingleInstance()
    {
        var activatingRaised = 0;
        var cb = new ContainerBuilder();
        cb.RegisterType<AService>()
            .SingleInstance()
            .OnActivating(e => activatingRaised++);
        var container = cb.Build();
        container.Resolve<AService>();
        Assert.Equal(1, activatingRaised);
        container.Resolve<AService>();
        Assert.Equal(1, activatingRaised);
        using (var inner = container.BeginLifetimeScope())
        {
            container.Resolve<AService>();
            Assert.Equal(1, activatingRaised);
        }
    }

    [Fact]
    public void AsyncActivatingSupported()
    {
        var activatingRaised = 0;
        var cb = new ContainerBuilder();
        cb.RegisterType<AService>()
            .OnActivating(async e =>
            {
                await Task.Delay(1);
                activatingRaised++;
            });
        var container = cb.Build();
        container.Resolve<AService>();
        Assert.Equal(1, activatingRaised);
    }

    [Fact]
    public void AsyncPreparingCanProvideParametersToActivator()
    {
        IEnumerable<Parameter> parameters = new Parameter[] { new NamedParameter("n", 1) };
        IEnumerable<Parameter>? actual = null;
        var cb = new ContainerBuilder();
        cb.RegisterType<AService>()
            .OnPreparing(async e =>
            {
                await Task.Delay(1);
                e.Parameters = parameters;
            })
            .OnActivating(e => actual = e.Parameters);
        var container = cb.Build();
        container.Resolve<AService>();
        Assert.NotNull(actual);
        Assert.False(parameters.Except(actual).Any());
    }

    [Fact]
    public async Task AsyncReleaseHandlersRunUnderAsyncDisposal()
    {
        var asyncLocal = new AsyncLocal<int>
        {
            Value = 5,
        };

        var builder = new ContainerBuilder();
        object? instance = null;
        builder.RegisterType<DisposeTracker>()
            .OnRelease(async i =>
            {
                await Task.Delay(1);

                // Assert that the async local is preserved.
                Assert.Equal(5, asyncLocal.Value);
                instance = i;
            });

        var container = builder.Build();
        var dt = container.Resolve<DisposeTracker>();

        await container.DisposeAsync();

        Assert.Same(dt, instance);
    }

    [Fact]
    public void AsyncReleaseHandlersRunUnderNormalDisposal()
    {
        var builder = new ContainerBuilder();
        object? instance = null;
        builder.RegisterType<DisposeTracker>()
            .OnRelease(async i =>
            {
                await Task.Delay(1);
                instance = i;
            });

        var container = builder.Build();
        var dt = container.Resolve<DisposeTracker>();
        container.Dispose();
        Assert.Same(dt, instance);
    }

    [Fact]
    public void ChainedOnActivatedEventsAreInvokedWithinASingleResolveOperation()
    {
        var builder = new ContainerBuilder();

        var secondEventRaised = false;
        builder.RegisterType<object>()
            .Named<object>("second")
            .OnActivated(e => secondEventRaised = true);

        builder.RegisterType<object>()
            .OnActivated(e => e.Context.ResolveNamed<object>("second"));

        var container = builder.Build();
        container.Resolve<object>();

        Assert.True(secondEventRaised);
    }

    [Fact]
    public void ChainedOnActivatingEventsAreInvokedWithinASingleResolveOperation()
    {
        var builder = new ContainerBuilder();

        var secondEventRaised = false;
        builder.RegisterType<object>()
            .Named<object>("second")
            .OnActivating(e => secondEventRaised = true);

        builder.RegisterType<object>()
            .OnActivating(e => e.Context.ResolveNamed<object>("second"));

        var container = builder.Build();
        container.Resolve<object>();

        Assert.True(secondEventRaised);
    }

    [Fact]
    public void EventRaisedFromComponentRegistrationCanGetServiceBeingResolved()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<MethodInjection>()
            .OnPreparing((e) =>
            {
                var service = e.Service as IServiceWithType;
                Assert.NotNull(service);
                Assert.Equal(typeof(MethodInjection), service.ServiceType);
            })
            .OnActivating((e) =>
            {
                var service = e.Service as IServiceWithType;
                Assert.NotNull(service);
                Assert.Equal(typeof(MethodInjection), service.ServiceType);
            })
            .OnActivated((e) =>
            {
                var service = e.Service as IServiceWithType;
                Assert.NotNull(service);
                Assert.Equal(typeof(MethodInjection), service.ServiceType);
            });

        builder.Build().Resolve<MethodInjection>();
    }

    [Fact]
    public void MultipleOnActivatingEventsCanPassReplacementOnward()
    {
        var builder = new ContainerBuilder();

        var activatingInstances = new List<object>();

        builder.RegisterType<AService>()
            .OnActivating(e =>
            {
                activatingInstances.Add(e.Instance);
                e.ReplaceInstance(new AServiceChild());
            })
            .OnActivating(e => activatingInstances.Add(e.Instance));

        var container = builder.Build();
        var result = container.Resolve<AService>();

        Assert.IsType<AServiceChild>(result);
        Assert.Equal(2, activatingInstances.Count);
        Assert.IsType<AService>(activatingInstances[0]);
        Assert.IsType<AServiceChild>(activatingInstances[1]);
    }

    [Fact]
    public void OnReleaseForSingletonAsInterfaceStillFiresIfNotResolved()
    {
        var builder = new ContainerBuilder();

        var instance = new ReleasingClass();

        builder.RegisterInstance(instance)
               .As<IReleasingService>()
               .OnRelease(s => s.Release());

        using (var container = builder.Build())
        {
            using (var scope = container.BeginLifetimeScope())
            {
                // Intentionally empty - testing OnRelease fires even when component not resolved.
            }
        }

        Assert.True(instance.Released);
    }

    [Fact]
    public void OnReleaseForSingletonStillFiresIfNotResolved()
    {
        var builder = new ContainerBuilder();

        var instance = new ReleasingClass();

        builder.RegisterInstance(instance)
               .OnRelease(s => s.Release());

        using (var container = builder.Build())
        {
            using (var scope = container.BeginLifetimeScope())
            {
                // Intentionally empty - testing OnRelease fires even when component not resolved.
            }
        }

        Assert.True(instance.Released);
    }

    [Fact]
    public void PreparingCanProvideParametersToActivator()
    {
        IEnumerable<Parameter> parameters = new Parameter[] { new NamedParameter("n", 1) };
        IEnumerable<Parameter>? actual = null;
        var cb = new ContainerBuilder();
        cb.RegisterType<AService>()
            .OnPreparing(e => e.Parameters = parameters)
            .OnActivating(e => actual = e.Parameters);
        var container = cb.Build();
        container.Resolve<AService>();
        Assert.NotNull(actual);
        Assert.False(parameters.Except(actual).Any());
    }

    [Fact]
    public void PreparingOnlyRaisedForAttachedRegistrations()
    {
        var preparingRaised = new List<IComponentRegistration>();
        var cb = new ContainerBuilder();
        cb.RegisterType<AService>()
            .As<IService>()
            .OnPreparing(e => preparingRaised.Add(e.Component));
        cb.RegisterType<BService>()
            .As<IService>();
        var container = cb.Build();
        container.Resolve<IEnumerable<IService>>();
        Assert.Single(preparingRaised);
        Assert.Equal(typeof(AService), preparingRaised[0].Activator.LimitType);
    }

    [Fact]
    public void PreparingRaisedForEachResolveInstancePerDependency()
    {
        var preparingRaised = 0;
        var cb = new ContainerBuilder();
        cb.RegisterType<AService>().OnPreparing(e => preparingRaised++);
        var container = cb.Build();
        container.Resolve<AService>();
        Assert.Equal(1, preparingRaised);
        container.Resolve<AService>();
        Assert.Equal(2, preparingRaised);
        using (var inner = container.BeginLifetimeScope())
        {
            container.Resolve<AService>();
            Assert.Equal(3, preparingRaised);
        }
    }

    [Fact]
    public void PreparingRaisedForFirstResolveInEachLifetimeScope()
    {
        var preparingRaised = 0;
        var cb = new ContainerBuilder();
        cb.RegisterType<AService>()
            .InstancePerLifetimeScope()
            .OnPreparing(e => preparingRaised++);
        var container = cb.Build();
        container.Resolve<AService>();
        Assert.Equal(1, preparingRaised);
        container.Resolve<AService>();
        Assert.Equal(1, preparingRaised);
        using (var innerScope = container.BeginLifetimeScope())
        {
            innerScope.Resolve<AService>();
            Assert.Equal(2, preparingRaised);
            innerScope.Resolve<AService>();
            Assert.Equal(2, preparingRaised);
        }

        container.Resolve<AService>();
        Assert.Equal(2, preparingRaised);
    }

    [Fact]
    public void PreparingRaisedOnceSingleInstance()
    {
        var preparingRaised = 0;
        var cb = new ContainerBuilder();
        cb.RegisterType<AService>()
            .SingleInstance()
            .OnPreparing(e => preparingRaised++);
        var container = cb.Build();
        container.Resolve<AService>();
        Assert.Equal(1, preparingRaised);
        container.Resolve<AService>();
        Assert.Equal(1, preparingRaised);
        using (var inner = container.BeginLifetimeScope())
        {
            container.Resolve<AService>();
            Assert.Equal(1, preparingRaised);
        }
    }

    [Fact]
    public void ReleaseHandlersGetInstanceBeingReleased()
    {
        var builder = new ContainerBuilder();
        object? instance = null;
        builder.RegisterType<DisposeTracker>()
            .OnRelease(i => { instance = i; });
        var container = builder.Build();
        var dt = container.Resolve<DisposeTracker>();
        container.Dispose();
        Assert.Same(dt, instance);
    }

    [Fact]
    public void ReleaseStopsAutomaticDisposal()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<DisposeTracker>()
            .OnRelease(_ => { });
        var container = builder.Build();
        var dt = container.Resolve<DisposeTracker>();
        container.Dispose();
        Assert.False(dt.IsDisposed);
    }

    private interface IService
    {
    }

    private class ActivatedConsumer
    {
        public ActivatedConsumer(ActivatedDependency dependency)
        {
        }

        public bool Initialized
        {
            get; set;
        }
    }

    private class ActivatedDependency
    {
    }

    private class AService : IService
    {
    }

    private class AServiceChild : AService
    {
    }

    private class BService : IService
    {
    }

    private class ReleasingClass : IReleasingService
    {
        public bool Released
        {
            get; set;
        }

        public void Release()
        {
            Released = true;
        }
    }

    private interface IReleasingService
    {
    }

    private class MethodInjection
    {
        public int Param
        {
            get; private set;
        }

        public void Method(int param)
        {
            Param = param;
        }
    }

    private class ReplaceInstanceModule : Module
    {
        protected override void AttachToComponentRegistration(IComponentRegistryBuilder componentRegistry, IComponentRegistration registration)
        {
            registration.ConfigurePipeline(builder => builder.Use(PipelinePhase.Activation, (context, next) =>
            {
                context.Instance = new ReplaceableComponent { IsReplaced = true };
            }));
        }
    }

    private class ReplaceableComponent
    {
        public bool IsReplaced
        {
            get; set;
        }
    }

    [Fact]
    public void ReplaceInstanceInModuleActivatingHandlerProvidesResultToRelease()
    {
        var builder = new ContainerBuilder();
        builder.RegisterModule<ReplaceInstanceModule>();
        builder.RegisterType<ReplaceableComponent>()
            .OnRelease(c => Assert.True(c.IsReplaced));

        using (var container = builder.Build())
        {
            container.Resolve<ReplaceableComponent>();
        }
    }

    [Fact]
    public void ReplaceInstanceInRegistrationActivatingHandlerProvidesResultToRelease()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ReplaceableComponent>()
            .OnActivating(c => c.ReplaceInstance(new ReplaceableComponent { IsReplaced = true }))
            .OnRelease(c => Assert.True(c.IsReplaced));

        using (var container = builder.Build())
        {
            container.Resolve<ReplaceableComponent>();
        }
    }

    [Fact]
    public void ReplacingAnInstanceInActivatingHandlerSubstitutesForResult()
    {
        var supplied = new object();

        var cb = new ContainerBuilder();
        cb.RegisterType<object>().OnActivating(e => e.ReplaceInstance(supplied));
        var c = cb.Build();

        var resolved = c.Resolve<object>();

        Assert.Same(supplied, resolved);
    }
}
