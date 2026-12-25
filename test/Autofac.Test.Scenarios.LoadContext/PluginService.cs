// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace A;

public sealed class PluginService : Service
{
    public override string Description => "Plugin service";

    public override bool Equals(object? obj) => obj is PluginService;

    public override int GetHashCode() => typeof(PluginService).GetHashCode();
}
