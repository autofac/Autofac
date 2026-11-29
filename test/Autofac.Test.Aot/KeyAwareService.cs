// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac;

/// <summary>
/// Receives its registration key through <see cref="ServiceKeyAttribute"/>. Native AOT has no
/// readable assembly metadata, so this verifies the member scan still runs there.
/// </summary>
internal sealed class KeyAwareService
{
    public KeyAwareService([ServiceKey] string key) => Key = key;

    public string Key
    {
        get;
    }
}
