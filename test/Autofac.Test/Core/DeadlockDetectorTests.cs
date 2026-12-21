// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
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
        var message = Assert.IsType<DeadlockDetectedException>(Record.Exception(() => cycle.Mine.Check())).Message;
        Assert.Contains($"thread {Environment.CurrentManagedThreadId} for", message, StringComparison.Ordinal);
        Assert.Contains($"thread {cycle.OtherThread} for", message, StringComparison.Ordinal);
    }

    [Fact]
    public void DescribeService_AnyKey()
    {
        Assert.Equal("AnyKey (System.String)", DeadlockDetector.DescribeService(new KeyedService(KeyedService.AnyKey, typeof(string))));
    }

    [Fact]
    public void DescribeService_CustomKey()
    {
        // Issue #1500: the message is made while the thread holds its locks, so a key's ToString, which
        // can wait for another thread in the cycle, mustn't run.
        var key = new CountingKey();

        var description = DeadlockDetector.DescribeService(new KeyedService(key, typeof(string)));

        Assert.Equal(typeof(CountingKey).FullName + " (System.String)", description);
        Assert.Equal(0, key.Calls);
    }

    [Fact]
    public void DescribeService_EnumKey()
    {
        Assert.Equal("Monday (System.String)", DeadlockDetector.DescribeService(new KeyedService(DayOfWeek.Monday, typeof(string))));
    }

    [Fact]
    public void DescribeService_FlagsKey()
    {
        Assert.Equal("Read, Write (System.String)", DeadlockDetector.DescribeService(new KeyedService(Access.Read | Access.Write, typeof(string))));
    }

    [Fact]
    public void DescribeService_FlagsKeyThatOverlappingNamesDoNotMakeUp()
    {
        // Issue #1500: Enum.ToString would format this value with the current culture, which can run
        // application code while the thread holds its locks.
        var culture = new CountingCulture();
        var original = CultureInfo.CurrentCulture;
        string description;
        CultureInfo.CurrentCulture = culture;
        try
        {
            description = DeadlockDetector.DescribeService(new KeyedService(Overlapping.A | Overlapping.B, typeof(string)));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }

        Assert.Equal("-1 (System.String)", description);
        Assert.Equal(0, culture.Calls);
    }

    [Fact]
    public void DescribeService_FlagsKeyWithAlias()
    {
        var key = Aliased.Read | Aliased.Write;

        Assert.Equal(key.ToString() + " (System.String)", DeadlockDetector.DescribeService(new KeyedService(key, typeof(string))));
    }

    [Fact]
    public void DescribeService_FlagsKeyWithNegativeMember()
    {
        var key = Signed.Min | Signed.One;

        Assert.Equal(key.ToString() + " (System.String)", DeadlockDetector.DescribeService(new KeyedService(key, typeof(string))));
    }

    [Fact]
    public void DescribeService_FlagsKeyWithUnnamedBits()
    {
        Assert.Equal("5 (System.String)", DeadlockDetector.DescribeService(new KeyedService((Access)5, typeof(string))));
    }

    [Fact]
    public void DescribeService_FlagsKeyWithZeroMember()
    {
        var key = WithNone.Read | WithNone.Write;

        Assert.Equal("Read, Write (System.String)", DeadlockDetector.DescribeService(new KeyedService(key, typeof(string))));
    }

    [Fact]
    public void DescribeService_GuidKey()
    {
        var key = Guid.NewGuid();

        Assert.Equal(key.ToString() + " (System.String)", DeadlockDetector.DescribeService(new KeyedService(key, typeof(string))));
    }

    [Fact]
    public void DescribeService_IntKey()
    {
        Assert.Equal("-1234 (System.String)", DeadlockDetector.DescribeService(new KeyedService(-1234, typeof(string))));
    }

    [Fact]
    public void DescribeService_NonFlagsKeyThatNamesWouldMakeUp()
    {
        Assert.Equal("3 (System.String)", DeadlockDetector.DescribeService(new KeyedService((Plain)3, typeof(string))));
    }

    [Fact]
    public void DescribeService_OtherService()
    {
        Assert.Equal(typeof(OtherService).FullName, DeadlockDetector.DescribeService(new OtherService()));
    }

    [Fact]
    public void DescribeService_StringKey()
    {
        Assert.Equal("name (System.String)", DeadlockDetector.DescribeService(new KeyedService("name", typeof(string))));
    }

    [Fact]
    public void DescribeService_TypeKey()
    {
        Assert.Equal("System.Int32 (System.String)", DeadlockDetector.DescribeService(new KeyedService(typeof(int), typeof(string))));
    }

    [Fact]
    public void DescribeService_TypedService()
    {
        Assert.Equal(typeof(List<int>).FullName, DeadlockDetector.DescribeService(new TypedService(typeof(List<int>))));
    }

    [Fact]
    public void DescribeService_UlongFlagsKey()
    {
        var key = Wide.Low | Wide.High;

        Assert.Equal("Low, High (System.String)", DeadlockDetector.DescribeService(new KeyedService(key, typeof(string))));
    }

    [Fact]
    public void DescribeService_UlongFlagsKeyWithUnnamedBits()
    {
        Assert.Equal("9223372036854775810 (System.String)", DeadlockDetector.DescribeService(new KeyedService(Wide.High | (Wide)2, typeof(string))));
    }

    [Fact]
    public void DescribeService_UnnamedEnumKey()
    {
        Assert.Equal("-1 (System.String)", DeadlockDetector.DescribeService(new KeyedService((DayOfWeek)(-1), typeof(string))));
    }

    [Fact]
    public void DescribeType_TypeThatIsNotARuntimeType()
    {
        // Issue #1500: a Type the application made can run its own code to give its name.
        var type = new CountingTypeDelegator();

        Assert.Equal(typeof(CountingTypeDelegator).FullName, DeadlockDetector.DescribeType(type));
        Assert.Equal(0, type.Calls);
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

    private sealed class OtherService : Service
    {
        public override string Description => "other";

        public override bool Equals(object? obj) => obj is OtherService;

        public override int GetHashCode() => 0;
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

    [Flags]
    private enum Access
    {
        Read = 1,
        Write = 2,
    }

    [Flags]
    [SuppressMessage("Design", "CA1069:Enums values should not be duplicated", Justification = "An alias is the case under test.")]
    private enum Aliased
    {
        Read = 1,
        Reading = 1,
        Write = 2,
    }

    [Flags]
    [SuppressMessage("Minor Code Smell", "S4070:Non-flags enums should not be marked with \"FlagsAttribute\"", Justification = "Overlapping flags are the case under test.")]
    private enum Overlapping
    {
        A = -3,
        B = -2,
    }

    private enum Plain
    {
        A = 1,
        B = 2,
    }

    [Flags]
    private enum Signed
    {
        Min = int.MinValue,
        One = 1,
    }

    [Flags]
    private enum Wide : ulong
    {
        Low = 1,
        High = 1UL << 63,
    }

    [Flags]
    private enum WithNone
    {
        None = 0,
        Read = 1,
        Write = 2,
    }

    private sealed class CountingCulture : CultureInfo
    {
        public CountingCulture()
            : base(string.Empty)
        {
        }

        public int Calls
        {
            get; private set;
        }

        public override object? GetFormat(Type? formatType)
        {
            Calls++;
            return base.GetFormat(formatType);
        }
    }

    private sealed class CountingKey
    {
        public int Calls
        {
            get; private set;
        }

        public override string ToString()
        {
            Calls++;
            return nameof(CountingKey);
        }
    }

    private sealed class CountingTypeDelegator : TypeDelegator
    {
        public CountingTypeDelegator()
            : base(typeof(string))
        {
        }

        public int Calls
        {
            get; private set;
        }

        public override string FullName
        {
            get
            {
                Calls++;
                return nameof(CountingTypeDelegator);
            }
        }
    }
}
