// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Collections;
using System.Reflection;
using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Activators.Delegate;
using Autofac.Core.Lifetime;
using Autofac.Core.Registration;
using Autofac.Core.Resolving.Middleware;
using Autofac.Core.Resolving.Pipeline;
using Autofac.Test.Scenarios.RegistrationSources;

namespace Autofac.Test.Core.Registration;

[SuppressMessage("CA2000", "CA2000", Justification = "The tracker or container disposes of the registrations added to it.")]
public class DefaultRegisteredServicesTrackerTests
{
    [Fact]
    public void AddRegistration_NullRegistration()
    {
        using var tracker = new DefaultRegisteredServicesTracker();

        Assert.Throws<ArgumentNullException>(() => tracker.AddRegistration(null!, preserveDefaults: false));
    }

    [Fact]
    public async Task DisposeAsync_RegistrationsAddedBeforeAndAfterComplete()
    {
        var tracker = new DefaultRegisteredServicesTracker();
        var (before, after) = AddBeforeAndAfterComplete(tracker);

        await tracker.DisposeAsync();

        Assert.True(before.IsDisposed);
        Assert.True(after.IsDisposed);
    }

    [Fact]
    public void Dispose_RegistrationsAddedBeforeAndAfterComplete()
    {
        var tracker = new DefaultRegisteredServicesTracker();
        var (before, after) = AddBeforeAndAfterComplete(tracker);

        tracker.Dispose();

        Assert.True(before.IsDisposed);
        Assert.True(after.IsDisposed);
    }

    [Fact]
    public void IsRegistered_MiddlewareSourceInterruptedByDeadlock()
    {
        // Issue #1500: a deadlock found while a middleware source looks up another service leaves
        // the service to be initialized by the next lookup, which completes it without adding the
        // earlier sources' middleware again.
        using var barrier = new Barrier(2);
        var earlier = new DelegateMiddleware("earlier", PipelinePhase.ResolveRequestStart, (context, next) => next(context));
        var builder = new ContainerBuilder();
        builder.RegisterType<Component>().As<IFirst>();
        builder.RegisterType<Component>().As<ISecond>();
        builder.ComponentRegistryBuilder.AddServiceMiddlewareSource(new FixedMiddlewareSource(earlier));
        builder.ComponentRegistryBuilder.AddServiceMiddlewareSource(new CrossLookupMiddlewareSource(barrier));
        using var container = builder.Build();

        var first = new Thread(() => Record.Exception(() => container.IsRegistered<IFirst>())) { IsBackground = true };
        var second = new Thread(() => Record.Exception(() => container.IsRegistered<ISecond>())) { IsBackground = true };
        first.Start();
        second.Start();
        Assert.True(first.Join(TimeSpan.FromSeconds(30)));
        Assert.True(second.Join(TimeSpan.FromSeconds(30)));
        Assert.True(container.IsRegistered<IFirst>());
        Assert.True(container.IsRegistered<ISecond>());

        var tracker = typeof(ComponentRegistry).GetField("_registeredServicesTracker", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(container.ComponentRegistry)!;
        var serviceInfo = (IDictionary)typeof(DefaultRegisteredServicesTracker).GetField("_serviceInfo", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(tracker)!;
        Assert.All(new[] { typeof(IFirst), typeof(ISecond) }, type => Assert.True(((ServiceRegistrationInfo)serviceInfo[new TypedService(type)]!).IsInitialized));
        Assert.All(new[] { typeof(IFirst), typeof(ISecond) }, type => Assert.Single(container.ComponentRegistry.ServiceMiddlewareFor(new TypedService(type)), middleware => ReferenceEquals(middleware, earlier)));
    }

    [Fact]
    public void RegistrationsFor_ScopeIsolatedCompositeAsksPerScopeSourcesOnTheNextLookup()
    {
        // Issue #1541: an isolated lookup must keep a composite, and the next lookup must still ask
        // the per-scope sources the isolated lookup skipped.
        var perScope = new CountingPerScopeSource();
        using var tracker = new DefaultRegisteredServicesTracker();
        tracker.AddRegistration(CompositeRegistration(), preserveDefaults: false);
        tracker.AddRegistrationSource(perScope);
        tracker.Complete();
        var service = new TypedService(typeof(IFirst));
        var isolated = new ScopeIsolatedService(service);

        var isolatedRegistrations = tracker.RegistrationsFor(isolated);
        var registrations = tracker.RegistrationsFor(service);

        Assert.Contains(isolatedRegistrations, registration => registration.Options.HasOption(RegistrationOptions.Fixed));
        Assert.Equal(1, perScope.Queries);
        Assert.Contains(registrations, registration => registration.Options.HasOption(RegistrationOptions.Fixed));
        Assert.True(tracker.TryGetRegistration(service, out _));
    }

    [Fact]
    public void RegistrationsFor_ServiceWithNoRegistrations()
    {
        using var container = new ContainerBuilder().Build();
        var registry = container.ComponentRegistry;
        var service = new TypedService(typeof(string));

        var registrations = registry.RegistrationsFor(service);
        var serviceRegistrations = registry.ServiceRegistrationsFor(service);

        Assert.Empty(Assert.IsType<List<IComponentRegistration>>(registrations));
        Assert.NotSame(registrations, registry.RegistrationsFor(service));
        Assert.Empty(Assert.IsType<List<ServiceRegistration>>(serviceRegistrations));
        Assert.NotSame(serviceRegistrations, registry.ServiceRegistrationsFor(service));
    }

    [Fact]
    public void Registrations_AddedAfterCompleteWhileEnumerating()
    {
        // The registry is built this way: the tracker is completed, then its registrations are
        // enumerated, and building their pipelines can make a source add one.
        using var tracker = new DefaultRegisteredServicesTracker();
        var first = Registration();
        var second = Registration();
        tracker.AddRegistration(first, preserveDefaults: false);
        tracker.Complete();

        var seen = EnumerateAdding(tracker, second);

        Assert.Equal(new[] { first }, seen);
        Assert.Equal(new[] { first, second }, tracker.Registrations);
    }

    [Fact]
    public void Registrations_AddedAfterCompleteWhileEnumeratingWithQueuedRegistrations()
    {
        using var tracker = new DefaultRegisteredServicesTracker();
        var first = Registration();
        var second = Registration();
        var third = Registration();
        tracker.AddRegistration(first, preserveDefaults: false);
        tracker.Complete();
        tracker.AddRegistration(second, preserveDefaults: false);

        var seen = EnumerateAdding(tracker, third);

        Assert.Equal(new[] { first, second }, seen);
        Assert.Equal(new[] { first, second, third }, tracker.Registrations);
    }

    [Fact]
    public void Registrations_AddedBeforeAndAfterComplete()
    {
        using var tracker = new DefaultRegisteredServicesTracker();
        var first = Registration();
        var second = Registration();
        var third = Registration();

        tracker.AddRegistration(first, preserveDefaults: false);
        tracker.AddRegistration(second, preserveDefaults: false);
        tracker.Complete();
        tracker.AddRegistration(third, preserveDefaults: false);

        Assert.Equal(new[] { first, second, third }, tracker.Registrations);
    }

    [Fact]
    public void Registrations_AddedWhileEnumerating()
    {
        using var tracker = new DefaultRegisteredServicesTracker();
        var first = Registration();
        var second = Registration();
        tracker.AddRegistration(first, preserveDefaults: false);

        var seen = EnumerateAdding(tracker, second);

        Assert.Equal(new[] { first }, seen);
        Assert.Equal(new[] { first, second }, tracker.Registrations);
    }

    [Fact]
    public void ServiceMiddlewareFor_ScopeIsolatedServiceWithMiddlewareOnly()
    {
        // Issue #1500: an isolated lookup that finds middleware but no registrations keeps the info,
        // so the middleware sources aren't asked again.
        var middleware = new DelegateMiddleware("only", PipelinePhase.ResolveRequestStart, (context, next) => next(context));
        var source = new CountingMiddlewareSource(middleware);
        using var tracker = new DefaultRegisteredServicesTracker();
        tracker.AddServiceMiddlewareSource(source);
        tracker.Complete();
        var isolated = new ScopeIsolatedService(new TypedService(typeof(IFirst)));

        tracker.ServiceMiddlewareFor(isolated);
        var found = tracker.ServiceMiddlewareFor(isolated);

        Assert.Contains(middleware, found);
        Assert.Equal(1, source.Queries);
    }

    [Fact]
    public void Source_AddedAfterServiceBeganInitializing()
    {
        using var tracker = new DefaultRegisteredServicesTracker();
        tracker.AddRegistrationSource(new ObjectRegistrationSource());
        Assert.False(tracker.IsRegistered(new TypedService(typeof(string))));

        tracker.AddRegistrationSource(new StringRegistrationSource());

        Assert.True(tracker.IsRegistered(new TypedService(typeof(string))));
    }

    [Fact]
    public void Source_ProvidesRegistrationWithEmptyListOfServices()
    {
        // Issue #1500: a registration that exposes no services isn't added at all.
        var builder = new ContainerBuilder();
        builder.RegisterSource(new FirstAnsweredWithListSource(new List<Service>()));
        using var container = builder.Build();

        Assert.False(container.IsRegistered<IFirst>());
        Assert.DoesNotContain(container.ComponentRegistry.Registrations, r => r.Activator.LimitType == typeof(Component));
    }

    [Fact]
    public void Source_ProvidesRegistrationWithListOfOneService()
    {
        var builder = new ContainerBuilder();
        builder.RegisterSource(new FirstAnsweredWithListSource(new List<Service> { new TypedService(typeof(IFirst)) }));
        using var container = builder.Build();

        Assert.IsType<Component>(container.Resolve<IFirst>());
    }

    [Fact]
    public void Source_ProvidesRegistrationWithListOfServices()
    {
        var first = new TypedService(typeof(IFirst));
        var second = new TypedService(typeof(ISecond));
        var builder = new ContainerBuilder();
        builder.RegisterSource(new ListServicesRegistrationSource(new List<Service> { first, second }));
        using var container = builder.Build();

        var forFirst = Assert.Single(container.ComponentRegistry.RegistrationsFor(first));
        var forSecond = Assert.Single(container.ComponentRegistry.RegistrationsFor(second));
        Assert.Same(forFirst, forSecond);
        Assert.Same(container.Resolve<IFirst>(), container.Resolve<ISecond>());
    }

    private static IComponentRegistration CompositeRegistration()
    {
        var builder = RegistrationBuilder.ForType<Component>().As<IFirst>();
        builder.RegistrationData.Options = RegistrationOptions.Fixed;
        return builder.CreateRegistration();
    }

    private static IComponentRegistration Registration()
        => RegistrationBuilder.ForType<object>().CreateRegistration();

    private static List<IComponentRegistration> EnumerateAdding(DefaultRegisteredServicesTracker tracker, IComponentRegistration added)
    {
        var seen = new List<IComponentRegistration>();
        foreach (var registration in tracker.Registrations)
        {
            seen.Add(registration);
            if (seen.Count == 1)
            {
                tracker.AddRegistration(added, preserveDefaults: false);
            }
        }

        return seen;
    }

    private static (Mocks.MockComponentRegistration Before, Mocks.MockComponentRegistration After) AddBeforeAndAfterComplete(DefaultRegisteredServicesTracker tracker)
    {
        var before = Mocks.GetComponentRegistration();
        var after = Mocks.GetComponentRegistration();
        tracker.AddRegistration(before, preserveDefaults: false);
        tracker.Complete();
        tracker.AddRegistration(after, preserveDefaults: false);
        return (before, after);
    }

    private interface IFirst
    {
    }

    private interface ISecond
    {
    }

    private sealed class Component : IFirst, ISecond
    {
    }

    private sealed class CrossLookupMiddlewareSource : IServiceMiddlewareSource
    {
        private readonly Barrier _barrier;

        private int _queries;

        public CrossLookupMiddlewareSource(Barrier barrier) => _barrier = barrier;

        public void ProvideMiddleware(Service service, IComponentRegistryServices availableServices, IResolvePipelineBuilder pipelineBuilder)
        {
            if (service is not TypedService { ServiceType: var type } || (type != typeof(IFirst) && type != typeof(ISecond)) || Interlocked.Increment(ref _queries) > 2)
            {
                return;
            }

            _barrier.SignalAndWait(TimeSpan.FromSeconds(30));
            availableServices.IsRegistered(new TypedService(type == typeof(IFirst) ? typeof(ISecond) : typeof(IFirst)));
        }
    }

    private sealed class CountingMiddlewareSource : IServiceMiddlewareSource
    {
        private readonly IResolveMiddleware _middleware;

        public CountingMiddlewareSource(IResolveMiddleware middleware) => _middleware = middleware;

        public int Queries
        {
            get; private set;
        }

        public void ProvideMiddleware(Service service, IComponentRegistryServices availableServices, IResolvePipelineBuilder pipelineBuilder)
        {
            Queries++;
            pipelineBuilder.Use(_middleware);
        }
    }

    /// <summary>
    /// Answers <see cref="IFirst"/> with a registration whose services are a list, not an array.
    /// </summary>
    private sealed class FirstAnsweredWithListSource : IRegistrationSource
    {
        private readonly List<Service> _services;

        public FirstAnsweredWithListSource(List<Service> services) => _services = services;

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (!service.Equals(new TypedService(typeof(IFirst))))
            {
                return Array.Empty<IComponentRegistration>();
            }

            return new[]
            {
                new ComponentRegistration(
                    Guid.NewGuid(),
                    new DelegateActivator(typeof(Component), (c, p) => new Component()),
                    CurrentScopeLifetime.Instance,
                    InstanceSharing.None,
                    InstanceOwnership.OwnedByLifetimeScope,
                    _services,
                    new Dictionary<string, object?>()),
            };
        }
    }

    private sealed class FixedMiddlewareSource : IServiceMiddlewareSource
    {
        private readonly IResolveMiddleware _middleware;

        public FixedMiddlewareSource(IResolveMiddleware middleware) => _middleware = middleware;

        public void ProvideMiddleware(Service service, IComponentRegistryServices availableServices, IResolvePipelineBuilder pipelineBuilder)
            => pipelineBuilder.Use(_middleware);
    }

    private sealed class CountingPerScopeSource : IRegistrationSource, IPerScopeRegistrationSource
    {
        public int Queries
        {
            get; private set;
        }

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service is TypedService { ServiceType: var type } && type == typeof(IFirst))
            {
                Queries++;
            }

            return Array.Empty<IComponentRegistration>();
        }
    }

    private sealed class StringRegistrationSource : IRegistrationSource
    {
        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (service == new TypedService(typeof(string)))
            {
                yield return RegistrationBuilder.ForDelegate((c, p) => "value").CreateRegistration();
            }
        }
    }

    private sealed class ListServicesRegistrationSource : IRegistrationSource
    {
        private readonly List<Service> _services;
        private readonly Lazy<IComponentRegistration> _registration;

        public ListServicesRegistrationSource(List<Service> services)
        {
            _services = services;

            // Registrations created by the registration builders hold an array of services; this one doesn't.
            _registration = new Lazy<IComponentRegistration>(() => new ComponentRegistration(
                Guid.NewGuid(),
                new DelegateActivator(typeof(Component), (c, p) => new Component()),
                RootScopeLifetime.Instance,
                InstanceSharing.Shared,
                InstanceOwnership.OwnedByLifetimeScope,
                _services,
                new Dictionary<string, object?>()));
        }

        public bool IsAdapterForIndividualComponents => false;

        public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
        {
            if (!_services.Contains(service))
            {
                return Array.Empty<IComponentRegistration>();
            }

            return new[] { _registration.Value };
        }
    }
}
