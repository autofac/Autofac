// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Test.Scenarios.KeyedBaseTypes;

public class KeyAwareGenericService<T>
{
    public KeyAwareGenericService([ServiceKey] string key, T value)
    {
        Key = key;
        Value = value;
    }

    public string Key
    {
        get;
    }

    public T Value
    {
        get;
    }
}
