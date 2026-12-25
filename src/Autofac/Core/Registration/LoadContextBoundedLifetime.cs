// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP1_0_OR_GREATER
using Autofac.Core.Lifetime;

namespace Autofac.Core.Registration;

/// <summary>
/// A lifetime that shares an instance no higher than a load-context scope, for a registration that the
/// scope's copy of a source above made.
/// </summary>
/// <remarks>
/// The scope the registration's own lifetime picks stands when it is the load-context scope or below it.
/// Any other scope is replaced by the load-context scope, so no scope above it holds the instance.
/// </remarks>
internal sealed class LoadContextBoundedLifetime : IComponentLifetime
{
    private readonly IComponentLifetime _inner;
    private readonly object _loadContextScopeTag;

    /// <summary>
    /// Initializes a new instance of the <see cref="LoadContextBoundedLifetime"/> class.
    /// </summary>
    /// <param name="inner">The lifetime the registration was made with.</param>
    /// <param name="loadContextScopeTag">The tag of the load-context scope, which no scope above it shares.</param>
    public LoadContextBoundedLifetime(IComponentLifetime inner, object loadContextScopeTag)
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

        // The inner lifetime decides, and throws if it has no scope to give.
        var found = _inner.FindScope(mostNestedVisibleScope);

        var loadContextScope = mostNestedVisibleScope;
        while (loadContextScope is not null && !Equals(loadContextScope.Tag, _loadContextScopeTag))
        {
            loadContextScope = loadContextScope.ParentLifetimeScope;
        }

        if (loadContextScope is null)
        {
            return found;
        }

        // The scope found need not be on the resolving chain, so walk up from it.
        for (var next = found; next is not null; next = next.ParentLifetimeScope)
        {
            if (ReferenceEquals(next, loadContextScope))
            {
                return found;
            }
        }

        return loadContextScope;
    }
}
#endif
