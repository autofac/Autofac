// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Registration;

namespace Autofac.Specification.Test.RegistrationSources;

public class CustomImplicitRegistrationSourceTests
{
    [Fact]
    public void ResolveEnumerableOfLazyMappedServicesReturnsRegistrationOrder()
    {
        const string Instance1 = "string1";
        const string Instance2 = "string2";
        const string Instance3 = "string3";

        var builder = new ContainerBuilder();

        builder.RegisterSource(new MappedImplicitRegistrationSource());
        builder.RegisterInstance(Instance1);
        builder.RegisterInstance(Instance2);
        builder.RegisterInstance(Instance3);

        using (var container = builder.Build())
        {
            var mapped = container.Resolve<IEnumerable<Lazy<Mapped<string>>>>();

            Assert.Collection(
                mapped,
                m => Assert.Same(Instance1, m.Value.Instance),
                m => Assert.Same(Instance2, m.Value.Instance),
                m => Assert.Same(Instance3, m.Value.Instance));
        }
    }

    [Fact]
    public void ResolveEnumerableOfMappedServicesReturnsRegistrationOrder()
    {
        const string Instance1 = "string1";
        const string Instance2 = "string2";
        const string Instance3 = "string3";

        var builder = new ContainerBuilder();

        builder.RegisterSource(new MappedImplicitRegistrationSource());
        builder.RegisterInstance(Instance1);
        builder.RegisterInstance(Instance2);
        builder.RegisterInstance(Instance3);

        using (var container = builder.Build())
        {
            var mapped = container.Resolve<IEnumerable<Mapped<string>>>();

            Assert.Collection(
                mapped,
                m => Assert.Same(Instance1, m.Instance),
                m => Assert.Same(Instance2, m.Instance),
                m => Assert.Same(Instance3, m.Instance));
        }
    }

    [Fact]
    public void ResolveMappedServiceWrapsRegisteredInstance()
    {
        const string Instance1 = "string1";
        var builder = new ContainerBuilder();

        builder.RegisterSource(new MappedImplicitRegistrationSource());
        builder.RegisterInstance(Instance1);

        using (var container = builder.Build())
        {
            var mapped = container.Resolve<Mapped<string>>();

            Assert.Same(Instance1, mapped.Instance);
        }
    }

    [Fact]
    public void ResolveUnregisteredMappedServiceThrows()
    {
        var builder = new ContainerBuilder();

        builder.RegisterSource(new MappedImplicitRegistrationSource());

        using (var container = builder.Build())
        {
            Assert.Throws<ComponentNotRegisteredException>(() => container.Resolve<Mapped<string>>());
        }
    }

    private class Mapped<T>
    {
        public Mapped(T instance)
        {
            Instance = instance;
        }

        public T Instance
        {
            get;
        }
    }

    private class MappedImplicitRegistrationSource : ImplicitRegistrationSource
    {
        public MappedImplicitRegistrationSource()
            : base(typeof(Mapped<>))
        {
        }

        protected override object ResolveInstance<T>(IComponentContext ctx, in ResolveRequest request)
        {
            return new Mapped<T>((T)ctx.ResolveComponent(request));
        }
    }
}
