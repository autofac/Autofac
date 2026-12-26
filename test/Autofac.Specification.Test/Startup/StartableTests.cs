// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core;
using Autofac.Specification.Test.Startup.Scenarios;

namespace Autofac.Specification.Test.Startup;

public class StartableTests
{
    private interface IStartableDependency
    {
    }

    [Fact]
    public void ChildScopeStartsNewStartableComponents()
    {
        var startable = new Startable();
        var builder = new ContainerBuilder();
        var container = builder.Build();
        using var scope = container.BeginLifetimeScope(b => b.RegisterInstance(startable).As<IStartable>());
        Assert.True(startable.StartCount > 0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ContainerStartableStartsInContainerWhenAnotherStartableBeginsChildScope(bool registerChildScopeStartableFirst)
    {
        // Issue #1554
        object? startedIn = null;
        var builder = new ContainerBuilder();
        if (registerChildScopeStartableFirst)
        {
            builder.RegisterType<BeginsChildScope>().As<IStartable>();
        }

        builder.RegisterType<Startable>().As<IStartable>().OnActivated(e => startedIn = e.Context.Resolve<ILifetimeScope>().Tag);
        if (!registerChildScopeStartableFirst)
        {
            builder.RegisterType<BeginsChildScope>().As<IStartable>();
        }

        using var container = builder.Build();
        Assert.Equal(container.Tag, startedIn);
    }

    [Fact]
    [SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "Disposal is part of the test.")]
    public void FailingStartableDisposesItsDependencies()
    {
        // Issue #1392 - disposable instances resolved to satisfy a startable should be
        // disposed when the startable's Start() method throws.
        var dependency = new DisposableDependency();
        var builder = new ContainerBuilder();
        builder.RegisterInstance(dependency);
        builder.RegisterType<ThrowingStartable>().As<IStartable>().SingleInstance();

        Assert.Throws<DependencyResolutionException>(() => builder.Build());

        Assert.True(dependency.IsDisposed);
    }

    [Fact]
    public void IgnoreStartableOptionSkipsStartablesInChildScope()
    {
        var startable = new Startable();
        var builder = new ContainerBuilder();
        var container = builder.Build(ContainerBuildOptions.IgnoreStartableComponents);
        using var scope = container.BeginLifetimeScope(b => b.RegisterInstance(startable).As<IStartable>());
        Assert.False(startable.StartCount > 0);
    }

    [Fact]
    public void IgnoreStartableOptionSkipsStartablesInContainer()
    {
        var startable = new Startable();
        var builder = new ContainerBuilder();
        builder.RegisterInstance(startable).As<IStartable>();
        builder.Build(ContainerBuildOptions.IgnoreStartableComponents);
        Assert.False(startable.StartCount > 0);
    }

    [Fact]
    public void StartableCanCreateChildScopeDuringStart()
    {
        // Issue #916
        var builder = new ContainerBuilder();
        builder.RegisterType<StartableCreatesLifetimeScope>().As<IStartable>().SingleInstance();

        // Assert.DoesNotThrow, basically.
        var container = builder.Build();
        Assert.NotNull(container);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StartableComponentsStartInDependencyOrder(bool ignoreStartableComponents)
    {
        var builder = new ContainerBuilder();

        builder.RegisterType<StartableTakesDependency>().AsSelf()
            .SingleInstance().As<IStartable>();

        builder.RegisterType<ComponentTakesStartableDependency>()
            .WithParameter("expectStarted", !ignoreStartableComponents)
            .AsSelf()
            .As<IStartable>();

        var container = builder.Build(ignoreStartableComponents ? ContainerBuildOptions.IgnoreStartableComponents : ContainerBuildOptions.None);
        container.Resolve<ComponentTakesStartableDependency>();
    }

    [Fact]
    public void StartableComponentsStartedWhenContainerBuilt()
    {
        var startable = new Startable();
        var builder = new ContainerBuilder();
        builder.RegisterInstance(startable).As<IStartable>();
        builder.Build();
        Assert.True(startable.StartCount > 0);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void StartableDependingOnAutoActivateComponentIsNotStartedTwice(bool isSingleton)
    {
        var builder = new ContainerBuilder();
        var expectedStartCount = isSingleton ? 1 : 2;
        var dependencyRegistration = builder.RegisterType<StartableDependency>().As<IStartableDependency>().AutoActivate();
        if (isSingleton)
        {
            dependencyRegistration.SingleInstance();
        }

        builder.RegisterType<StartableTakesDependency>().AsSelf().As<IStartable>();

        StartableDependency.Count = 0;
        builder.Build();
        Assert.Equal(expectedStartCount, StartableDependency.Count);
    }

    private class ComponentTakesStartableDependency : IStartable
    {
        public ComponentTakesStartableDependency(StartableTakesDependency dependency, bool expectStarted)
        {
            Assert.Equal(expectStarted, dependency.WasStarted);
        }

        public void Start()
        {
        }
    }

    private class Startable : IStartable
    {
        public int StartCount
        {
            get; private set;
        }

        public void Start()
        {
            StartCount++;
        }
    }

    // Issue #916
    private class StartableCreatesLifetimeScope : IStartable
    {
        private readonly ILifetimeScope _scope;

        public StartableCreatesLifetimeScope(ILifetimeScope scope)
        {
            _scope = scope;
        }

        public void Start()
        {
            using (var nested = _scope.BeginLifetimeScope("tag", b => { }))
            {
                // Intentionally empty - testing scope creation during Start.
            }

            using (var nested = _scope.BeginLifetimeScope(b => { }))
            {
                // Intentionally empty - testing scope creation during Start.
            }

            using (var nested = _scope.BeginLifetimeScope("tag"))
            {
                // Intentionally empty - testing scope creation during Start.
            }

            using (var nested = _scope.BeginLifetimeScope())
            {
                // Intentionally empty - testing scope creation during Start.
            }
        }
    }

    private class StartableDependency : IStartableDependency
    {
        public StartableDependency()
        {
            Count++;
        }

        public static int Count
        {
            get; set;
        }
    }

    private class StartableTakesDependency : IStartable
    {
        public StartableTakesDependency(IStartableDependency[] dependencies)
        {
        }

        public bool WasStarted
        {
            get; private set;
        }

        public void Start()
        {
            WasStarted = true;
        }
    }

    private class DisposableDependency : IDisposable
    {
        public bool IsDisposed
        {
            get; private set;
        }

        public void Dispose()
        {
            IsDisposed = true;
        }
    }

    private class ThrowingStartable : IStartable
    {
        public ThrowingStartable(DisposableDependency dependency)
        {
        }

        public void Start()
        {
            throw new InvalidOperationException("Startable failed.");
        }
    }
}
