// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Core;

/// <summary>
/// Thrown by a thread chosen to break a deadlock between Autofac's locks (issue #1500). Internal so
/// Autofac can tell it apart, for instance to query again a source it interrupted.
/// </summary>
internal sealed class DeadlockDetectedException : DependencyResolutionException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="DeadlockDetectedException"/> class.
    /// </summary>
    /// <param name="message">The message.</param>
    public DeadlockDetectedException(string message)
        : base(message)
    {
    }
}
