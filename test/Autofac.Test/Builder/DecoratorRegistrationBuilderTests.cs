// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Test.Builder;

public class DecoratorRegistrationBuilderTests
{
    private interface IService
    {
    }

    [Fact]
    public void ConfigurePipeline_AfterBuild()
    {
        var builder = new ContainerBuilder();
        var decorator = builder.RegisterDecorator<Decorator, IService>();
        builder.Build();

        Assert.Throws<InvalidOperationException>(() => decorator.ConfigurePipeline(_ => { }));
    }

    [Fact]
    public void ConfigurePipeline_NullAction()
    {
        var builder = new ContainerBuilder();
        var decorator = builder.RegisterDecorator<Decorator, IService>();

        Assert.Throws<ArgumentNullException>(() => decorator.ConfigurePipeline(null!));
    }

    [Fact]
    public void Metadata_AfterBuild()
    {
        var builder = new ContainerBuilder();
        var decorator = builder.RegisterDecorator<Decorator, IService>();
        builder.Build();

        Assert.Throws<InvalidOperationException>(() => decorator.Metadata);
    }

    [Fact]
    public void Metadata_AfterBuildOfGenericDecorator()
    {
        var builder = new ContainerBuilder();
        var decorator = builder.RegisterGenericDecorator(typeof(GenericDecorator<>), typeof(IGenericService<>));
        builder.Build();

        Assert.Throws<InvalidOperationException>(() => decorator.Metadata);
    }

    [Fact]
    public void WithCondition_AfterBuild()
    {
        var builder = new ContainerBuilder();
        var decorator = builder.RegisterDecorator<Decorator, IService>();
        builder.Build();

        Assert.Throws<InvalidOperationException>(() => decorator.WithCondition(_ => true));
    }

    [Fact]
    public void WithCondition_NullCondition()
    {
        var builder = new ContainerBuilder();
        var decorator = builder.RegisterDecorator<Decorator, IService>();

        Assert.Throws<ArgumentNullException>(() => decorator.WithCondition(null!));
    }

    private interface IGenericService<T>
    {
    }

    private class Decorator : IService
    {
        public Decorator(IService decorated)
        {
            Decorated = decorated;
        }

        public IService Decorated
        {
            get;
        }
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
}
