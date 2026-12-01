// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Activators.Delegate;

namespace Autofac.Test.Component.Activation;

public class DelegateActivatorTests
{
    [Fact]
    public void Ctor_NullDelegate()
    {
        Assert.Throws<ArgumentNullException>(() => new DelegateActivator(typeof(object), null!));
    }

    [Fact]
    public void Ctor_NullType()
    {
        Assert.Throws<ArgumentNullException>(() => new DelegateActivator(null!, (c, p) => new object()));
    }

    [Fact]
    public void GetPipelineInvoker_DelegateReturnsNull()
    {
        using var target = new DelegateActivator(typeof(string), (c, p) => null!);

        using var container = Factory.CreateEmptyContainer();
        var invoker = target.GetPipelineInvoker(container.ComponentRegistry);

        var ex = Assert.Throws<DependencyResolutionException>(
            () => invoker(container, Factory.NoParameters));

        Assert.Contains(typeof(string).ToString(), ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void GetPipelineInvoker_SuppliedDelegate()
    {
        var instance = new object();

        using var target =
            new DelegateActivator(typeof(object), (c, p) => instance);

        using var container = Factory.CreateEmptyContainer();
        var invoker = target.GetPipelineInvoker(container.ComponentRegistry);

        Assert.Same(instance, invoker(container, Factory.NoParameters));
    }
}
