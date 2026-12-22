// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Resolving.Pipeline;
using Autofac.Features.Decorators;
using Autofac.Features.Metadata;
using Autofac.Features.OwnedInstances;

namespace Autofac.Specification.Test.Decorators;

public class DecoratorTests
{
    private const string DecoratorMetadataKey = "decorator-metadata";

    private interface IDecoratedService : IService
    {
        IDecoratedService Decorated
        {
            get;
        }
    }

    private interface IDecoratorWithContext
    {
        IDecoratorContext Context
        {
            get;
        }
    }

    private interface IDecoratorWithParameter
    {
        string Parameter
        {
            get;
        }
    }

    private interface IService
    {
    }

    private interface ISomeOtherService
    {
    }

    [Fact]
    public void ActivatedHandlersBelowADecoratedServiceRunAfterTheWholeResolve()
    {
        // Issue #1361
        var events = new List<string>();
        var builder = new ContainerBuilder();
        builder.RegisterType<ConsumerOfDecoratedService>()
            .OnActivating(_ => events.Add("Consumer activating"));
        builder.RegisterType<ImplementorWithDependency>().As<IDecoratedService>();
        builder.RegisterType<DecoratedServiceDependency>()
            .OnActivated(_ => events.Add("Dependency activated"));
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        using var container = builder.Build();

        container.Resolve<ConsumerOfDecoratedService>();

        Assert.Equal(new[] { "Consumer activating", "Dependency activated" }, events);
    }

    [Fact]
    public void CanApplyDecoratorConditionallyAtRuntime()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>(context => context.AppliedDecorators.Any());
        builder.RegisterDecorator<DecoratorB, IDecoratedService>();
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorB>(instance);
        Assert.IsType<ImplementorA>(instance.Decorated);
    }

    [Fact]
    public void CanApplyDecoratorConditionallyUsingWithCondition()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>()
            .WithCondition(context => context.AppliedDecorators.Any());
        builder.RegisterDecorator<DecoratorB, IDecoratedService>();
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorB>(instance);
        Assert.IsType<ImplementorA>(instance.Decorated);
    }

    [Fact]
    public void CanInjectDecoratorContextAsSnapshot()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        builder.RegisterDecorator<DecoratorB, IDecoratedService>();
        builder.RegisterDecorator<DecoratorWithContextA, IDecoratedService>();
        builder.RegisterDecorator<DecoratorWithContextB, IDecoratedService>();
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        var contextB = ((IDecoratorWithContext)instance).Context;
        Assert.Equal(typeof(IDecoratedService), contextB.ServiceType);
        Assert.Equal(typeof(ImplementorA), contextB.ImplementationType);
        Assert.IsType<DecoratorWithContextA>(contextB.CurrentInstance);
        Assert.Collection(
            contextB.AppliedDecorators,
            item => Assert.IsType<DecoratorA>(item),
            item => Assert.IsType<DecoratorB>(item),
            item => Assert.IsType<DecoratorWithContextA>(item));
        Assert.Collection(
            contextB.AppliedDecoratorTypes,
            item => Assert.Equal(typeof(DecoratorA), item),
            item => Assert.Equal(typeof(DecoratorB), item),
            item => Assert.Equal(typeof(DecoratorWithContextA), item));

        var contextA = ((IDecoratorWithContext)instance.Decorated).Context;
        Assert.Equal(typeof(IDecoratedService), contextA.ServiceType);
        Assert.Equal(typeof(ImplementorA), contextA.ImplementationType);
        Assert.IsType<DecoratorB>(contextA.CurrentInstance);
        Assert.Collection(
            contextA.AppliedDecorators,
            item => Assert.IsType<DecoratorA>(item),
            item => Assert.IsType<DecoratorB>(item));
        Assert.Collection(
            contextA.AppliedDecoratorTypes,
            item => Assert.Equal(typeof(DecoratorA), item),
            item => Assert.Equal(typeof(DecoratorB), item));
    }

    [Fact]
    public void CanResolveDecoratorWithFunc()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var factory = container.Resolve<Func<IDecoratedService>>();

        var decoratedService = factory();
        Assert.IsType<DecoratorA>(decoratedService);
        Assert.IsType<ImplementorA>(decoratedService.Decorated);
    }

    [Fact]
    public void CanResolveDecoratorWithLazy()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var lazy = container.Resolve<Lazy<IDecoratedService>>();

        var decoratedService = lazy.Value;
        Assert.IsType<DecoratorA>(decoratedService);
        Assert.IsType<ImplementorA>(decoratedService.Decorated);
    }

    [Fact]
    public void CanResolveDecoratorWithLazyWithMetadata()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>().WithMetadata("A", 123);
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var meta = container.Resolve<Lazy<IDecoratedService, MyMetadata>>();

        var decoratedService = meta.Value;
        Assert.IsType<DecoratorA>(decoratedService);
        Assert.IsType<ImplementorA>(decoratedService.Decorated);
        Assert.Equal(123, meta.Metadata.A);
    }

    [Fact]
    public void CanResolveDecoratorWithMeta()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>().WithMetadata("A", 123);
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var meta = container.Resolve<Meta<IDecoratedService>>();

        var decoratedService = meta.Value;
        Assert.IsType<DecoratorA>(decoratedService);
        Assert.IsType<ImplementorA>(decoratedService.Decorated);
        Assert.Equal(123, meta.Metadata["A"]);
    }

    [Fact]
    public void CanResolveDecoratorWithOwned()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var meta = container.Resolve<Owned<IDecoratedService>>();

        var decoratedService = meta.Value;
        Assert.IsType<DecoratorA>(decoratedService);
        Assert.IsType<ImplementorA>(decoratedService.Decorated);
    }

    [Fact]
    public void CanResolveDecoratorWithStronglyTypedMeta()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>().WithMetadata("A", 123);
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var meta = container.Resolve<Meta<IDecoratedService, MyMetadata>>();

        var decoratedService = meta.Value;
        Assert.IsType<DecoratorA>(decoratedService);
        Assert.IsType<ImplementorA>(decoratedService.Decorated);
        Assert.Equal(123, meta.Metadata.A);
    }

    [Fact]
    public void CanResolveMultipleDecoratedServices()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterType<ImplementorB>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var services = container.Resolve<IEnumerable<IDecoratedService>>();

        Assert.Collection(
            services,
            s =>
            {
                Assert.IsType<DecoratorA>(s);
                Assert.IsType<ImplementorA>(s.Decorated);
            },
            s =>
            {
                Assert.IsType<DecoratorA>(s);
                Assert.IsType<ImplementorB>(s.Decorated);
            });
    }

    [Fact]
    public void CanResolveMultipleDecoratedServicesInstancePerLifetimeScope()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterType<ImplementorB>().As<IDecoratedService>().InstancePerLifetimeScope();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        IDecoratedService[] innerServices;

        using (var innerScope = container.BeginLifetimeScope())
        {
            innerServices = innerScope.Resolve<IEnumerable<IDecoratedService>>().ToArray();
            Assert.Collection(
                innerServices,
                s =>
                {
                    Assert.IsType<DecoratorA>(s);
                    Assert.IsType<ImplementorA>(s.Decorated);
                },
                s =>
                {
                    Assert.IsType<DecoratorA>(s);
                    Assert.IsType<ImplementorB>(s.Decorated);
                });
        }

        var outerServices = container.Resolve<IEnumerable<IDecoratedService>>().ToArray();
        Assert.Collection(
            outerServices,
            s =>
            {
                Assert.IsType<DecoratorA>(s);
                Assert.IsType<ImplementorA>(s.Decorated);
                Assert.NotSame(innerServices[0], s); // instance per dependency
            },
            s =>
            {
                Assert.IsType<DecoratorA>(s);
                Assert.IsType<ImplementorB>(s.Decorated);
                Assert.NotSame(innerServices[1], s); // instance per lifetime scope
            });

        var outerServices2 = container.Resolve<IEnumerable<IDecoratedService>>().ToArray();
        Assert.Collection(
            outerServices2,
            s =>
            {
                Assert.IsType<DecoratorA>(s);
                Assert.IsType<ImplementorA>(s.Decorated);
                Assert.NotSame(outerServices[0], s); // instance per dependency
            },
            s =>
            {
                Assert.IsType<DecoratorA>(s);
                Assert.IsType<ImplementorB>(s.Decorated);
                Assert.Same(outerServices[1], s); // instance per lifetime scope
            });
    }

    [Fact]
    public void CanResolveMultipleDecoratedServicesSingleInstance()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>().SingleInstance();
        builder.RegisterType<ImplementorB>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var services = container.Resolve<IEnumerable<IDecoratedService>>().ToArray();

        Assert.Collection(
            services,
            s =>
            {
                Assert.IsType<DecoratorA>(s);
                Assert.IsType<ImplementorA>(s.Decorated);
            },
            s =>
            {
                Assert.IsType<DecoratorA>(s);
                Assert.IsType<ImplementorB>(s.Decorated);
            });

        var services2 = container.Resolve<IEnumerable<IDecoratedService>>().ToArray();
        Assert.Collection(
            services2,
            s =>
            {
                Assert.IsType<DecoratorA>(s);
                Assert.IsType<ImplementorA>(s.Decorated);
                Assert.Same(services[0], s); // single instance
            },
            s =>
            {
                Assert.IsType<DecoratorA>(s);
                Assert.IsType<ImplementorB>(s.Decorated);
                Assert.NotSame(services[1], s); // instance per dependency
            });
    }

    [Fact]
    public void CanResolveMultipleDecoratedServicesThenLatestService()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterType<ImplementorB>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var services = container.Resolve<IEnumerable<IDecoratedService>>();

        Assert.Collection(
            services,
            s =>
            {
                Assert.IsType<DecoratorA>(s);
                Assert.IsType<ImplementorA>(s.Decorated);
            },
            s =>
            {
                Assert.IsType<DecoratorA>(s);
                Assert.IsType<ImplementorB>(s.Decorated);
            });

        var service = container.Resolve<IDecoratedService>();
        Assert.IsType<DecoratorA>(service);
        Assert.IsType<ImplementorB>(service.Decorated);
    }

    [Fact]
    public void CanResolveMultipleDecoratedServicesThenLatestServiceWithSingleInstance()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>().SingleInstance();
        builder.RegisterType<ImplementorB>().As<IDecoratedService>().SingleInstance();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var services = container.Resolve<IEnumerable<IDecoratedService>>();

        Assert.Collection(
            services,
            s =>
            {
                Assert.IsType<DecoratorA>(s);
                Assert.IsType<ImplementorA>(s.Decorated);
            },
            s =>
            {
                Assert.IsType<DecoratorA>(s);
                Assert.IsType<ImplementorB>(s.Decorated);
            });

        var service = container.Resolve<IDecoratedService>();
        Assert.IsType<DecoratorA>(service);
        Assert.IsType<ImplementorB>(service.Decorated);
    }

    [Fact]
    public void CanResolveMultipleDecoratedServicesWithMultipleDecorators()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterType<ImplementorB>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        builder.RegisterDecorator<DecoratorB, IDecoratedService>();
        var container = builder.Build();

        var services = container.Resolve<IEnumerable<IDecoratedService>>();

        Assert.Collection(
            services,
            s =>
            {
                Assert.IsType<DecoratorB>(s);
                Assert.IsType<DecoratorA>(s.Decorated);
                Assert.IsType<ImplementorA>(s.Decorated.Decorated);
            },
            s =>
            {
                Assert.IsType<DecoratorB>(s);
                Assert.IsType<DecoratorA>(s.Decorated);
                Assert.IsType<ImplementorB>(s.Decorated.Decorated);
            });
    }

    [Fact]
    public void CanResolveMultipleDecoratedServicesWithMultipleDecoratorsInstancePerLifetimeScope()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterType<ImplementorB>().As<IDecoratedService>().InstancePerLifetimeScope();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        builder.RegisterDecorator<DecoratorB, IDecoratedService>();
        var container = builder.Build();

        IDecoratedService[] innerServices;

        using (var innerScope = container.BeginLifetimeScope())
        {
            innerServices = innerScope.Resolve<IEnumerable<IDecoratedService>>().ToArray();
            Assert.Collection(
                innerServices,
                s =>
                {
                    Assert.IsType<DecoratorB>(s);
                    Assert.IsType<DecoratorA>(s.Decorated);
                    Assert.IsType<ImplementorA>(s.Decorated.Decorated);
                },
                s =>
                {
                    Assert.IsType<DecoratorB>(s);
                    Assert.IsType<DecoratorA>(s.Decorated);
                    Assert.IsType<ImplementorB>(s.Decorated.Decorated);
                });
        }

        var outerServices = container.Resolve<IEnumerable<IDecoratedService>>().ToArray();
        Assert.Collection(
            outerServices,
            s =>
            {
                Assert.IsType<DecoratorB>(s);
                Assert.IsType<DecoratorA>(s.Decorated);
                Assert.IsType<ImplementorA>(s.Decorated.Decorated);
                Assert.NotSame(innerServices[0], s); // instance per dependency
            },
            s =>
            {
                Assert.IsType<DecoratorB>(s);
                Assert.IsType<DecoratorA>(s.Decorated);
                Assert.IsType<ImplementorB>(s.Decorated.Decorated);
                Assert.NotSame(innerServices[1], s); // instance per lifetime scope
            });

        var outerServices2 = container.Resolve<IEnumerable<IDecoratedService>>().ToArray();
        Assert.Collection(
            outerServices2,
            s =>
            {
                Assert.IsType<DecoratorB>(s);
                Assert.IsType<DecoratorA>(s.Decorated);
                Assert.IsType<ImplementorA>(s.Decorated.Decorated);
                Assert.NotSame(outerServices[0], s); // instance per dependency
            },
            s =>
            {
                Assert.IsType<DecoratorB>(s);
                Assert.IsType<DecoratorA>(s.Decorated);
                Assert.IsType<ImplementorB>(s.Decorated.Decorated);
                Assert.Same(outerServices[1], s); // instance per lifetime scope
            });
    }

    [Fact]
    public void CanResolveMultipleDecoratedServicesWithMultipleDecoratorsSingleInstance()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>().SingleInstance();
        builder.RegisterType<ImplementorB>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        builder.RegisterDecorator<DecoratorB, IDecoratedService>();
        var container = builder.Build();

        var services = container.Resolve<IEnumerable<IDecoratedService>>().ToArray();

        Assert.Collection(
            services,
            s =>
            {
                Assert.IsType<DecoratorB>(s);
                Assert.IsType<DecoratorA>(s.Decorated);
                Assert.IsType<ImplementorA>(s.Decorated.Decorated);
            },
            s =>
            {
                Assert.IsType<DecoratorB>(s);
                Assert.IsType<DecoratorA>(s.Decorated);
                Assert.IsType<ImplementorB>(s.Decorated.Decorated);
            });

        var services2 = container.Resolve<IEnumerable<IDecoratedService>>().ToArray();
        Assert.Collection(
            services2,
            s =>
            {
                Assert.IsType<DecoratorB>(s);
                Assert.IsType<DecoratorA>(s.Decorated);
                Assert.IsType<ImplementorA>(s.Decorated.Decorated);
                Assert.Same(services[0], s); // single instance
            },
            s =>
            {
                Assert.IsType<DecoratorB>(s);
                Assert.IsType<DecoratorA>(s.Decorated);
                Assert.IsType<ImplementorB>(s.Decorated.Decorated);
                Assert.NotSame(services[1], s); // instance per dependency
            });
    }

    [Fact]
    public void CanResolveMultipleDecoratedServicesWithMultipleDecoratorsThenLatestService()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterType<ImplementorB>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        builder.RegisterDecorator<DecoratorB, IDecoratedService>();
        var container = builder.Build();

        var services = container.Resolve<IEnumerable<IDecoratedService>>();

        Assert.Collection(
            services,
            s =>
            {
                Assert.IsType<DecoratorB>(s);
                Assert.IsType<DecoratorA>(s.Decorated);
                Assert.IsType<ImplementorA>(s.Decorated.Decorated);
            },
            s =>
            {
                Assert.IsType<DecoratorB>(s);
                Assert.IsType<DecoratorA>(s.Decorated);
                Assert.IsType<ImplementorB>(s.Decorated.Decorated);
            });

        var service = container.Resolve<IDecoratedService>();
        Assert.IsType<DecoratorB>(service);
        Assert.IsType<DecoratorA>(service.Decorated);
        Assert.IsType<ImplementorB>(service.Decorated.Decorated);
    }

    [Fact]
    public void CircularPropertyDependencyBelowADecoratedServiceIsAllowed()
    {
        // Issue #1361
        var builder = new ContainerBuilder();
        builder.RegisterType<ConsumerOfDecoratedService>().SingleInstance();
        builder.RegisterType<ImplementorWithDependency>().As<IDecoratedService>();
        builder.RegisterType<DecoratedServiceDependency>()
            .SingleInstance()
            .PropertiesAutowired(PropertyWiringOptions.AllowCircularDependencies);
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        using var container = builder.Build();

        var consumer = container.Resolve<ConsumerOfDecoratedService>();

        var implementor = Assert.IsType<ImplementorWithDependency>(consumer.Service.Decorated);
        Assert.Same(consumer, implementor.Dependency.Consumer);
    }

    [Fact]
    public void ConditionCanBeCombinedWithTheConditionPassedToRegisterDecorator()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterType<ImplementorB>().As<IDecoratedService>();
        var decorator = builder.RegisterDecorator<DecoratorA, IDecoratedService>(context => context.ImplementationType == typeof(ImplementorA));
        var registered = decorator.Condition!;
        decorator.Condition = context => registered(context) && !context.AppliedDecorators.Any();
        var container = builder.Build();

        var instances = container.Resolve<IEnumerable<IDecoratedService>>().ToArray();

        Assert.IsType<DecoratorA>(instances[0]);
        Assert.IsType<ImplementorB>(instances[1]);
    }

    [Fact]
    public void ConditionSetToNullAppliesTheDecoratorAlways()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>(_ => false).Condition = null;
        var container = builder.Build();

        Assert.IsType<DecoratorA>(container.Resolve<IDecoratedService>());
    }

    [Fact]
    public void DecoratedRegistrationCanIncludeImplementationType()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>().AsSelf();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        Assert.IsType<ImplementorA>(container.Resolve<ImplementorA>());
    }

    [Fact]
    public void DecoratorAndDecoratedBothDisposedWhenInstancePerDependency()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<DisposableImplementor>().
            As<IDecoratedService>()
            .InstancePerDependency();
        builder.RegisterDecorator<DisposableDecorator, IDecoratedService>();
        var container = builder.Build();

        DisposableDecorator decorator;
        DisposableImplementor decorated;

        using (var scope = container.BeginLifetimeScope())
        {
            var instance = scope.Resolve<IDecoratedService>();
            decorator = (DisposableDecorator)instance;
            decorated = (DisposableImplementor)instance.Decorated;
        }

        Assert.Equal(1, decorator.DisposeCallCount);
        Assert.Equal(1, decorated.DisposeCallCount);
    }

    [Fact]
    public void DecoratorAndDecoratedBothDisposedWhenInstancePerLifetimeScope()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<DisposableImplementor>()
            .As<IDecoratedService>()
            .InstancePerLifetimeScope();
        builder.RegisterDecorator<DisposableDecorator, IDecoratedService>();
        var container = builder.Build();

        DisposableDecorator decorator;
        DisposableImplementor decorated;

        using (var scope = container.BeginLifetimeScope())
        {
            var instance = scope.Resolve<IDecoratedService>();
            decorator = (DisposableDecorator)instance;
            decorated = (DisposableImplementor)instance.Decorated;
        }

        var instance2 = container.Resolve<IDecoratedService>();
        Assert.NotSame(decorator, instance2);

        Assert.Equal(1, decorator.DisposeCallCount);
        Assert.Equal(1, decorated.DisposeCallCount);
    }

    [Fact]
    public void DecoratorAndDecoratedBothDisposedWhenInstancePerMatchingLifetimeScope()
    {
        const string Tag = "foo";

        var builder = new ContainerBuilder();

        builder.RegisterType<DisposableImplementor>()
            .As<IDecoratedService>()
            .InstancePerMatchingLifetimeScope(Tag);
        builder.RegisterDecorator<DisposableDecorator, IDecoratedService>();
        var container = builder.Build();

        DisposableDecorator decorator;
        DisposableImplementor decorated;

        using (var scope = container.BeginLifetimeScope(Tag))
        {
            var instance = scope.Resolve<IDecoratedService>();
            decorator = (DisposableDecorator)instance;
            decorated = (DisposableImplementor)instance.Decorated;

            DisposableDecorator decorator2;
            DisposableImplementor decorated2;

            using (var scope2 = scope.BeginLifetimeScope())
            {
                var instance2 = scope2.Resolve<IDecoratedService>();
                decorator2 = (DisposableDecorator)instance2;
                decorated2 = (DisposableImplementor)instance2.Decorated;
            }

            Assert.Equal(0, decorator2.DisposeCallCount);
            Assert.Equal(0, decorated2.DisposeCallCount);
        }

        Assert.Equal(1, decorator.DisposeCallCount);
        Assert.Equal(1, decorated.DisposeCallCount);
    }

    [Fact]
    public void DecoratorAndDecoratedBothDisposedWhenSingleInstance()
    {
        var builder = new ContainerBuilder();

        builder.RegisterType<DisposableImplementor>()
            .As<IDecoratedService>()
            .SingleInstance();
        builder.RegisterDecorator<DisposableDecorator, IDecoratedService>();
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();
        container.Dispose();

        var decorator = (DisposableDecorator)instance;
        var decorated = (DisposableImplementor)instance.Decorated;

        Assert.Equal(1, decorator.DisposeCallCount);
        Assert.Equal(1, decorated.DisposeCallCount);
    }

    [Fact]
    public void DecoratorAppliedOnlyOnceToComponentWithExternalRegistrySource()
    {
        // #965: A nested lifetime scope that has a registration lambda
        // causes the decorator to be applied twice - once for the container
        // level, and once for the scope level.
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var scope = container.BeginLifetimeScope(b => { });
        var service = scope.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorA>(service);
        Assert.IsType<ImplementorA>(service.Decorated);
    }

    [Fact]
    public void DecoratorCanBeAppliedToServiceRegisteredInChildLifetimeScope()
    {
        var builder = new ContainerBuilder();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var scope = container.BeginLifetimeScope(b => b.RegisterType<ImplementorA>().As<IDecoratedService>());
        var instance = scope.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorA>(instance);
        Assert.IsType<ImplementorA>(instance.Decorated);
    }

    [Fact]
    public void DecoratorCanBeAppliedTwice()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var service = container.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorA>(service);
        Assert.IsType<DecoratorA>(service.Decorated);
        Assert.IsType<ImplementorA>(service.Decorated.Decorated);
    }

    [Fact]
    public void DecoratorCanBeAppliedTwiceInChildLifetimeScope()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var scope = container.BeginLifetimeScope(b => b.RegisterDecorator<DecoratorA, IDecoratedService>());
        var scopeInstance = scope.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorA>(scopeInstance);
        Assert.IsType<DecoratorA>(scopeInstance.Decorated);
        Assert.IsType<ImplementorA>(scopeInstance.Decorated.Decorated);

        var rootInstance = container.Resolve<IDecoratedService>();
        Assert.IsType<DecoratorA>(rootInstance);
        Assert.IsType<ImplementorA>(rootInstance.Decorated);
    }

    [Fact]
    public void DecoratorCanBeAppliedTwiceIntentionallyWithExternalRegistrySource()
    {
        // #965: A nested lifetime scope that has a registration lambda
        // causes the decorator to be applied twice - once for the container
        // level, and once for the scope level.
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var scope = container.BeginLifetimeScope(b => { });
        var service = scope.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorA>(service);
        Assert.IsType<DecoratorA>(service.Decorated);
        Assert.IsType<ImplementorA>(service.Decorated.Decorated);
    }

    [Fact]
    public void DecoratorCanBeConfiguredAfterItIsRegistered()
    {
        var builder = new ContainerBuilder();
        var decorator = builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        decorator.WithCondition(_ => false);
        var container = builder.Build();

        Assert.IsType<ImplementorA>(container.Resolve<IDecoratedService>());
    }

    [Fact]
    public void DecoratorCanBeRegisteredInChildLifetimeScope()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        var container = builder.Build();

        var scope = container.BeginLifetimeScope(b => b.RegisterDecorator<DecoratorA, IDecoratedService>());

        var scopedInstance = scope.Resolve<IDecoratedService>();
        Assert.IsType<DecoratorA>(scopedInstance);
        Assert.IsType<ImplementorA>(scopedInstance.Decorated);

        var rootInstance = container.Resolve<IDecoratedService>();
        Assert.IsType<ImplementorA>(rootInstance);
    }

    [Fact]
    public void DecoratorConditionalFunctionCanResolveFromContext()
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance(new ConditionalShouldDecorate { ShouldDecorate = true });
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>(context => context.Resolve<ConditionalShouldDecorate>().ShouldDecorate);

        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorA>(instance);
        Assert.IsType<ImplementorA>(instance.Decorated);
    }

    [Fact]
    public void DecoratorConditionalFunctionThrowsCircularDependencyErrorOnResolveSelf()
    {
        var builder = new ContainerBuilder();
        builder.RegisterInstance(new ConditionalShouldDecorate { ShouldDecorate = true });
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>(context =>
        {
            // Can't do this; circular reference.
            context.Resolve<IDecoratedService>();
            return true;
        });

        var container = builder.Build();

        Assert.Throws<DependencyResolutionException>(() => container.Resolve<IDecoratedService>());
    }

    [Fact]
    public void DecoratorInheritsDecoratedLifetimeWhenInstancePerDependency()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>().InstancePerDependency();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();

        var container = builder.Build();

        var first = container.Resolve<IDecoratedService>();
        var second = container.Resolve<IDecoratedService>();
        Assert.NotSame(first, second);

        using (var scope = container.BeginLifetimeScope())
        {
            var third = scope.Resolve<IDecoratedService>();
            Assert.NotSame(first, third);
            Assert.NotSame(second, third);
        }
    }

    [Fact]
    public void DecoratorInheritsDecoratedLifetimeWhenInstancePerLifetimeScope()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>().InstancePerLifetimeScope();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();

        var container = builder.Build();

        var first = container.Resolve<IDecoratedService>();
        var second = container.Resolve<IDecoratedService>();
        Assert.Same(first, second);

        using (var scope = container.BeginLifetimeScope())
        {
            var third = scope.Resolve<IDecoratedService>();
            Assert.NotSame(first, third);

            var forth = scope.Resolve<IDecoratedService>();
            Assert.Same(third, forth);
        }
    }

    [Fact]
    public void DecoratorInheritsDecoratedLifetimeWhenInstancePerMatchingLifetimeScope()
    {
        const string Tag = "foo";

        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>()
            .As<IDecoratedService>()
            .InstancePerMatchingLifetimeScope(Tag);
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();

        var container = builder.Build();

        using (var scope = container.BeginLifetimeScope(Tag))
        {
            var first = scope.Resolve<IDecoratedService>();
            var second = scope.Resolve<IDecoratedService>();
            Assert.Same(first, second);

            using (var scope2 = scope.BeginLifetimeScope())
            {
                var third = scope2.Resolve<IDecoratedService>();
                Assert.Same(second, third);
            }
        }
    }

    [Fact]
    public void DecoratorInheritsDecoratedLifetimeWhenSingleInstance()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>().SingleInstance();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();

        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();
        Assert.Same(instance, container.Resolve<IDecoratedService>());

        using (var scope = container.BeginLifetimeScope())
        {
            Assert.Same(instance, scope.Resolve<IDecoratedService>());
        }
    }

    [Fact]
    public void DecoratorNotDisposedWhenDecoratedServiceIsExternallyOwned()
    {
        // #1402: A decorator wrapping an ExternallyOwned service should itself
        // not be disposed by the lifetime scope.
        var builder = new ContainerBuilder();
        builder.RegisterType<DisposableImplementor>()
            .As<IDecoratedService>()
            .ExternallyOwned();
        builder.RegisterDecorator<DisposableDecorator, IDecoratedService>();
        var container = builder.Build();

        DisposableDecorator decorator;
        DisposableImplementor decorated;

        using (var scope = container.BeginLifetimeScope())
        {
            var instance = scope.Resolve<IDecoratedService>();
            decorator = (DisposableDecorator)instance;
            decorated = (DisposableImplementor)instance.Decorated;
        }

        Assert.Equal(0, decorator.DisposeCallCount);
        Assert.Equal(0, decorated.DisposeCallCount);
    }

    [Fact]
    public void DecoratorRegisteredAsLambdaCanAcceptAdditionalParameters()
    {
        const string ParameterName = "parameter";
        const string ParameterValue = "ABC";

        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<IDecoratedService>((c, p, i) =>
        {
            var stringParameter = (string?)p
                .OfType<NamedParameter>()
                .FirstOrDefault(np => np.Name == ParameterName)?.Value ?? "";

            return new DecoratorWithParameter(i, stringParameter);
        });
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var parameter = new NamedParameter(ParameterName, ParameterValue);
        var instance = container.Resolve<IDecoratedService>(parameter);

        Assert.Equal(ParameterValue, ((DecoratorWithParameter)instance.Decorated).Parameter);
    }

    [Fact]
    public void DecoratorRegisteredAsLambdaCanBeResolved()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<IDecoratedService>((c, p, i) => new DecoratorA(i));
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorA>(instance);
        Assert.IsType<ImplementorA>(instance.Decorated);
    }

    [Fact]
    public void DecoratorRegisteredOnLambdaWithCast()
    {
        var builder = new ContainerBuilder();
        builder.Register(ctx => (IDecoratedService)new ImplementorA()).As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();
        var instance = container.Resolve<IDecoratedService>();
        Assert.IsType<DecoratorA>(instance);
    }

    [Fact]
    public void DecoratorRegistrationsGetAppliedInOrderAdded()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        builder.RegisterDecorator<DecoratorB, IDecoratedService>();
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorB>(instance);
        Assert.IsType<DecoratorA>(instance.Decorated);
        Assert.IsType<ImplementorA>(instance.Decorated.Decorated);

        builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorB, IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        container = builder.Build();

        instance = container.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorA>(instance);
        Assert.IsType<DecoratorB>(instance.Decorated);
        Assert.IsType<ImplementorA>(instance.Decorated.Decorated);
    }

    [Theory]
    [InlineData(typeof(IDecoratedService), typeof(ISomeOtherService))]
    [InlineData(typeof(ISomeOtherService), typeof(IDecoratedService))]
    public void DecoratorShouldBeAppliedRegardlessOfServiceOrder(Type firstService, Type secondService)
    {
        var builder = new ContainerBuilder();

        builder.RegisterType<ImplementorWithSomeOtherService>().As(firstService, secondService);
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorA>(instance);
        Assert.IsType<ImplementorWithSomeOtherService>(instance.Decorated);
    }

    [Fact]
    public void DecoratorsApplyToKeyedServices()
    {
        var builder = new ContainerBuilder();

        builder.RegisterType<ImplementorA>().Keyed<IDecoratedService>("service");
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var instance = container.ResolveKeyed<IDecoratedService>("service");

        Assert.IsType<DecoratorA>(instance);
        Assert.IsType<ImplementorA>(instance.Decorated);
    }

    [Fact]
    public void DecoratorsApplyToNamedAndDefaultServices()
    {
        // Issue #529, #880: Old decorator syntax failed if a component
        // being decorated was registered with both As<T>() and Named<T>().
        var builder = new ContainerBuilder();

        builder.RegisterType<ImplementorA>().As<IDecoratedService>().Named<IDecoratedService>("service");
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorA>(instance);
        Assert.IsType<ImplementorA>(instance.Decorated);
    }

    [Fact]
    public void GenericDecoratorAndDecoratedBothDisposedWhenOwnedByLifetimeScope()
    {
        // #1402 regression guard: open-generic decorator over a normally-owned
        // service must continue to be disposed along with the decorated instance.
        var builder = new ContainerBuilder();
        builder.RegisterGeneric(typeof(DisposableGenericComponent<>))
            .As(typeof(IDisposableGenericService<>));
        builder.RegisterGenericDecorator(typeof(DisposableGenericDecorator<>), typeof(IDisposableGenericService<>));
        var container = builder.Build();

        DisposableGenericDecorator<int> decorator;
        DisposableGenericComponent<int> decorated;

        using (var scope = container.BeginLifetimeScope())
        {
            var instance = scope.Resolve<IDisposableGenericService<int>>();
            decorator = (DisposableGenericDecorator<int>)instance;
            decorated = (DisposableGenericComponent<int>)decorator.Decorated;
        }

        Assert.Equal(1, decorator.DisposeCallCount);
        Assert.Equal(1, decorated.DisposeCallCount);
    }

    [Fact]
    public void GenericDecoratorNotDisposedWhenDecoratedServiceIsExternallyOwned()
    {
        // #1402: The open-generic decorator path also runs through the decorator
        // middleware, so an ExternallyOwned decorated component must prevent the
        // generic decorator from being disposed by the scope.
        var builder = new ContainerBuilder();
        builder.RegisterGeneric(typeof(DisposableGenericComponent<>))
            .As(typeof(IDisposableGenericService<>))
            .ExternallyOwned();
        builder.RegisterGenericDecorator(typeof(DisposableGenericDecorator<>), typeof(IDisposableGenericService<>));
        var container = builder.Build();

        DisposableGenericDecorator<int> decorator;
        DisposableGenericComponent<int> decorated;

        using (var scope = container.BeginLifetimeScope())
        {
            var instance = scope.Resolve<IDisposableGenericService<int>>();
            decorator = (DisposableGenericDecorator<int>)instance;
            decorated = (DisposableGenericComponent<int>)decorator.Decorated;
        }

        Assert.Equal(0, decorator.DisposeCallCount);
        Assert.Equal(0, decorated.DisposeCallCount);
    }

    [Fact]
    public void MetadataAddedAsASequenceIsVisibleOnTheDecoratorRegistration()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        var registrations = new List<IComponentRegistration>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>()
            .WithMetadata([new(DecoratorMetadataKey, "the-value")])
            .ConfigurePipeline(p => CaptureRegistration(p, registrations));
        var container = builder.Build();

        container.Resolve<IDecoratedService>();

        Assert.Equal("the-value", Assert.Single(registrations).Metadata[DecoratorMetadataKey]);
    }

    [Fact]
    public void MetadataIsVisibleOnTheDecoratorRegistration()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        var registrations = new List<IComponentRegistration>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>()
            .WithMetadata(DecoratorMetadataKey, "the-value")
            .ConfigurePipeline(p => CaptureRegistration(p, registrations));
        var container = builder.Build();

        container.Resolve<IDecoratedService>();

        Assert.Equal("the-value", Assert.Single(registrations).Metadata[DecoratorMetadataKey]);
    }

    [Fact]
    public void MetadataReplacedThroughTheMetadataPropertyIsVisibleOnTheDecoratorRegistration()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        var registrations = new List<IComponentRegistration>();
        var decorator = builder.RegisterDecorator<DecoratorA, IDecoratedService>()
            .WithMetadata(DecoratorMetadataKey, "first")
            .ConfigurePipeline(p => CaptureRegistration(p, registrations));
        decorator.Metadata[DecoratorMetadataKey] = decorator.Metadata[DecoratorMetadataKey] + "-second";
        var container = builder.Build();

        container.Resolve<IDecoratedService>();

        Assert.Equal("first-second", Assert.Single(registrations).Metadata[DecoratorMetadataKey]);
    }

    [Fact]
    public void OpenGenericCanBeDecoratedFromInsideAModuleDecoratorRegisteredFirst()
    {
        var builder = new ContainerBuilder();

        builder.RegisterModule(new MyModule(b => b.RegisterGenericDecorator(typeof(GenericDecorator<>), typeof(IGenericService<>))));

        builder.RegisterGeneric(typeof(GenericComponent<>)).As(typeof(IGenericService<>));

        var container = builder.Build();

        var instance = container.Resolve<IGenericService<int>>();

        Assert.IsType<GenericDecorator<int>>(instance);
        Assert.IsType<GenericComponent<int>>(((GenericDecorator<int>)instance).Decorated);
    }

    [Fact]
    public void OpenGenericCanBeDecoratedFromInsideAModuleDecoratorRegisteredSecond()
    {
        var builder = new ContainerBuilder();

        builder.RegisterGeneric(typeof(GenericComponent<>)).As(typeof(IGenericService<>));

        builder.RegisterModule(new MyModule(b => b.RegisterGenericDecorator(typeof(GenericDecorator<>), typeof(IGenericService<>))));

        var container = builder.Build();

        var instance = container.Resolve<IGenericService<int>>();

        Assert.IsType<GenericDecorator<int>>(instance);
        Assert.IsType<GenericComponent<int>>(((GenericDecorator<int>)instance).Decorated);
    }

    [Fact]
    public void OpenGenericInModuleCanBeDecoratedByDecoratorOutsideModuleWhereModuleRegisteredFirst()
    {
        var builder = new ContainerBuilder();

        builder.RegisterModule(new MyModule(b => b.RegisterGeneric(typeof(GenericComponent<>)).As(typeof(IGenericService<>))));

        builder.RegisterGenericDecorator(typeof(GenericDecorator<>), typeof(IGenericService<>));

        var container = builder.Build();

        var instance = container.Resolve<IGenericService<int>>();

        Assert.IsType<GenericDecorator<int>>(instance);
        Assert.IsType<GenericComponent<int>>(((GenericDecorator<int>)instance).Decorated);
    }

    [Fact]
    public void OpenGenericInModuleCanBeDecoratedByDecoratorOutsideModuleWhereModuleRegisteredSecond()
    {
        var builder = new ContainerBuilder();

        builder.RegisterGenericDecorator(typeof(GenericDecorator<>), typeof(IGenericService<>));

        builder.RegisterModule(new MyModule(b => b.RegisterGeneric(typeof(GenericComponent<>)).As(typeof(IGenericService<>))));

        var container = builder.Build();

        var instance = container.Resolve<IGenericService<int>>();

        Assert.IsType<GenericDecorator<int>>(instance);
        Assert.IsType<GenericComponent<int>>(((GenericDecorator<int>)instance).Decorated);
    }

    [Fact]
    public void ParametersArePassedThroughDecoratorChain()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorWithParameter, IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var parameter = new NamedParameter("parameter", "ABC");
        var instance = container.Resolve<IDecoratedService>(parameter);

        Assert.Equal("ABC", ((DecoratorWithParameter)instance.Decorated).Parameter);
    }

    [Fact]
    public void ParametersCanBeConfiguredOnDecoratedService()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorWithParameters>().As<IDecoratedService>().WithParameter("parameter", "ABC");
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        builder.RegisterDecorator<DecoratorB, IDecoratedService>();
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.Equal("ABC", ((ImplementorWithParameters)instance.Decorated.Decorated).Parameter);
    }

    [Fact]
    public void PassThroughDecoratorIsRecordedAsApplied()
    {
        // #1514 regression guard: a decorator that returns the instance it was
        // given was still applied, so it must continue to be recorded.
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<IDecoratedService>((c, p, i) => i);
        builder.RegisterDecorator<DecoratorWithContextA, IDecoratedService>();
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        var context = ((IDecoratorWithContext)instance).Context;
        Assert.IsType<ImplementorA>(context.CurrentInstance);
        Assert.Collection(context.AppliedDecoratorTypes, item => Assert.Equal(typeof(ImplementorA), item));
    }

    [Fact]
    public void PipelineMiddlewareOnTheInnermostDecoratorWrapsOnlyThatDecorator()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>()
            .ConfigurePipeline(WrapWithProxyStandIn);
        builder.RegisterDecorator<DecoratorB, IDecoratedService>();
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorB>(instance);
        Assert.IsType<ProxyStandIn>(instance.Decorated);
        Assert.IsType<DecoratorA>(instance.Decorated.Decorated);
    }

    [Fact]
    public void PipelineMiddlewareOnTheOutermostDecoratorWrapsEverything()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        builder.RegisterDecorator<DecoratorB, IDecoratedService>()
            .ConfigurePipeline(WrapWithProxyStandIn);
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<ProxyStandIn>(instance);
        Assert.IsType<DecoratorB>(instance.Decorated);
        Assert.IsType<DecoratorA>(instance.Decorated.Decorated);
    }

    [Fact]
    public void PipelineMiddlewareRunsAgainstTheDecoratorServiceAndRegistration()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        var services = new List<Service>();
        var registrations = new List<IComponentRegistration>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>()
            .ConfigurePipeline(p => p.Use(PipelinePhase.Activation, (ctx, next) =>
            {
                next(ctx);
                services.Add(ctx.Service);
                registrations.Add(ctx.Registration);
            }));
        var container = builder.Build();

        container.Resolve<IDecoratedService>();

        var decoratorService = Assert.IsType<DecoratorService>(Assert.Single(services));
        Assert.Equal(typeof(IDecoratedService), decoratorService.ServiceType);
        Assert.Equal(typeof(DecoratorA), Assert.Single(registrations).Activator.LimitType);
    }

    [Fact]
    public void PipelineMiddlewareWrapsADecoratorRegisteredByLambda()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<IDecoratedService>((c, p, i) => new DecoratorA(i))
            .ConfigurePipeline(WrapWithProxyStandIn);
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<ProxyStandIn>(instance);
        Assert.IsType<DecoratorA>(instance.Decorated);
    }

    [Fact]
    public void PipelineMiddlewareWrapsADecoratorRegisteredByType()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator(typeof(DecoratorA), typeof(IDecoratedService))
            .ConfigurePipeline(WrapWithProxyStandIn);
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<ProxyStandIn>(instance);
        Assert.IsType<DecoratorA>(instance.Decorated);
    }

    [Fact]
    public void PipelineMiddlewareWrapsTheDecoratorInstance()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>()
            .ConfigurePipeline(WrapWithProxyStandIn);
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<ProxyStandIn>(instance);
        Assert.IsType<DecoratorA>(instance.Decorated);
        Assert.IsType<ImplementorA>(instance.Decorated.Decorated);
    }

    [Fact]
    public void ResolvesDecoratedServiceWhenMultipleDecoratorRegistered()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        builder.RegisterDecorator<DecoratorB, IDecoratedService>();
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorB>(instance);
        Assert.IsType<DecoratorA>(instance.Decorated);
        Assert.IsType<ImplementorA>(instance.Decorated.Decorated);
    }

    [Fact]
    public void ResolvesDecoratedServiceWhenNoDecoratorsRegistered()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<ImplementorA>(instance);
    }

    [Fact]
    public void ResolvesDecoratedServiceWhenRegisteredWithoutGenericConstraint()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator(typeof(DecoratorA), typeof(IDecoratedService));
        builder.RegisterDecorator(typeof(DecoratorB), typeof(IDecoratedService));
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorB>(instance);
        Assert.IsType<DecoratorA>(instance.Decorated);
        Assert.IsType<ImplementorA>(instance.Decorated.Decorated);
    }

    [Fact]
    public void ResolvesDecoratedServiceWhenSingleDecoratorRegistered()
    {
        var builder = new ContainerBuilder();

        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorA>(instance);
        Assert.IsType<ImplementorA>(instance.Decorated);
    }

    [Fact]
    public void ResolvesDecoratedServiceWhenTargetHasOnActivatedHandlerOnInterface()
    {
        var activatedInstances = new List<object>();

        var builder = new ContainerBuilder();

        builder.RegisterType<ImplementorA>().AsSelf();
        builder.Register<IDecoratedService>(c => c.Resolve<ImplementorA>())
            .OnActivated(args => activatedInstances.Add(args.Instance));
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorA>(instance);
        Assert.IsType<ImplementorA>(instance.Decorated);

        Assert.Single(activatedInstances);
        Assert.IsType<ImplementorA>(activatedInstances[0]);
    }

    [Fact]
    public void ResolvesDecoratedServiceWhenTargetHasOnActivatedHandlerOnType()
    {
        var activatedInstances = new List<object>();

        var builder = new ContainerBuilder();

        builder.RegisterType<ImplementorA>().As<IDecoratedService>()
            .OnActivated(args => activatedInstances.Add(args.Instance));
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorA>(instance);
        Assert.IsType<ImplementorA>(instance.Decorated);

        Assert.Single(activatedInstances);
        Assert.IsType<ImplementorA>(activatedInstances[0]);
    }

    [Fact]
    public void ResolvesDecoratedServiceWhenTargetHasOnActivatingHandlerOnInterface()
    {
        var activatingInstances = new List<object>();

        var builder = new ContainerBuilder();

        builder.RegisterType<ImplementorA>().AsSelf();
        builder.Register<IDecoratedService>(c => c.Resolve<ImplementorA>())
            .OnActivating(args => activatingInstances.Add(args.Instance));
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorA>(instance);
        Assert.IsType<ImplementorA>(instance.Decorated);

        Assert.Single(activatingInstances);
        Assert.IsType<ImplementorA>(activatingInstances[0]);
    }

    [Fact]
    public void ResolvesDecoratedServiceWhenTargetHasOnActivatingHandlerOnType()
    {
        var activatingInstances = new List<object>();

        var builder = new ContainerBuilder();

        builder.RegisterType<ImplementorA>().As<IDecoratedService>()
            .OnActivating(args => activatingInstances.Add(args.Instance));
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorA>(instance);
        Assert.IsType<ImplementorA>(instance.Decorated);

        Assert.Single(activatingInstances);
        Assert.IsType<ImplementorA>(activatingInstances[0]);
    }

    [Fact]
    public void SkippedDecoratorBetweenAppliedDecoratorsIsNotRecordedAsApplied()
    {
        // #1514: Skipping a decorator between two applied ones must not record
        // the earlier decorator a second time.
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>();
        builder.RegisterDecorator<DecoratorB, IDecoratedService>(context => false);
        builder.RegisterDecorator<DecoratorWithContextA, IDecoratedService>();
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        var context = ((IDecoratorWithContext)instance).Context;
        Assert.IsType<DecoratorA>(context.CurrentInstance);
        Assert.Collection(context.AppliedDecorators, item => Assert.IsType<DecoratorA>(item));
        Assert.Collection(context.AppliedDecoratorTypes, item => Assert.Equal(typeof(DecoratorA), item));
    }

    [Fact]
    public void SkippedDecoratorIsNotRecordedAsApplied()
    {
        // #1514: A decorator whose condition is not met must not leave an entry
        // in the context, or the next decorator's condition sees one too many.
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>(context => false);
        builder.RegisterDecorator<DecoratorB, IDecoratedService>(context => !context.AppliedDecoratorTypes.Any());
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorB>(instance);
        Assert.IsType<ImplementorA>(instance.Decorated);
    }

    [Fact]
    public void StackedDecoratorsAllDisposedWhenDecoratedServiceOwnedByLifetimeScope()
    {
        // #1402 regression guard: stacked decorators over a normally-owned
        // service must continue to be disposed along with the decorated instance.
        var builder = new ContainerBuilder();
        builder.RegisterType<DisposableImplementor>()
            .As<IDecoratedService>();
        builder.RegisterDecorator<DisposableDecorator, IDecoratedService>();
        builder.RegisterDecorator<DisposableDecoratorB, IDecoratedService>();
        var container = builder.Build();

        DisposableDecoratorB outer;
        DisposableDecorator inner;
        DisposableImplementor decorated;

        using (var scope = container.BeginLifetimeScope())
        {
            var instance = scope.Resolve<IDecoratedService>();
            outer = (DisposableDecoratorB)instance;
            inner = (DisposableDecorator)outer.Decorated;
            decorated = (DisposableImplementor)inner.Decorated;
        }

        Assert.Equal(1, outer.DisposeCallCount);
        Assert.Equal(1, inner.DisposeCallCount);
        Assert.Equal(1, decorated.DisposeCallCount);
    }

    [Fact]
    public void StackedDecoratorsNotDisposedWhenDecoratedServiceIsExternallyOwned()
    {
        // #1402: When several decorators are stacked over an ExternallyOwned
        // service, the ownership of the underlying component governs the entire
        // chain - none of the decorators should be disposed by the scope.
        var builder = new ContainerBuilder();
        builder.RegisterType<DisposableImplementor>()
            .As<IDecoratedService>()
            .ExternallyOwned();
        builder.RegisterDecorator<DisposableDecorator, IDecoratedService>();
        builder.RegisterDecorator<DisposableDecoratorB, IDecoratedService>();
        var container = builder.Build();

        DisposableDecoratorB outer;
        DisposableDecorator inner;
        DisposableImplementor decorated;

        using (var scope = container.BeginLifetimeScope())
        {
            var instance = scope.Resolve<IDecoratedService>();
            outer = (DisposableDecoratorB)instance;
            inner = (DisposableDecorator)outer.Decorated;
            decorated = (DisposableImplementor)inner.Decorated;
        }

        Assert.Equal(0, outer.DisposeCallCount);
        Assert.Equal(0, inner.DisposeCallCount);
        Assert.Equal(0, decorated.DisposeCallCount);
    }

    [Fact]
    public void StartableTypesCanBeDecorated()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<StartableImplementation>()
            .As<IStartable>()
            .SingleInstance();
        builder.RegisterDecorator<StartableDecorator, IStartable>();
        var container = builder.Build();

        var startable = container.Resolve<IStartable>();
        var decorated = Assert.IsType<StartableDecorator>(startable);
        var implementation = Assert.IsType<StartableImplementation>(decorated.Decorated);
        Assert.True(implementation.Started);
    }

    [Fact]
    public void WithConditionReceivesTheDecoratorContext()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        var contexts = new List<IDecoratorContext>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>()
            .WithCondition(context =>
            {
                contexts.Add(context);
                return true;
            });
        var container = builder.Build();

        container.Resolve<IDecoratedService>();

        var context = Assert.Single(contexts);
        Assert.Equal(typeof(IDecoratedService), context.ServiceType);
        Assert.Equal(typeof(ImplementorA), context.ImplementationType);
    }

    [Fact]
    public void WithConditionReplacesTheConditionPassedToRegisterDecorator()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<ImplementorA>().As<IDecoratedService>();
        builder.RegisterDecorator<DecoratorA, IDecoratedService>(_ => false)
            .WithCondition(_ => true);
        var container = builder.Build();

        var instance = container.Resolve<IDecoratedService>();

        Assert.IsType<DecoratorA>(instance);
        Assert.IsType<ImplementorA>(instance.Decorated);
    }

    private static void CaptureRegistration(IResolvePipelineBuilder pipeline, List<IComponentRegistration> registrations)
    {
        pipeline.Use(PipelinePhase.Activation, (ctx, next) =>
        {
            next(ctx);
            registrations.Add(ctx.Registration);
        });
    }

    /// <summary>
    /// Adds middleware that replaces the activated instance with a wrapper, in the same place in
    /// the pipeline an interception integration would use.
    /// </summary>
    /// <param name="pipeline">The decorator registration's pipeline builder.</param>
    private static void WrapWithProxyStandIn(IResolvePipelineBuilder pipeline)
    {
        pipeline.Use(PipelinePhase.Activation, MiddlewareInsertionMode.StartOfPhase, (ctx, next) =>
        {
            next(ctx);

            ctx.Instance = new ProxyStandIn((IDecoratedService)ctx.Instance!);
        });
    }

    private class MyMetadata
    {
        public int A
        {
            get; set;
        }
    }

    private class ConsumerOfDecoratedService
    {
        public ConsumerOfDecoratedService(IDecoratedService service)
        {
            Service = service;
        }

        public IDecoratedService Service
        {
            get;
        }
    }

    private class DecoratedServiceDependency
    {
        public ConsumerOfDecoratedService? Consumer
        {
            get; set;
        }
    }

    private abstract class Decorator : IDecoratedService
    {
        protected Decorator(IDecoratedService decorated)
        {
            Decorated = decorated;
        }

        public IDecoratedService Decorated
        {
            get;
        }
    }

    private class DecoratorA : Decorator
    {
        public DecoratorA(IDecoratedService decorated)
            : base(decorated)
        {
        }
    }

    private class DecoratorB : Decorator
    {
        public DecoratorB(IDecoratedService decorated)
            : base(decorated)
        {
        }
    }

    /// <summary>
    /// Stands in for the proxy an interception integration would put around an activated instance.
    /// </summary>
    private class ProxyStandIn : Decorator
    {
        public ProxyStandIn(IDecoratedService decorated)
            : base(decorated)
        {
        }
    }

    private class DecoratorWithContextA : Decorator, IDecoratorWithContext
    {
        public DecoratorWithContextA(IDecoratedService decorated, IDecoratorContext context)
            : base(decorated)
        {
            Context = context;
        }

        public IDecoratorContext Context
        {
            get;
        }
    }

    // ReSharper disable once ClassNeverInstantiated.Local
    private class DecoratorWithContextB : Decorator, IDecoratorWithContext
    {
        public DecoratorWithContextB(IDecoratedService decorated, IDecoratorContext context)
            : base(decorated)
        {
            Context = context;
        }

        public IDecoratorContext Context
        {
            get;
        }
    }

    private class DecoratorWithFunc : IDecoratedService
    {
        public DecoratorWithFunc(Func<IDecoratedService> decorated)
        {
            Decorated = decorated();
        }

        public IDecoratedService Decorated
        {
            get;
        }
    }

    private class DecoratorWithLazy : IDecoratedService
    {
        public DecoratorWithLazy(Lazy<IDecoratedService> decorated)
        {
            Decorated = decorated.Value;
        }

        public IDecoratedService Decorated
        {
            get;
        }
    }

    private class DecoratorWithParameter : Decorator, IDecoratorWithParameter
    {
        public DecoratorWithParameter(IDecoratedService decorated, string parameter)
            : base(decorated)
        {
            Parameter = parameter;
        }

        public string Parameter
        {
            get;
        }
    }

    // ReSharper disable once ClassNeverInstantiated.Local
    private sealed class DisposableDecorator : Decorator, IDisposable
    {
        public DisposableDecorator(IDecoratedService decorated)
            : base(decorated)
        {
        }

        public int DisposeCallCount
        {
            get; private set;
        }

        public void Dispose()
        {
            DisposeCallCount++;
        }
    }

    // ReSharper disable once ClassNeverInstantiated.Local
    private sealed class DisposableDecoratorB : Decorator, IDisposable
    {
        public DisposableDecoratorB(IDecoratedService decorated)
            : base(decorated)
        {
        }

        public int DisposeCallCount
        {
            get; private set;
        }

        public void Dispose()
        {
            DisposeCallCount++;
        }
    }

    // ReSharper disable once ClassNeverInstantiated.Local
    private sealed class DisposableImplementor : IDecoratedService, IDisposable
    {
        public IDecoratedService Decorated => this;

        public int DisposeCallCount
        {
            get; private set;
        }

        public void Dispose()
        {
            DisposeCallCount++;
        }
    }

    private class ImplementorA : IDecoratedService
    {
        public IDecoratedService Decorated => this;
    }

    // ReSharper disable once ClassNeverInstantiated.Local
    private class ImplementorB : IDecoratedService
    {
        public IDecoratedService Decorated => this;
    }

    // ReSharper disable once ClassNeverInstantiated.Local
    private class ImplementorWithParameters : IDecoratedService
    {
        public ImplementorWithParameters(string parameter)
        {
            Parameter = parameter;
        }

        public IDecoratedService Decorated => this;

        public string Parameter
        {
            get;
        }
    }

    private class ImplementorWithDependency : IDecoratedService
    {
        public ImplementorWithDependency(DecoratedServiceDependency dependency)
        {
            Dependency = dependency;
        }

        public IDecoratedService Decorated => this;

        public DecoratedServiceDependency Dependency
        {
            get;
        }
    }

    // ReSharper disable once ClassNeverInstantiated.Local
    private class ImplementorWithSomeOtherService : IDecoratedService, ISomeOtherService
    {
        public IDecoratedService Decorated => this;
    }

    // ReSharper disable once ClassNeverInstantiated.Local
    private class StartableImplementation : IStartable
    {
        public IStartable Decorated => this;

        public bool Started
        {
            get; private set;
        }

        public void Start()
        {
            Started = true;
        }
    }

    // ReSharper disable once ClassNeverInstantiated.Local
    private class StartableDecorator : IStartable
    {
        public IStartable Decorated
        {
            get;
        }

        public StartableDecorator(IStartable startable)
        {
            Decorated = startable;
        }

        public void Start()
        {
            Decorated.Start();
        }
    }

    private class MyModule : Module
    {
        private readonly Action<ContainerBuilder> _callback;

        public MyModule(Action<ContainerBuilder> callback)
        {
            _callback = callback;
        }

        protected override void Load(ContainerBuilder builder)
        {
            _callback(builder);
        }
    }

    private interface IGenericService<T>
    {
    }

    private class GenericComponent<T> : IGenericService<T>
    {
    }

    private class GenericDecorator<T> : IGenericService<T>
    {
        public GenericDecorator(IGenericService<T> decorated)
        {
            Decorated = decorated;
        }

        public IGenericService<T> Decorated
        {
            get;
        }
    }

    private interface IDisposableGenericService<T>
    {
    }

    // ReSharper disable once ClassNeverInstantiated.Local
    private sealed class DisposableGenericComponent<T> : IDisposableGenericService<T>, IDisposable
    {
        public int DisposeCallCount
        {
            get; private set;
        }

        public void Dispose()
        {
            DisposeCallCount++;
        }
    }

    // ReSharper disable once ClassNeverInstantiated.Local
    private sealed class DisposableGenericDecorator<T> : IDisposableGenericService<T>, IDisposable
    {
        public DisposableGenericDecorator(IDisposableGenericService<T> decorated)
        {
            Decorated = decorated;
        }

        public IDisposableGenericService<T> Decorated
        {
            get;
        }

        public int DisposeCallCount
        {
            get; private set;
        }

        public void Dispose()
        {
            DisposeCallCount++;
        }
    }

    private class ConditionalShouldDecorate
    {
        public bool ShouldDecorate
        {
            get; set;
        }
    }
}
