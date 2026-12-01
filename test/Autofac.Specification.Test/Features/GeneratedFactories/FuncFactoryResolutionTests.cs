// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core;

namespace Autofac.Specification.Test.Features.GeneratedFactories;

#pragma warning disable CS0618

public class FuncFactoryResolutionTests
{
    private static void RegisterProducts(ContainerBuilder builder)
    {
        builder.RegisterType<Product0>();
        builder.RegisterType<Product1>();
        builder.RegisterType<Product2>();
        builder.RegisterType<Product3>();
        builder.RegisterType<Product4>();
    }

    public class Product0
    {
    }

    public class Product1
    {
        public Product1(int value)
        {
            Number = value;
        }

        public delegate Product1 Factory(int value);

        public int Number
        {
            get;
        }
    }

    public class Product2
    {
        public Product2(string text, long value)
        {
            Text = text;
            Size = value;
        }

        public string Text
        {
            get;
        }

        public long Size
        {
            get;
        }
    }

    public class Product3
    {
        public Product3(string text, long longValue, int intValue)
        {
            Text = text;
            Size = longValue;
            Number = intValue;
        }

        public string Text
        {
            get;
        }

        public long Size
        {
            get;
        }

        public int Number
        {
            get;
        }
    }

    public class Product4
    {
        public Product4(string text, int intValue, long longValue, Guid id)
        {
            Text = text;
            Number = intValue;
            Size = longValue;
            Id = id;
        }

        public string Text
        {
            get;
        }

        public int Number
        {
            get;
        }

        public long Size
        {
            get;
        }

        public Guid Id
        {
            get;
        }
    }

    [Fact]
    public void FuncsPassNullArguments()
    {
        var builder = new ContainerBuilder();
        RegisterProducts(builder);
        using var container = builder.Build();

        var product = container.Resolve<Func<long, string, Product2>>()(3, null!);

        Assert.Equal(3, product.Size);
        Assert.Null(product.Text);
    }

    [Fact]
    public void FuncsResolveFromTheirOwnScope()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<Product1>().InstancePerLifetimeScope();
        using var container = builder.Build();
        using var scope1 = container.BeginLifetimeScope();
        using var scope2 = container.BeginLifetimeScope();

        var factory1 = scope1.Resolve<Func<int, Product1>>();
        var factory2 = scope2.Resolve<Func<int, Product1>>();

        Assert.Same(factory1(1), factory1(2));
        Assert.NotSame(factory1(1), factory2(1));
        Assert.Same(scope1.Resolve<Product1>(), factory1(3));
    }

    [Fact]
    public void RegisteredGeneratedFuncWithDuplicateArgumentTypesThrowsWhenInvoked()
    {
        // #269: duplicate argument types cannot be mapped by type, so invoking the factory throws.
        var builder = new ContainerBuilder();
        builder.RegisterType<Product3>();
        builder.RegisterGeneratedFactory<Func<int, int, string, Product3>>();
        using var container = builder.Build();

        var factory = container.Resolve<Func<int, int, string, Product3>>();

        Assert.Throws<DependencyResolutionException>(() => factory(1, 2, "three"));
    }
}
