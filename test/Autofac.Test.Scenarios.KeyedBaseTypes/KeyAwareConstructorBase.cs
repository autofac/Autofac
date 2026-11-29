// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Test.Scenarios.KeyedBaseTypes;

public abstract class KeyAwareConstructorBase
{
    protected KeyAwareConstructorBase([ServiceKey] string key) => Key = key;

    public string Key
    {
        get;
    }
}
