// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Test.Core;

public class DeadlockDetectorTests
{
    [Fact]
    public void Check_CycleBrokenBetweenChecks()
    {
        // Issue #1500: a chain that only briefly looks like a cycle must not throw, so a cycle has to
        // be seen on two checks in a row.
        using var cycle = new TwoThreadCycle();
        cycle.Mine.Check();
        cycle.MyTarget.Holder = 0;
        cycle.Mine.Check();
        cycle.MyTarget.Holder = cycle.OtherThread;

        Assert.Null(Record.Exception(() => cycle.Mine.Check()));
        Assert.Null(Record.Exception(() => cycle.Other.Check()));
    }

    [Fact]
    public void Check_CycleOfOtherWaitsBetweenChecks()
    {
        // Issue #1500: a thread that stops waiting and waits again makes a new cycle, which must be
        // seen twice itself.
        using var cycle = new TwoThreadCycle();
        cycle.Mine.Check();
        cycle.WaitAgain();

        Assert.Null(Record.Exception(() => cycle.Mine.Check()));
        Assert.Null(Record.Exception(() => cycle.Other.Check()));
    }

    [Fact]
    public void Check_CycleSeenOnce()
    {
        using var cycle = new TwoThreadCycle();

        Assert.Null(Record.Exception(() => cycle.Mine.Check()));
        Assert.Null(Record.Exception(() => cycle.Other.Check()));
    }

    [Fact]
    public void Check_CycleSeenTwice()
    {
        // Issue #1500: exactly one thread in the cycle throws; the other is told to by the first to see
        // the cycle confirmed.
        using var cycle = new TwoThreadCycle();
        cycle.Mine.Check();

        var errors = new[] { Record.Exception(() => cycle.Mine.Check()), Record.Exception(() => cycle.Other.Check()) };

        Assert.IsType<DeadlockDetectedException>(Assert.Single(errors, error => error is not null));
    }

    [Fact]
    public void Check_CycleThroughPreparingThread()
    {
        // Issue #1500: a thread raising a registered event or building a pipeline is not chosen when
        // another can be, because an exception there leaves the component without a pipeline.
        using var cycle = new TwoThreadCycle(otherIsPreparing: true);
        cycle.Other.Check();

        Assert.Null(Record.Exception(() => cycle.Other.Check()));
        Assert.IsType<DeadlockDetectedException>(Record.Exception(() => cycle.Mine.Check()));
    }

    /// <summary>
    /// This thread and another, each recorded as waiting for something the other holds.
    /// </summary>
    private sealed class TwoThreadCycle : IDisposable
    {
        private readonly ManualResetEventSlim _release = new();

        private readonly AutoResetEvent _waitAgain = new(false);

        private readonly AutoResetEvent _waiting = new(false);

        private readonly Thread _thread;

        public TwoThreadCycle(bool otherIsPreparing = false)
        {
            OtherTarget = new StubTarget { Holder = Environment.CurrentManagedThreadId };
            _thread = new Thread(() =>
            {
                if (otherIsPreparing)
                {
                    DeadlockDetector.BeginPreparing();
                }

                Other = DeadlockDetector.BeginWait(OtherTarget);
                _waiting.Set();
                while (WaitHandle.WaitAny(new[] { _release.WaitHandle, _waitAgain }) == 1)
                {
                    DeadlockDetector.EndWait(Other);
                    Other = DeadlockDetector.BeginWait(OtherTarget);
                    _waiting.Set();
                }
            })
            {
                IsBackground = true,
            };
            _thread.Start();
            _waiting.WaitOne();
            OtherThread = _thread.ManagedThreadId;
            MyTarget = new StubTarget { Holder = OtherThread };
            Mine = DeadlockDetector.BeginWait(MyTarget);
        }

        public DeadlockDetector.Waiter Mine
        {
            get;
        }

        public DeadlockDetector.Waiter Other
        {
            get; private set;
        } = null!;

        public int OtherThread
        {
            get;
        }

        public StubTarget MyTarget
        {
            get;
        }

        public StubTarget OtherTarget
        {
            get;
        }

        public void Dispose()
        {
            DeadlockDetector.EndWait(Mine);
            DeadlockDetector.EndWait(Other);
            _release.Set();
            _thread.Join();
            _release.Dispose();
            _waitAgain.Dispose();
            _waiting.Dispose();
        }

        /// <summary>
        /// Has the other thread stop waiting and wait again for the same target.
        /// </summary>
        public void WaitAgain()
        {
            _waitAgain.Set();
            _waiting.WaitOne();
        }
    }

    private sealed class StubTarget : IDeadlockWaitTarget
    {
        public int Holder
        {
            get; set;
        }

        public int HolderThread => Holder;

        public string Describe() => "a stub";

        public void Wake()
        {
        }
    }
}
