// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Util;

namespace Autofac.Test.Util;

public class EnforceTests
{
    [Fact]
    public void ArgumentElementNotNull_NullElement()
    {
        Assert.Throws<ArgumentException>(() =>
            Enforce.ArgumentElementNotNull(new object[] { null! }, "arg"));
    }

    [Fact]
    public void ArgumentTypeIsFunction_NotDelegate()
    {
        // The message is the defect under test: it used to be the generic "member cannot be found".
        var ex = Assert.Throws<ArgumentException>(() => Enforce.ArgumentTypeIsFunction(typeof(object)));
        Assert.Contains(typeof(object).FullName!, ex.Message, StringComparison.Ordinal);
    }
}
