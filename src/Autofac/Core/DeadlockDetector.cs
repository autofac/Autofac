// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Collections.Concurrent;
using System.Globalization;

namespace Autofac.Core;

/// <summary>
/// Turns a deadlock between Autofac's own locks into an exception (issue #1500).
/// </summary>
/// <remarks>
/// <para>
/// A thread blocked on an Autofac lock checks for a deadlock each time a short timed wait ends. It
/// follows the chain from what it waits for: the thread holding that, what that thread waits for, and
/// so on. A chain that comes back to this thread, made of the same waits on two checks in a row, is a
/// deadlock: each of those threads was blocked on the next for the whole interval. A contended lock is
/// recorded only once it has waited one interval, so ordinary contention costs nothing extra.
/// </para>
/// <para>
/// One thread in the cycle throws, preferably one not raising a registered event or building a
/// pipeline, because an exception there leaves the component without a pipeline. Every thread in the
/// cycle chooses the same one. Locks Autofac doesn't own, such as the application's, aren't seen.
/// </para>
/// </remarks>
internal static class DeadlockDetector
{
    /// <summary>
    /// How long a blocked thread waits before checking for a deadlock.
    /// </summary>
    public const int CheckIntervalMilliseconds = 50;

    private static readonly ConcurrentDictionary<int, Waiter> _waiters = new();

    // Native AOT on .NET 8 has a class for each of these kinds of runtime type.
    private static readonly Type[] _runtimeTypeClasses =
    {
        TypeOf(typeof(object)),
        TypeOf(typeof(object[])),
        TypeOf(typeof(List<object>)),
        TypeOf(typeof(List<>).GetGenericArguments()[0]),
    };

    [ThreadStatic]
    private static int _preparingDepth;

    /// <summary>
    /// Records that this thread is raising a registered event or building a pipeline.
    /// </summary>
    public static void BeginPreparing() => _preparingDepth++;

    /// <summary>
    /// Records that this thread has finished raising a registered event or building a pipeline.
    /// </summary>
    public static void EndPreparing() => _preparingDepth--;

    /// <summary>
    /// Records that this thread is blocked on a target.
    /// </summary>
    /// <param name="target">What this thread waits for.</param>
    /// <returns>The wait, to check with <see cref="Waiter.Check"/> and end with <see cref="EndWait"/>.</returns>
    public static Waiter BeginWait(IDeadlockWaitTarget target)
    {
        var waiter = new Waiter(Environment.CurrentManagedThreadId, target, _preparingDepth > 0);
        _waiters[waiter.Thread] = waiter;
        return waiter;
    }

    /// <summary>
    /// Describes a service for a deadlock message without running application code, such as a key's
    /// <see cref="object.ToString"/>, which may wait for another thread in the cycle.
    /// </summary>
    /// <param name="service">The service.</param>
    /// <returns>The description.</returns>
    public static string DescribeService(Service service) => service switch
    {
        KeyedService keyed => DescribeKey(keyed.ServiceKey) + " (" + DescribeType(keyed.ServiceType) + ")",
        TypedService typed => DescribeType(typed.ServiceType),
        _ => service.GetType().FullName!,
    };

    /// <summary>
    /// Names a type without calling an override of <see cref="Type.FullName"/>.
    /// </summary>
    /// <param name="type">The type.</param>
    /// <returns>Its name, or the name of its own type if it isn't a runtime type.</returns>
    public static string DescribeType(Type type) => (Array.IndexOf(_runtimeTypeClasses, TypeOf(type)) >= 0 ? type : TypeOf(type)).FullName!;

    /// <summary>
    /// Records that this thread is no longer blocked.
    /// </summary>
    /// <param name="waiter">The wait.</param>
    public static void EndWait(Waiter waiter) => _waiters.TryRemove(waiter.Thread, out _);

    private static string DescribeKey(object key)
    {
        if (KeyedService.IsAnyKey(key))
        {
            return nameof(KeyedService.AnyKey);
        }

        if (key is Type type)
        {
            return DescribeType(type);
        }

        if (key is Enum value)
        {
            return DescribeEnum(value);
        }

        return key is string or Guid || key.GetType().IsPrimitive
            ? Convert.ToString(key, CultureInfo.InvariantCulture)!
            : DescribeType(key.GetType());
    }

    private static string DescribeEnum(Enum value)
    {
        var enumType = value.GetType();
        if (Enum.GetName(enumType, value) is string name)
        {
            return name;
        }

        // Enum.ToString formats a value its names don't make up with the current culture, which an
        // application can supply, so a combination of flags is named here, taking the largest named
        // value that fits what is left each time, as Enum.ToString does.
        var bits = ToBits(value);
        if (bits != 0 && enumType.IsDefined(typeof(FlagsAttribute), inherit: false))
        {
            // GetNames is in ascending unsigned order, so walking it from the end takes the largest
            // value first and, of equal values, the last name.
            var allNames = Enum.GetNames(enumType);
            var names = new List<string>();
            var remaining = bits;
            for (var i = allNames.Length - 1; i >= 0; i--)
            {
                var flagBits = ToBits((Enum)Enum.Parse(enumType, allNames[i]));
                if (flagBits != 0 && (remaining & flagBits) == flagBits)
                {
                    names.Insert(0, allNames[i]);
                    remaining &= ~flagBits;
                }
            }

            if (remaining == 0)
            {
                return string.Join(", ", names);
            }
        }

        return Enum.GetUnderlyingType(enumType) == typeof(ulong)
            ? bits.ToString(CultureInfo.InvariantCulture)
            : Convert.ToInt64(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
    }

    private static ulong ToBits(Enum value)
        => Enum.GetUnderlyingType(value.GetType()) == typeof(ulong)
            ? Convert.ToUInt64(value, CultureInfo.InvariantCulture)
            : unchecked((ulong)Convert.ToInt64(value, CultureInfo.InvariantCulture));

    // Type hides object.GetType with a method that does the same; taking an object says which is meant.
    private static Type TypeOf(object value) => value.GetType();

    /// <summary>
    /// One thread's wait for a target.
    /// </summary>
    internal sealed class Waiter
    {
        private volatile List<Waiter>? _abortedBy;

        private List<Waiter>? _lastCycle;

        /// <summary>
        /// Initializes a new instance of the <see cref="Waiter"/> class.
        /// </summary>
        /// <param name="thread">The waiting thread.</param>
        /// <param name="target">What it waits for.</param>
        /// <param name="isPreparing">Whether it is raising a registered event or building a pipeline.</param>
        public Waiter(int thread, IDeadlockWaitTarget target, bool isPreparing)
        {
            Thread = thread;
            Target = target;
            IsPreparing = isPreparing;
        }

        /// <summary>
        /// Gets the waiting thread.
        /// </summary>
        public int Thread
        {
            get;
        }

        /// <summary>
        /// Gets what the thread waits for.
        /// </summary>
        public IDeadlockWaitTarget Target
        {
            get;
        }

        /// <summary>
        /// Gets a value indicating whether the thread is raising a registered event or building a pipeline.
        /// </summary>
        public bool IsPreparing
        {
            get;
        }

        /// <summary>
        /// Called by the waiting thread each time its timed wait ends: throws if this thread was chosen to
        /// break a deadlock, and otherwise looks for one.
        /// </summary>
        /// <exception cref="DeadlockDetectedException">Thrown if this thread is chosen to break a deadlock.</exception>
        public void Check()
        {
            var cycle = _abortedBy;
            if (cycle is null)
            {
                cycle = FindCycle(this);
                var confirmed = cycle is not null && _lastCycle is not null && HasSameWaits(cycle, _lastCycle);
                _lastCycle = cycle;
                if (!confirmed)
                {
                    return;
                }

                var victim = ChooseVictim(cycle!);
                if (!ReferenceEquals(victim, this))
                {
                    victim.Abort(cycle!);
                    return;
                }
            }

            throw new DeadlockDetectedException(Describe(Environment.CurrentManagedThreadId, cycle!));
        }

        private static List<Waiter>? FindCycle(Waiter start)
        {
            var chain = new List<Waiter> { start };
            var holder = start.Target.HolderThread;
            while (holder != 0)
            {
                if (holder == start.Thread)
                {
                    return chain;
                }

                // A cycle this thread isn't part of is broken by one of its members.
                if (!_waiters.TryGetValue(holder, out var next) || chain.Contains(next))
                {
                    return null;
                }

                chain.Add(next);
                holder = next.Target.HolderThread;
            }

            return null;
        }

        private static bool HasSameWaits(List<Waiter> first, List<Waiter> second)
        {
            if (first.Count != second.Count)
            {
                return false;
            }

            // Each thread is in a chain once, so the same set of waits is the same cycle, from whichever
            // member it was found.
            foreach (var waiter in first)
            {
                if (!second.Contains(waiter))
                {
                    return false;
                }
            }

            return true;
        }

        private static Waiter ChooseVictim(List<Waiter> cycle)
        {
            var victim = cycle[0];
            foreach (var candidate in cycle)
            {
                if ((victim.IsPreparing && !candidate.IsPreparing)
                    || (victim.IsPreparing == candidate.IsPreparing && candidate.Thread < victim.Thread))
                {
                    victim = candidate;
                }
            }

            return victim;
        }

        private static string Describe(int thread, List<Waiter> cycle)
        {
            // Each waiter's target is held by the next in the chain, and the last one's by the first.
            var waits = cycle.Select(w => string.Format(CultureInfo.CurrentCulture, DeadlockDetectorResources.ThreadWaiting, w.Thread, w.Target.Describe()));
            return string.Format(CultureInfo.CurrentCulture, DeadlockDetectorResources.DeadlockDetected, thread, string.Join("; ", waits));
        }

        private void Abort(List<Waiter> cycle)
        {
            _abortedBy = cycle;
            Target.Wake();
        }
    }
}
