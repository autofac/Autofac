// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Globalization;
using Autofac.Core.Resolving;

namespace Autofac.Test.Core.Resolving;

public class SegmentedStackTests
{
    [Fact]
    public void Any_EmptyStack()
    {
        var stack = new SegmentedStack<string>();

        Assert.False(stack.Any("1", static (item, target) => item == target));
    }

    [Fact]
    public void Any_ItemInPreviousSegment()
    {
        var stack = new SegmentedStack<string>();
        stack.Push("1");
        stack.Push("2");

        using (stack.EnterSegment())
        {
            Assert.False(stack.Any("1", static (item, target) => item == target));

            stack.Push("3");

            Assert.True(stack.Any("3", static (item, target) => item == target));
            Assert.False(stack.Any("2", static (item, target) => item == target));

            stack.Pop();
        }

        Assert.True(stack.Any("2", static (item, target) => item == target));
    }

    [Fact]
    public void Any_MatchingItem()
    {
        var stack = new SegmentedStack<string>();
        stack.Push("1");
        stack.Push("2");
        stack.Push("3");

        Assert.True(stack.Any("1", static (item, target) => item == target));
        Assert.True(stack.Any("3", static (item, target) => item == target));
        Assert.False(stack.Any("4", static (item, target) => item == target));
    }

    [Fact]
    public void Count_NewStack()
    {
        var stack = new SegmentedStack<string>();

        Assert.Equal(0, stack.Count);
        Assert.Empty(stack);
        Assert.Throws<InvalidOperationException>(() => stack.Pop());
    }

    [Fact]
    public void Count_Segments()
    {
        var stack = new SegmentedStack<string>();

        stack.Push("1");
        stack.Push("2");
        stack.Push("3");

        Assert.Equal(3, stack.Count);

        using (stack.EnterSegment())
        {
            Assert.Equal(0, stack.Count);

            stack.Push("4");
            stack.Push("5");
            stack.Push("6");

            Assert.Equal(3, stack.Count);

            stack.Pop();
            stack.Pop();
            stack.Pop();

            Assert.Equal(0, stack.Count);
        }

        Assert.Equal(3, stack.Count);
    }

    [Fact]
    public void EnterSegment_NewSegment()
    {
        var stack = new SegmentedStack<string>();

        stack.Push("1");
        stack.Push("2");
        stack.Push("3");

        using (stack.EnterSegment())
        {
            Assert.Equal(stack, Enumerable.Empty<string>());

            stack.Push("4");
            stack.Push("5");
            stack.Push("6");

            Assert.Equal(stack, new[] { "6", "5", "4" });

            stack.Pop();
            stack.Pop();
            stack.Pop();

            Assert.Equal(stack, Enumerable.Empty<string>());
        }

        Assert.Equal(stack, new[] { "3", "2", "1" });
    }

    [Fact]
    public void ExitSegment_UnpoppedItems()
    {
        var stack = new SegmentedStack<string>();

        stack.Push("1");
        stack.Push("2");
        stack.Push("3");

        Assert.Equal(3, stack.Count);

        var segment = stack.EnterSegment();

        Assert.Equal(0, stack.Count);

        stack.Push("4");
        stack.Push("5");
        stack.Push("6");

        Assert.Equal(3, stack.Count);

        stack.Pop();

        Assert.Throws<InvalidOperationException>(() => segment.Dispose());
    }

    [Fact]
    public void GetEnumerator_Items()
    {
        var stack = new SegmentedStack<string>();

        stack.Push("1");
        stack.Push("2");
        stack.Push("3");

        Assert.Equal(stack, new[] { "3", "2", "1" });
    }

    [Fact]
    public void GetEnumerator_SingleItem()
    {
        var stack = new SegmentedStack<string>();

        stack.Push("1");

        Assert.Equal(new[] { "1" }, stack);

        stack.Push("2");

        using (stack.EnterSegment())
        {
            stack.Push("3");

            Assert.Equal(new[] { "3" }, stack);

            stack.Pop();
        }
    }

    [Fact]
    public void Pop_EmptiedStackNotSharedWithOtherStacks()
    {
        // An emptied stack hands its array on to the next stack that pushes on the same thread.
        var first = new SegmentedStack<string>();
        first.Push("1");
        first.Pop();

        var second = new SegmentedStack<string>();
        second.Push("2");
        first.Push("3");

        Assert.Equal(new[] { "2" }, second);
        Assert.Equal(new[] { "3" }, first);
    }

    [Fact]
    public void Pop_EmptySegment()
    {
        var stack = new SegmentedStack<string>();

        stack.Push("1");
        stack.Push("2");
        stack.Push("3");

        using (stack.EnterSegment())
        {
            Assert.Throws<InvalidOperationException>(() => stack.Pop());
        }
    }

    [Fact]
    public void Pop_EmptyStack()
    {
        var stack = new SegmentedStack<string>();

        stack.Push("1");
        stack.Push("2");
        Assert.Equal("2", stack.Pop());
        Assert.Equal("1", stack.Pop());
        Assert.Throws<InvalidOperationException>(() => stack.Pop());
    }

    [Fact]
    public void PushPop_NoSegment()
    {
        var stack = new SegmentedStack<string>();

        stack.Push("1");
        stack.Push("2");
        stack.Push("3");
        Assert.Equal("3", stack.Pop());
        Assert.Equal("2", stack.Pop());
        Assert.Equal("1", stack.Pop());
    }

    [Fact]
    public void Push_BeyondCapacityInsideSegment()
    {
        var stack = new SegmentedStack<string>();

        stack.Push("1");
        stack.Push("2");
        stack.Push("3");

        var items = Enumerable.Range(4, 20).Select(i => i.ToString(CultureInfo.InvariantCulture)).ToArray();

        using (stack.EnterSegment())
        {
            foreach (var item in items)
            {
                stack.Push(item);
            }

            Assert.Equal(items.Length, stack.Count);
            Assert.Equal(Enumerable.Reverse(items), stack);

            foreach (var item in Enumerable.Reverse(items))
            {
                Assert.Equal(item, stack.Pop());
            }

            Assert.Empty(stack);
        }

        Assert.Equal(new[] { "3", "2", "1" }, stack);
    }

    [Fact]
    public void Push_BeyondInitialCapacity()
    {
        var stack = new SegmentedStack<string>();
        var items = Enumerable.Range(0, 100).Select(i => i.ToString(CultureInfo.InvariantCulture)).ToArray();

        foreach (var item in items)
        {
            stack.Push(item);
        }

        Assert.Equal(items.Length, stack.Count);
        Assert.Equal(Enumerable.Reverse(items), stack);
    }

    [Fact]
    public void Push_EmptiedStack()
    {
        // Grow past the initial capacity so the spare array is a resized one.
        var items = Enumerable.Range(0, 40).Select(i => i.ToString(CultureInfo.InvariantCulture)).ToArray();
        var first = new SegmentedStack<string>();
        foreach (var item in items)
        {
            first.Push(item);
        }

        while (first.Count > 0)
        {
            first.Pop();
        }

        var second = new SegmentedStack<string>();
        foreach (var item in items)
        {
            first.Push(item);
            second.Push(item);
        }

        Assert.Equal(Enumerable.Reverse(items), first);
        Assert.Equal(Enumerable.Reverse(items), second);
    }
}
