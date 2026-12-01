// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;
using Autofac.Core;

namespace Autofac.Test.Builder;

public class SingleRegistrationStyleTests
{
    [Fact]
    public void RegisteredHandlers_HandlersAdded()
    {
        var style = new SingleRegistrationStyle();
        EventHandler<ComponentRegisteredEventArgs> handler = (s, e) => { };
        Assert.False(style.HasRegisteredHandlers);

        style.RegisteredHandlers.Add(handler);

        Assert.Same(style.RegisteredHandlers, style.RegisteredHandlers);
        Assert.Equal(new[] { handler }, style.RegisteredHandlers);
        Assert.True(style.HasRegisteredHandlers);
    }

    [Fact]
    public void RegisteredHandlers_HandlerAddedThenRemoved()
    {
        var style = new SingleRegistrationStyle();
        EventHandler<ComponentRegisteredEventArgs> handler = (s, e) => { };
        style.RegisteredHandlers.Add(handler);

        style.RegisteredHandlers.Remove(handler);

        Assert.False(style.HasRegisteredHandlers);
    }
}
