// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Core.Registration;

/// <summary>
/// The thread adding a registration that several services share to a registry: it raises the
/// registered event and builds the pipeline, while the other services only add the registration
/// (issue #1500).
/// </summary>
/// <remarks>
/// A service that adds the registration while this is unfinished keeps it, and lookups of that
/// service wait for it after releasing the service's initialization lock. Locks the caller already
/// holds, such as an outer service's or a scope's, are kept while waiting. The thread preparing the
/// registration does not wait on itself, so a handler that reaches the registration on that thread
/// sees it as it always has.
/// </remarks>
internal sealed class SharedRegistrationClaim
{
    private readonly int _preparingThread = Environment.CurrentManagedThreadId;

    private readonly object _gate = new();

    private volatile bool _isFinished;

    /// <summary>
    /// Gets a value indicating whether the registered event has been raised and the pipeline built,
    /// or attempted.
    /// </summary>
    public bool IsFinished => _isFinished;

    /// <summary>
    /// Records that the preparing thread is done, whether or not it succeeded, and releases waiters.
    /// </summary>
    public void Finish()
    {
        lock (_gate)
        {
            _isFinished = true;
            Monitor.PulseAll(_gate);
        }
    }

    /// <summary>
    /// Waits for the preparing thread to finish.
    /// </summary>
    /// <returns>
    /// <see langword="true"/> once it has finished; <see langword="false"/> if this thread is the one
    /// preparing it.
    /// </returns>
    public bool Wait()
    {
        if (_isFinished)
        {
            return true;
        }

        if (_preparingThread == Environment.CurrentManagedThreadId)
        {
            return false;
        }

        lock (_gate)
        {
            while (!_isFinished)
            {
                Monitor.Wait(_gate);
            }
        }

        return true;
    }
}
