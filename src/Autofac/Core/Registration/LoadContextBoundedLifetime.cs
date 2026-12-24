// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP1_0_OR_GREATER
using Autofac.Core.Lifetime;

namespace Autofac.Core.Registration;

/// <summary>
/// A matching-scope lifetime that keeps an instance a load-context scope's registry made at or below that
/// scope, so a scope above it never holds the instance.
/// </summary>
/// <remarks>
/// A scope between the resolving scope and the load-context scope that the inner lifetime matches still
/// gets the instance. Otherwise, a match above the load-context scope is replaced by the load-context scope.
/// </remarks>
internal sealed class LoadContextBoundedLifetime : IComponentLifetime
{
    private readonly MatchingScopeLifetime _inner;
    private readonly object _loadContextScopeTag;

    /// <summary>
    /// Initializes a new instance of the <see cref="LoadContextBoundedLifetime"/> class.
    /// </summary>
    /// <param name="inner">The lifetime the registration was made with.</param>
    /// <param name="loadContextScopeTag">The tag of the load-context scope.</param>
    public LoadContextBoundedLifetime(MatchingScopeLifetime inner, object loadContextScopeTag)
    {
        _inner = inner;
        _loadContextScopeTag = loadContextScopeTag;
    }

    /// <inheritdoc/>
    public ISharingLifetimeScope FindScope(ISharingLifetimeScope mostNestedVisibleScope)
    {
        if (mostNestedVisibleScope == null)
        {
            throw new ArgumentNullException(nameof(mostNestedVisibleScope));
        }

        var next = mostNestedVisibleScope;
        while (next is not null)
        {
            if (_inner.TagsToMatch.Contains(next.Tag))
            {
                return next;
            }

            if (Equals(next.Tag, _loadContextScopeTag))
            {
                // A match above the load-context scope is replaced by it. With none, the inner lifetime throws.
                return _inner.TryFindScope(next) is null ? _inner.FindScope(next) : next;
            }

            next = next.ParentLifetimeScope;
        }

        return _inner.FindScope(mostNestedVisibleScope);
    }
}
#endif
