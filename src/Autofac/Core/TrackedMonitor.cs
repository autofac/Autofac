// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Core;

/// <summary>
/// A reentrant lock that records its holder so <see cref="DeadlockDetector"/> can see who a blocked
/// thread waits for (issue #1500).
/// </summary>
/// <remarks>
/// The lock is the instance itself, as it was before the holder was tracked, which saves a lock object
/// for each service; the types deriving from this are internal, so nothing else locks them. The holder
/// is written only by the thread holding the lock, after taking it and before releasing it, so a
/// nonzero holder always holds it. An uncontended lock costs one
/// <see cref="Monitor.TryEnter(object, ref bool)"/>, as <see cref="Monitor.Enter(object, ref bool)"/> did.
/// </remarks>
internal abstract class TrackedMonitor : IDeadlockWaitTarget
{
    private int _holder;

    private int _depth;

    /// <inheritdoc/>
    public int HolderThread => Volatile.Read(ref _holder);

    /// <summary>
    /// Takes a lock.
    /// </summary>
    /// <param name="monitor">The lock.</param>
    /// <param name="lockTaken">Set to <see langword="true"/> once the lock is taken.</param>
    /// <exception cref="DeadlockDetectedException">Thrown if waiting would deadlock.</exception>
    public static void Enter(TrackedMonitor monitor, ref bool lockTaken)
    {
        Monitor.TryEnter(monitor, ref lockTaken);
        if (!lockTaken)
        {
            EnterContended(monitor, ref lockTaken);
        }

        if (monitor._depth++ == 0)
        {
            Volatile.Write(ref monitor._holder, Environment.CurrentManagedThreadId);
        }
    }

    /// <summary>
    /// Releases a lock.
    /// </summary>
    /// <param name="monitor">The lock, which this thread holds.</param>
    public static void Exit(TrackedMonitor monitor)
    {
        if (--monitor._depth == 0)
        {
            Volatile.Write(ref monitor._holder, 0);
        }

        Monitor.Exit(monitor);
    }

    /// <inheritdoc/>
    public void Wake()
    {
        // A waiter checks whether it was aborted each time its timed wait ends.
    }

    /// <inheritdoc/>
    public abstract string Describe();

    private static void EnterContended(TrackedMonitor monitor, ref bool lockTaken)
    {
        // Most contention ends within one interval, before a deadlock could be confirmed anyway.
        Monitor.TryEnter(monitor, DeadlockDetector.CheckIntervalMilliseconds, ref lockTaken);
        if (lockTaken)
        {
            return;
        }

        var waiter = DeadlockDetector.BeginWait(monitor);
        try
        {
            while (true)
            {
                waiter.Check();
                Monitor.TryEnter(monitor, DeadlockDetector.CheckIntervalMilliseconds, ref lockTaken);
                if (lockTaken)
                {
                    return;
                }
            }
        }
        finally
        {
            DeadlockDetector.EndWait(waiter);
        }
    }
}
