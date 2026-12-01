// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Test.Builder;

public class DelegateRegistrationBuilderTests
{
    [Fact]
    public void Register_NullDelegate()
    {
        var target = new ContainerBuilder();
        Assert.Throws<ArgumentNullException>(() => target.Register((Func<IComponentContext, object>)null!));
    }
}
