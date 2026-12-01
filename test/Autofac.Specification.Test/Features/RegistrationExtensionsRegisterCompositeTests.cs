// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Specification.Test.Features;

public class RegistrationExtensionsRegisterCompositeTests
{
    private class MyComposite : MyComposite<I1>, I1
    {
        public MyComposite(IEnumerable<I1> implementations)
            : base(implementations.ToList())
        {
        }
    }

    private class MyComposite<TSetElement> : I1
    {
        public MyComposite(IList<TSetElement> implementations)
        {
            Implementations = implementations;
        }

        public IList<TSetElement> Implementations
        {
            get;
        }
    }

    private class MultiComposite : I1, I2
    {
        public MultiComposite(IEnumerable<I1> composite1, IEnumerable<I2> composite2)
        {
            Composite1 = composite1;
            Composite2 = composite2;
        }

        public IEnumerable<I1> Composite1
        {
            get;
        }

        public IEnumerable<I2> Composite2
        {
            get;
        }
    }

    private interface I1
    {
    }

    private interface I2
    {
    }

    private class S1 : I1
    {
    }

    private class S2 : I1
    {
    }

    [Fact]
    public void CompositeCannotBeCompositeForMultipleServices()
    {
        var builder = new ContainerBuilder();
        builder.Register(ctx => new S1()).As<I1>();
        builder.Register(ctx => new S2()).As<I1>();

        builder.RegisterComposite<MultiComposite, I1>().As<I2>();

        Assert.Throws<InvalidOperationException>(() => builder.Build());
    }
}
