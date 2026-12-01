// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Test.Scenarios.KeyedBaseTypes;

namespace Autofac.Test.Scenarios.KeyedDerivedTypes;

public class DerivedPassingLiteralToKeyAwareConstructorBase : KeyAwareConstructorBase
{
    public DerivedPassingLiteralToKeyAwareConstructorBase()
        : base("literal-from-derived")
    {
    }
}
