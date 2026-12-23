// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

namespace Autofac.Specification.Test.LoadContexts.Scenarios;

public sealed class StructComposite<T> : IEnumerable<T>
    where T : struct
{
    private readonly List<T> _items;

    public StructComposite(IEnumerable<IEnumerable<T>> collections) => _items = collections.SelectMany(c => c).ToList();

    public IEnumerator<T> GetEnumerator() => _items.GetEnumerator();

    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => GetEnumerator();
}
