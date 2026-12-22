// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core.Resolving.Pipeline;
using Autofac.Features.Decorators;

namespace Autofac.Test.Features.Decorators;

public class OpenGenericDecoratorMiddlewareSourceTests
{
    private interface IService<T>
    {
    }

    [Fact]
    public void Ctor_NullActivatorData()
    {
        var decoratorService = new DecoratorService(typeof(IService<>));

        Assert.Throws<ArgumentNullException>(
            () => new OpenGenericDecoratorMiddlewareSource(decoratorService, new RegistrationData(decoratorService), null!, new ResolvePipelineBuilder(PipelineType.Registration)));
    }

    [Fact]
    public void Ctor_NullDecoratorService()
    {
        var decoratorService = new DecoratorService(typeof(IService<>));

        Assert.Throws<ArgumentNullException>(
            () => new OpenGenericDecoratorMiddlewareSource(null!, new RegistrationData(decoratorService), new ReflectionActivatorData(typeof(Decorator<>)), new ResolvePipelineBuilder(PipelineType.Registration)));
    }

    [Fact]
    public void Ctor_NullPipelineBuilder()
    {
        var decoratorService = new DecoratorService(typeof(IService<>));

        Assert.Throws<ArgumentNullException>(
            () => new OpenGenericDecoratorMiddlewareSource(decoratorService, new RegistrationData(decoratorService), new ReflectionActivatorData(typeof(Decorator<>)), null!));
    }

    [Fact]
    public void Ctor_NullRegistrationData()
    {
        var decoratorService = new DecoratorService(typeof(IService<>));

        Assert.Throws<ArgumentNullException>(
            () => new OpenGenericDecoratorMiddlewareSource(decoratorService, null!, new ReflectionActivatorData(typeof(Decorator<>)), new ResolvePipelineBuilder(PipelineType.Registration)));
    }

    private class Decorator<T> : IService<T>
    {
        public Decorator(IService<T> decorated)
        {
            Decorated = decorated;
        }

        public IService<T> Decorated
        {
            get;
        }
    }
}
