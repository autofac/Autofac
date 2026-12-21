// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Core;

/// <summary>
/// Something a thread can block on that <see cref="DeadlockDetector"/> can see the holder of.
/// </summary>
internal interface IDeadlockWaitTarget
{
    /// <summary>
    /// Gets the managed ID of the thread holding this, or zero if none does.
    /// </summary>
    int HolderThread
    {
        get;
    }

    /// <summary>
    /// Wakes threads waiting for this so they can see they were aborted.
    /// </summary>
    void Wake();

    /// <summary>
    /// Describes this for an error message, without running application code, because it is called
    /// while the thread still holds its locks.
    /// </summary>
    /// <returns>The description.</returns>
    string Describe();
}
