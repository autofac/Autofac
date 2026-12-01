// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Test.Core;

public class ImplicitRegistrationSourceTestsSplit
{
    private class TypeWithTwoGenericParams<T1, T2>
    {
    }

    private class AnyTypeImplicitRegistrationSource : ImplicitRegistrationSource
    {
        public AnyTypeImplicitRegistrationSource(Type type)
            : base(type)
        {
        }

        protected override object ResolveInstance<T>(IComponentContext ctx, in ResolveRequest request) => throw new NotImplementedException();
    }

    [InlineData(typeof(string))]
    [InlineData(typeof(TypeWithTwoGenericParams<,>))]
    [Theory]
    public void InvalidTypeTest(Type type)
    {
        Assert.Throws<InvalidOperationException>(() => new AnyTypeImplicitRegistrationSource(type));
    }
}
