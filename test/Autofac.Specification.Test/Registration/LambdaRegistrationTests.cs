// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Specification.Test.Registration;

public class LambdaRegistrationTests
{
    private interface IA
    {
    }

    [Fact]
    public void RegisterLambdaAsUnsupportedService()
    {
        var builder = new ContainerBuilder();
        builder.Register(c => "hello").As<IA>();
        Assert.Throws<ArgumentException>(() => builder.Build());
    }
}
