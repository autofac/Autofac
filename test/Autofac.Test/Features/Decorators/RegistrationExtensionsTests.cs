// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Test.Features.Decorators;

public class RegistrationExtensionsTests
{
    [Fact]
    public void GetDecoratedInstance_MultipleTypedParameters()
    {
        var instance = new object();
        var parameters = new List<Parameter>
        {
            new NamedParameter("name", new object()),
            new TypedParameter(typeof(string), "other"),
            new TypedParameter(typeof(object), instance),
            new TypedParameter(typeof(object), new object()),
        };

        Assert.Same(instance, RegistrationExtensions.GetDecoratedInstance<object>(parameters));
        Assert.Same(instance, RegistrationExtensions.GetDecoratedInstance<object>(parameters.ToArray()));
    }

    [Fact]
    public void GetDecoratedInstance_NoMatchingParameter()
    {
        Assert.Throws<DependencyResolutionException>(
            () => RegistrationExtensions.GetDecoratedInstance<object>(new List<Parameter> { new TypedParameter(typeof(string), "other") }));
        Assert.Throws<DependencyResolutionException>(
            () => RegistrationExtensions.GetDecoratedInstance<object>(new Parameter[] { new TypedParameter(typeof(string), "other") }));
    }

    [Fact]
    public void RegisterDecorator_DecoratorTypeNotAssignableToServiceType()
    {
        var builder = new ContainerBuilder();

        Assert.Throws<ArgumentException>(() => builder.RegisterDecorator(typeof(string), typeof(IDisposable)));
    }

    [Fact]
    public void RegisterDecorator_NullDecoratorFunc()
    {
        var builder = new ContainerBuilder();
        var exception = Assert.Throws<ArgumentNullException>(
            () => builder.RegisterDecorator(
                default(Func<IComponentContext, IEnumerable<Parameter>, object, object>)!));

        Assert.Equal("decorator", exception.ParamName);
    }

    [Fact]
    public void RegisterDecorator_NullDecoratorType()
    {
        var builder = new ContainerBuilder();
        var exception = Assert.Throws<ArgumentNullException>(
            () => builder.RegisterDecorator(null!, typeof(object)));

        Assert.Equal("decoratorType", exception.ParamName);
    }

    [Fact]
    public void RegisterDecorator_NullServiceType()
    {
        var builder = new ContainerBuilder();
        var exception = Assert.Throws<ArgumentNullException>(
            () => builder.RegisterDecorator(typeof(object), null!));

        Assert.Equal("serviceType", exception.ParamName);
    }

    [Fact]
    public void RegisterDecorator_ObjectDecoratorType()
    {
        var builder = new ContainerBuilder();

        Assert.Null(Record.Exception(() => builder.RegisterDecorator(typeof(object), typeof(IDisposable))));
    }

    [Fact]
    public void RegisterGenericDecorator_DecoratorTypeNotBindableToServiceType()
    {
        var builder = new ContainerBuilder();

        Assert.Throws<InvalidOperationException>(() => builder.RegisterGenericDecorator(typeof(List<>), typeof(IObservable<>)));
    }

    [Fact]
    public void RegisterGenericDecorator_NullDecoratorType()
    {
        var builder = new ContainerBuilder();
        var exception = Assert.Throws<ArgumentNullException>(
            () => builder.RegisterGenericDecorator(null!, typeof(object)));

        Assert.Equal("decoratorType", exception.ParamName);
    }

    [Fact]
    public void RegisterGenericDecorator_NullServiceType()
    {
        var builder = new ContainerBuilder();
        var exception = Assert.Throws<ArgumentNullException>(
            () => builder.RegisterGenericDecorator(typeof(object), null!));

        Assert.Equal("serviceType", exception.ParamName);
    }

    [Fact]
    public void WithCondition_AfterBuild()
    {
        var builder = new ContainerBuilder();
        var decorator = builder.RegisterDecorator<object>((c, p, i) => i);
        builder.Build();

        Assert.Throws<InvalidOperationException>(() => decorator.WithCondition(_ => true));
    }

    [Fact]
    public void WithCondition_NullCondition()
    {
        var builder = new ContainerBuilder();
        var decorator = builder.RegisterDecorator<object>((c, p, i) => i);

        Assert.Throws<ArgumentNullException>(() => decorator.WithCondition(null!));
    }

    [Fact]
    public void WithCondition_NullRegistration()
    {
        Assert.Throws<ArgumentNullException>(() => RegistrationExtensions.WithCondition<object>(null!, _ => true));
    }

    [Fact]
    public void WithMetadata_DuplicateKey()
    {
        var builder = new ContainerBuilder();
        var decorator = builder.RegisterDecorator<object>((c, p, i) => i).WithMetadata("key", 1);

        Assert.Throws<ArgumentException>(() => decorator.WithMetadata("key", 2));
    }

    [Fact]
    public void WithMetadata_EmptyPropertiesAfterBuild()
    {
        var builder = new ContainerBuilder();
        var decorator = builder.RegisterDecorator<object>((c, p, i) => i);
        builder.Build();

        Assert.Throws<InvalidOperationException>(() => decorator.WithMetadata(Array.Empty<KeyValuePair<string, object?>>()));
    }

    [Fact]
    public void WithMetadata_NullKey()
    {
        var builder = new ContainerBuilder();
        var decorator = builder.RegisterDecorator<object>((c, p, i) => i);

        Assert.Throws<ArgumentNullException>(() => decorator.WithMetadata(null!, "value"));
    }

    [Fact]
    public void WithMetadata_NullProperties()
    {
        var builder = new ContainerBuilder();
        var decorator = builder.RegisterDecorator<object>((c, p, i) => i);

        Assert.Throws<ArgumentNullException>(() => decorator.WithMetadata(null!));
    }

    [Fact]
    public void WithMetadata_NullRegistration()
    {
        Assert.Throws<ArgumentNullException>(() => RegistrationExtensions.WithMetadata<object>(null!, "key", "value"));
    }

    [Fact]
    public void WithMetadata_NullRegistrationWithProperties()
    {
        Assert.Throws<ArgumentNullException>(() => RegistrationExtensions.WithMetadata<object>(null!, Array.Empty<KeyValuePair<string, object?>>()));
    }
}
