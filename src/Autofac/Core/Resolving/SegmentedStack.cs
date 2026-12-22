// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Collections;
using System.Runtime.CompilerServices;

namespace Autofac.Core.Resolving;

/// <summary>
/// Implements a segmented stack of items, which functions like a regular <see cref="Stack{T}"/>, but allows segments
/// of the stack to be enumerated without including items pushed before the segment.
/// </summary>
/// <typeparam name="T">The item type.</typeparam>
[SuppressMessage("CA1711", "CA1711", Justification = "Breaking API change.")]
public sealed class SegmentedStack<T> : IEnumerable<T>
    where T : class
{
    private const int InitialCapacity = 16;

    // Deep enough for nearly every resolve operation; larger arrays aren't kept for reuse.
    private const int MaxSpareCapacity = InitialCapacity * 4;

    // An emptied stack hands its array to the next stack on the same thread, so a resolve operation
    // doesn't allocate one each time. Arrays move rather than being shared, so this is thread-safe.
    [ThreadStatic]
    private static Entry[]? _spareArray;

    // Items are wrapped in a struct so stores skip the covariant array type check
    // (T is typically an abstract type holding a derived instance, the slow path).
    private Entry[] _array;
    private int _next;
    private int _activeSegmentBase;

    /// <summary>
    /// Initializes a new instance of the <see cref="SegmentedStack{T}"/> class.
    /// </summary>
    public SegmentedStack()
    {
        // Allocated on first push; many resolve operations (e.g. cached shared instances) never push.
        _array = Array.Empty<Entry>();
    }

    /// <summary>
    /// Gets the count of the items in the active segment.
    /// </summary>
    public int Count => _next - _activeSegmentBase;

    /// <summary>
    /// Gets the count of the items in every segment.
    /// </summary>
    internal int TotalCount => _next;

    /// <summary>
    /// Push an item onto the stack.
    /// </summary>
    /// <param name="item">The item.</param>
    public void Push(T item)
    {
        // No null check for item here; internally called method only, known to never be null, and is a very hot path.
        var next = _next;
        var arr = _array;

        // Array bounds checking cast.
        if ((uint)next < (uint)arr.Length)
        {
            arr[next]._item = item;
            _next = next + 1;
        }
        else
        {
            PushWithResize(item);
        }
    }

    /// <summary>
    /// Pop the item at the top of the stack (and return it).
    /// </summary>
    /// <returns>The item that has just been popped.</returns>
    public T Pop()
    {
        var next = _next - 1;
        var array = _array;

        // Array bounds checking cast.
        if ((uint)next >= (uint)array.Length || next < _activeSegmentBase)
        {
            // Cannot pop below the active segment position.
            throw new InvalidOperationException(SegmentedStackResources.CurrentStackSegmentEmpty);
        }

        _next = next;
        var item = array[next]._item;
        array[next]._item = null!;

        if (next == 0)
        {
            // Every slot is clear now. Don't keep an unusually deep stack's array alive on the thread.
            _array = Array.Empty<Entry>();
            if (array.Length <= MaxSpareCapacity)
            {
                ReturnSpareArray(array);
            }
        }

        return item;
    }

    /// <summary>
    /// Enter a new segment. When this method returns <see cref="Count"/> will be zero, and the stack will appear empty.
    /// </summary>
    /// <returns>An <see cref="IDisposable"/> that will return the stack to the previously active segment when disposed.</returns>
    public IDisposable EnterSegment()
    {
        var reset = new StackSegment(this, _activeSegmentBase);

        _activeSegmentBase = _next;

        return reset;
    }

    /// <inheritdoc/>
    public IEnumerator<T> GetEnumerator()
    {
        return new Enumerator(this);
    }

    /// <inheritdoc/>
    IEnumerator IEnumerable.GetEnumerator()
    {
        return new Enumerator(this);
    }

    /// <summary>
    /// Determines whether any item in the active segment matches, without allocating an enumerator.
    /// </summary>
    /// <typeparam name="TArg">The type of the argument passed to <paramref name="match"/>.</typeparam>
    /// <param name="arg">The argument passed to <paramref name="match"/>.</param>
    /// <param name="match">The predicate; pass a static lambda so it isn't allocated per call.</param>
    /// <returns>True if an item matches.</returns>
    internal bool Any<TArg>(TArg arg, Func<T, TArg, bool> match)
    {
        var array = _array;
        for (var i = _next - 1; i >= _activeSegmentBase; i--)
        {
            if (match(array[i]._item, arg))
            {
                return true;
            }
        }

        return false;
    }

    private static Entry[]? TakeSpareArray()
    {
        var spare = _spareArray;
        _spareArray = null;
        return spare;
    }

    private static void ReturnSpareArray(Entry[] array) => _spareArray = array;

    // Do not inline; makes it easier to profile stack resizing.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private void PushWithResize(T item)
    {
        if (_array.Length == 0 && TakeSpareArray() is { } spare)
        {
            _array = spare;
        }
        else
        {
            Array.Resize(ref _array, Math.Max(InitialCapacity, 2 * _array.Length));
        }

        _array[_next]._item = item;
        _next++;
    }

    private readonly struct StackSegment : IDisposable
    {
        private readonly SegmentedStack<T> _stack;
        private readonly int _resetPosition;

        public StackSegment(SegmentedStack<T> stack, int resetPosition)
        {
            _stack = stack;
            _resetPosition = resetPosition;
        }

        [SuppressMessage("S3877", "S3877", Justification = "The intent of this class is to manage a maximum stack depth, so throwing an exception if the stack is not empty when exiting the segment is appropriate.")]
        public void Dispose()
        {
            // If the stack 'next' is not just above the active segment base, then
            // the segment was not fully popped before exiting the segment.
            if (_stack.Count > 0)
            {
                throw new InvalidOperationException(SegmentedStackResources.CannotExitSegmentWithRemainingItems);
            }

            _stack._activeSegmentBase = _resetPosition;
        }
    }

    private struct Enumerator : IEnumerator<T>
    {
        private readonly SegmentedStack<T> _stack;
        private readonly int _activeSegmentBase;
        private int _index;
        private T? _currentElement;

        internal Enumerator(SegmentedStack<T> stack)
        {
            _stack = stack;
            _index = -2;
            _activeSegmentBase = _stack._activeSegmentBase;
            _currentElement = null;
        }

        public readonly T Current
        {
            get
            {
                if (_index < 0)
                {
                    throw new InvalidOperationException(SegmentedStackResources.EnumeratorNotValid);
                }

                return _currentElement!;
            }
        }

        object IEnumerator.Current => Current;

        public void Dispose()
        {
            _index = -1;
        }

        public bool MoveNext()
        {
            var index = _index;

            if (index == -2)
            {
                // Start the enumerator.
                _index = index = _stack._next - 1;

                if (index >= _activeSegmentBase)
                {
                    _currentElement = _stack._array[index]._item;
                    return true;
                }

                return false;
            }

            if (index == -1)
            {
                // Finished.
                return false;
            }

            if (--index >= _activeSegmentBase)
            {
                _currentElement = _stack._array[index]._item;
                _index = index;
                return true;
            }

            _currentElement = null!;
            return false;
        }

        public void Reset()
        {
            _index = -2;
            _currentElement = null!;
        }
    }

    private struct Entry
    {
        public T _item;
    }
}
