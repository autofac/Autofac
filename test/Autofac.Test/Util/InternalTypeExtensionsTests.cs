// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Test.Scenarios.ScannedAssembly;
using Autofac.Util;

namespace Autofac.Test.Util;

public class InternalTypeExtensionsTests
{
    // Issue 179
    [Fact]
    public void IsDelegate_TypeWithTwoInvokeMethods()
    {
        Assert.False(typeof(WithTwoInvokes).IsDelegate());
    }

    [Theory]
    [InlineData(typeof(OpenGenericInheritOpenGenericBase<>), typeof(Derived<>))]
    [InlineData(typeof(OpenGenericInheritOpenGenericBase<>), typeof(Base<>))]
    [InlineData(typeof(OpenGenericInheritOpenGenericBase<>), typeof(IChildInterface<>))]
    [InlineData(typeof(OpenGenericInheritOpenGenericBase<>), typeof(IChildInterface))]
    [InlineData(typeof(OpenGenericInheritOpenGenericBase<>), typeof(IParentsInterface<>))]
    [InlineData(typeof(OpenGenericInheritOpenGenericBase<>), typeof(IParentsInterface))]
    [InlineData(typeof(OpenGenericInheritNonGenericBase<>), typeof(Derived))]
    [InlineData(typeof(OpenGenericInheritNonGenericBase<>), typeof(Base))]
    public void IsOpenGenericTypeOf_RelatedTypes(Type openGenericType, Type typeToValidate)
    {
        Assert.True(InternalTypeExtensions.IsOpenGenericTypeOf(openGenericType, typeToValidate));
    }

    private class Base
    {
    }

    private class Base<T>
    {
    }

    private class Derived : Base
    {
    }

    private class Derived<T> : Base<T>
    {
    }

    private interface IParentsInterface
    {
    }

    private interface IParentsInterface<T>
    {
    }

    private interface IChildInterface : IParentsInterface
    {
    }

    private interface IChildInterface<T> : IParentsInterface<T>
    {
    }

    private class OpenGenericInheritNonGenericBase<T> : Derived, IChildInterface<int>
    {
    }

    private class OpenGenericInheritOpenGenericBase<T> : Derived<T>, IChildInterface<T>, IChildInterface
    {
    }

    private class WithTwoInvokes
    {
        public void Invoke()
        {
        }

        public void Invoke(string s)
        {
        }
    }

    [Theory]
    [InlineData(typeof(Derived<>), typeof(OpenGenericInheritOpenGenericBase<>))]
    [InlineData(typeof(IChildInterface<>), typeof(OpenGenericInheritOpenGenericBase<>))]
    [InlineData(typeof(IChildInterface), typeof(OpenGenericInheritOpenGenericBase<>))]
    [InlineData(typeof(OpenGenericInheritOpenGenericBase<>), typeof(int))]
    [InlineData(typeof(OpenGenericInheritOpenGenericBase<>), typeof(ICommand<>))]
    [InlineData(typeof(OpenGenericInheritOpenGenericBase<>), typeof(RedoOpenGenericCommand<>))]
    [InlineData(typeof(Derived), typeof(Base))]
    public void IsOpenGenericTypeOf_UnrelatedTypes(Type openGenericType, Type typeToValidate)
    {
        Assert.False(InternalTypeExtensions.IsOpenGenericTypeOf(openGenericType, typeToValidate));
    }
}
