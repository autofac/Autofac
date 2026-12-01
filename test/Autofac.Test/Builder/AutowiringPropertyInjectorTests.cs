// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Activators.Reflection;

namespace Autofac.Test.Builder;

// It may or may not be interesting long-term to ignore value type arrays/lists
// so the tests around that are not part of the specification.
public class AutowiringPropertyInjectorTests
{
    [Fact]
    public void InjectProperties_NullArguments()
    {
        var ctx = new ContainerBuilder().Build();
        var instance = new object();
        var propertySelector = new DefaultPropertySelector(true);
        var parameters = Array.Empty<Parameter>();

        Assert.Throws<ArgumentNullException>(() => AutowiringPropertyInjector.InjectProperties(null!, instance, propertySelector, parameters));
        Assert.Throws<ArgumentNullException>(() => AutowiringPropertyInjector.InjectProperties(ctx, null!, propertySelector, parameters));
        Assert.Throws<ArgumentNullException>(() => AutowiringPropertyInjector.InjectProperties(ctx, instance, null!, parameters));
        Assert.Throws<ArgumentNullException>(() => AutowiringPropertyInjector.InjectProperties(ctx, instance, propertySelector, null!));
    }
}
