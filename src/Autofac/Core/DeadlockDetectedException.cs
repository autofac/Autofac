// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Core;

/// <summary>
/// Thrown by a thread chosen to break a deadlock between Autofac's locks (issue #1500). Internal so
/// Autofac can tell it apart, for instance to query again a source it interrupted.
/// </summary>
internal sealed class DeadlockDetectedException : DependencyResolutionException
{
    private readonly Func<string> _describe;

    private string? _message;

    /// <summary>
    /// Initializes a new instance of the <see cref="DeadlockDetectedException"/> class.
    /// </summary>
    /// <param name="describe">Makes the message.</param>
    /// <remarks>
    /// The message is made when it is first read, after the thread has let go of its locks, because
    /// describing a service can run application code, such as a key's <see cref="object.ToString"/>,
    /// that may wait for another thread in the cycle.
    /// </remarks>
    public DeadlockDetectedException(Func<string> describe)
        : base(string.Empty)
    {
        _describe = describe;
    }

    /// <inheritdoc/>
    public override string Message => _message ??= _describe();
}
