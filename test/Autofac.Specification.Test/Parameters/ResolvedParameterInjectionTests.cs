// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Specification.Test.Parameters;

public class ResolvedParameterInjectionTests
{
    [Fact]
    public void CanConstructDecoratorChainFromOpenGenericTypes()
    {
        var builder = new ContainerBuilder();

        builder.RegisterGeneric(typeof(ConcreteSomething<>));

        var decoratedSomethingArgument = new ResolvedParameter(
            (pi, c) => pi.Name == "decorated",
            (pi, c) => c.Resolve(typeof(ConcreteSomething<>).MakeGenericType(
                            pi.ParameterType.GetGenericArguments())));

        builder.RegisterGeneric(typeof(SomethingDecorator<>))
            .As(typeof(ISomething<>))
            .WithParameter(decoratedSomethingArgument);

        var container = builder.Build();

        var concrete = container.Resolve<ISomething<int>>();

        Assert.IsType<SomethingDecorator<int>>(concrete);
        Assert.IsType<ConcreteSomething<int>>(((SomethingDecorator<int>)concrete).Decorated);
    }

    private interface ISomething<T>
    {
    }

    private class ConcreteSomething<T> : ISomething<T>
    {
    }

    private class SomethingDecorator<T> : ISomething<T>
    {
        public ISomething<T> Decorated
        {
            get; private set;
        }

        public SomethingDecorator(ISomething<T> decorated)
        {
            Decorated = decorated;
        }
    }

    [Fact]
    public void ResolvedParameterForNamedServiceResolvesNamedService()
    {
        var cb = new ContainerBuilder();
        cb.RegisterInstance((object)'a').Named<char>("character");
        cb.RegisterType<string>()
            .UsingConstructor(typeof(char), typeof(int))
            .WithParameter(new TypedParameter(typeof(int), 5))
            .WithParameter(ResolvedParameter.ForNamed<char>("character"));
        var c = cb.Build();
        var s = c.Resolve<string>();
        Assert.Equal("aaaaa", s);
    }

    [Fact]
    public void ResolvedParameterSuppliesConstructorArgumentFromContext()
    {
        var cb = new ContainerBuilder();
        cb.RegisterInstance((object)'a').Named<char>("character");
        cb.RegisterType<string>()
            .UsingConstructor(typeof(char), typeof(int))
            .WithParameter(new TypedParameter(typeof(int), 5))
            .WithParameter(new ResolvedParameter(
                (pi, ctx) => pi.ParameterType == typeof(char),
                (pi, ctx) => ctx.ResolveNamed<char>("character")));
        var c = cb.Build();
        var s = c.Resolve<string>();
        Assert.Equal("aaaaa", s);
    }
}
