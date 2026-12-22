// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Reflection;

namespace Autofac.Core;

/// <summary>
/// Defines an individual store of cached reflection data.
/// </summary>
public interface IReflectionCache
{
    /// <summary>
    /// Gets a value indicating when the cache is used.
    /// </summary>
    ReflectionCacheUsage Usage
    {
        get;
    }

    /// <summary>
    /// Clear the cache.
    /// </summary>
    void Clear();

    /// <summary>
    /// Conditionally clear the cache, based on the provided predicate.
    /// </summary>
    /// <param name="predicate">A predicate that returns true for cache entries that should be cleared.</param>
    void Clear(ReflectionCacheClearPredicate predicate);
}
