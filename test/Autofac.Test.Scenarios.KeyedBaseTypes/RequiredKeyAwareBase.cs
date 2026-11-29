// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Test.Scenarios.KeyedBaseTypes;

public class RequiredKeyAwareBase
{
    [ServiceKey]
    public required string Key
    {
        get; set;
    }
}
