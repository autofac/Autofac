// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Specification.Test.CircularDependencies.Scenarios;

namespace Autofac.Specification.Test.CircularDependencies;

public class CircularDependencyExceptionTests
{
    [Fact]
    public void ExceptionMessageIdentifiesCircularDependency()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<D>().As<ID>();
        builder.RegisterType<A>().As<IA>();
        builder.RegisterType<BC>().As<IB, IC>();
        var container = builder.Build();
        var de = Assert.Throws<DependencyResolutionException>(() => container.Resolve<ID>());
        Assert.Contains("Autofac.Specification.Test.CircularDependencies.Scenarios.D -> Autofac.Specification.Test.CircularDependencies.Scenarios.A -> Autofac.Specification.Test.CircularDependencies.Scenarios.BC -> Autofac.Specification.Test.CircularDependencies.Scenarios.A", de.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void SelfDependencyIsDetectedOnFirstRepeat()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<SelfDependent>();
        var container = builder.Build();
        var de = Assert.Throws<DependencyResolutionException>(() => container.Resolve<SelfDependent>());
        var name = typeof(SelfDependent).FullName;
        Assert.Contains($"{name} -> {name}", de.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain($"{name} -> {name} -> {name}", de.ToString(), StringComparison.Ordinal);
    }

    private sealed class SelfDependent
    {
        public SelfDependent(SelfDependent self)
        {
        }
    }
}
