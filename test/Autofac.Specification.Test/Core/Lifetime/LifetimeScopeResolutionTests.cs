// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Activators.Delegate;
using Autofac.Core.Lifetime;
using Autofac.Core.Registration;
using Autofac.Features.Decorators;
using Autofac.Specification.Test.Scenarios.RegistrationSources;
using Autofac.Specification.Test.Util;

namespace Autofac.Specification.Test.Core.Lifetime;

public class LifetimeScopeResolutionTests
{
    private interface IDecoratedService
    {
    }

    private interface ITest
    {
    }

    private class Test : ITest
    {
    }

    private class SimplifiedRegistrationSource : IRegistrationSource
    {
        private readonly ITest _instance;

        public bool IsAdapterForIndividualComponents
        {
            get;
        }

        public SimplifiedRegistrationSource(ITest instance) => _instance = instance;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            // Important that DecoratorService is not included here.
            if (service is not IServiceWithType serviceWithType || service is DecoratorService)
            {
                yield break;
            }

            if (IsTestType(serviceWithType.ServiceType))
            {
                yield return CreateRegistration(service, serviceWithType.ServiceType, (c, p) => _instance);
            }
        }

        private static bool IsTestType(Type serviceType) => typeof(ITest).IsAssignableFrom(serviceType);

        [SuppressMessage("CA2000", "CA2000", Justification = "The registration disposes of the activator automatically.")]
        private static ComponentRegistration CreateRegistration(Service service, Type serviceType, Func<IComponentContext, IEnumerable<Parameter>, object> factory)
            => new(
                Guid.NewGuid(),
                new DelegateActivator(serviceType, factory),
                CurrentScopeLifetime.Instance,
                InstanceSharing.None,
                InstanceOwnership.OwnedByLifetimeScope,
                new[] { service },
                new Dictionary<string, object?>());
    }

    private sealed class DecoratedServiceImplementation : IDecoratedService
    {
    }

    private sealed class DecoratedServiceDecorator : IDecoratedService
    {
        public DecoratedServiceDecorator(IDecoratedService decorated)
        {
            Decorated = decorated;
        }

        public IDecoratedService Decorated
        {
            get;
        }
    }

    [Fact]
    public void AdaptersInNestedScopeOverrideAdaptersInParent()
    {
        const string ParentInstance = "p";
        const string ChildInstance = "c";

        var builder = new ContainerBuilder();
        builder.ComponentRegistryBuilder.AddRegistrationSource(new ObjectRegistrationSource(ParentInstance));

        var parent = builder.Build();
        var child = parent.BeginLifetimeScope(lifetimeScopeBuilder =>
                lifetimeScopeBuilder.RegisterSource(new ObjectRegistrationSource(ChildInstance)));
        var fromChild = child.Resolve<object>();
        Assert.Same(ChildInstance, fromChild);
    }

    [Fact]
    public async Task AsyncDisposeLifetimeScopeDisposesRegistrationsAsync()
    {
        var cb = new ContainerBuilder();

        cb.RegisterType<DisposeTracker>().InstancePerLifetimeScope().AsSelf();
        cb.RegisterType<AsyncDisposeTracker>().InstancePerLifetimeScope().AsSelf();
        cb.RegisterType<AsyncOnlyDisposeTracker>().InstancePerLifetimeScope().AsSelf();

        var container = cb.Build();

        DisposeTracker tracker;
        AsyncDisposeTracker asyncTracker;
        AsyncOnlyDisposeTracker asyncOnlyTracker;

        await using (var scope = container.BeginLifetimeScope())
        {
            tracker = scope.Resolve<DisposeTracker>();
            asyncTracker = scope.Resolve<AsyncDisposeTracker>();
            asyncOnlyTracker = scope.Resolve<AsyncOnlyDisposeTracker>();

            Assert.False(tracker.IsDisposed);
            Assert.False(asyncTracker.IsSyncDisposed);
            Assert.False(asyncTracker.IsAsyncDisposed);
            Assert.False(asyncOnlyTracker.IsAsyncDisposed);
        }

        Assert.True(tracker.IsDisposed);
        Assert.True(asyncTracker.IsAsyncDisposed);
        Assert.True(asyncOnlyTracker.IsAsyncDisposed);
        Assert.False(asyncTracker.IsSyncDisposed);
    }

    [Fact]
    public async Task ConcurrentResolveOfDecoratedSharedInstanceCreatesOneInstance()
    {
        // #1508: the qualified store is created on first use under _synchRoot, so threads racing to create it must
        // still share one instance.
        const int ThreadCount = 8;
        var created = 0;
        var builder = new ContainerBuilder();
        builder.Register(_ =>
        {
            Interlocked.Increment(ref created);
            return new DecoratedServiceImplementation();
        }).As<IDecoratedService>().InstancePerLifetimeScope();
        builder.RegisterDecorator<DecoratedServiceDecorator, IDecoratedService>();
        using var container = builder.Build();

        for (var iteration = 0; iteration < 200; iteration++)
        {
            created = 0;
            using var scope = container.BeginLifetimeScope();
            using var barrier = new Barrier(ThreadCount);

            // Each resolve blocks on the barrier, so each gets its own thread rather than waiting for the thread pool,
            // whose minimum is the processor count, to add threads.
            var resolves = Enumerable.Range(0, ThreadCount).Select(_ => Task.Factory.StartNew(
                () =>
                {
                    barrier.SignalAndWait();
                    return scope.Resolve<IDecoratedService>();
                },
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default)).ToArray();

            var results = await Task.WhenAll(resolves);

            Assert.Equal(1, created);
            Assert.IsType<DecoratedServiceDecorator>(results[0]);
            Assert.All(results, result => Assert.Same(results[0], result));
        }
    }

    [Fact]
    public void DisposeLifetimeScopeDisposesRegistrationsThatAreAsyncAndSyncDispose()
    {
        var cb = new ContainerBuilder();

        cb.RegisterType<DisposeTracker>().InstancePerLifetimeScope().AsSelf();
        cb.RegisterType<AsyncDisposeTracker>().InstancePerLifetimeScope().AsSelf();

        var container = cb.Build();

        DisposeTracker tracker;
        AsyncDisposeTracker asyncTracker;

        using (var scope = container.BeginLifetimeScope())
        {
            tracker = scope.Resolve<DisposeTracker>();
            asyncTracker = scope.Resolve<AsyncDisposeTracker>();

            Assert.False(tracker.IsDisposed);
            Assert.False(asyncTracker.IsSyncDisposed);
            Assert.False(asyncTracker.IsAsyncDisposed);
        }

        Assert.True(tracker.IsDisposed);
        Assert.False(asyncTracker.IsAsyncDisposed);
        Assert.True(asyncTracker.IsSyncDisposed);
    }

    [Fact]
    public void RegistrationSourcesAreIsolatedToLifetimeScopes()
    {
        // Issue #1071 - Custom registration source implementations need to account for DecoratorService.
        var container = new ContainerBuilder().Build();

        var scope1RegisteredInstance = new Test();
        var scope2RegisteredInstance = new Test();

        using var scope1 = container.BeginLifetimeScope(builder => builder.RegisterSource(new SimplifiedRegistrationSource(scope1RegisteredInstance)));
        var scope1ResolvedInstance = scope1.Resolve<ITest>();
        Assert.Same(scope1RegisteredInstance, scope1ResolvedInstance);

        using var scope2 = scope1.BeginLifetimeScope(builder => builder.RegisterSource(new SimplifiedRegistrationSource(scope2RegisteredInstance)));
        var scope2ResolvedInstance = scope2.Resolve<ITest>();
        Assert.Same(scope2RegisteredInstance, scope2ResolvedInstance);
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
