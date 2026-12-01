// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NET5_0_OR_GREATER

namespace Autofac.Specification.Test.PropertyInjection;

public class PropertyInjectionInitOnlyTests
{
    private class HasInitOnlyProperties
    {
        public string? InjectedString
        {
            get; init;
        }
    }

    [Fact]
    public void CanInjectInitOnlyProperties()
    {
        var builder = new ContainerBuilder();
        builder.RegisterType<HasInitOnlyProperties>().PropertiesAutowired();
        builder.Register(context => "hello world");
        var container = builder.Build();

        var instance = container.Resolve<HasInitOnlyProperties>();

        Assert.Equal("hello world", instance.InjectedString);
    }
}

#endif
