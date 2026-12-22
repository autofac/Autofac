// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Core.Lifetime;

/// <summary>
/// The lock a lifetime scope holds while it creates a shared instance.
/// </summary>
internal sealed class SharedInstanceLock : TrackedMonitor
{
    /// <inheritdoc/>
    public override string Describe() => DeadlockDetectorResources.SharedInstances;
}
