// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Builder;

namespace Autofac.Test.Builder;

public class GetRegistrationIdTestsSplit
{
    [Fact]
    public void GetRegistrationId_NullRegistration_ThrowsArgumentNullException()
    {
        // Issue #1327
        IRegistrationBuilder<object, SimpleActivatorData, SingleRegistrationStyle> registration = null!;
        Assert.Throws<ArgumentNullException>(() => registration.GetRegistrationId());
    }
}
