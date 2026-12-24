// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP1_0_OR_GREATER
using Autofac.Core.Resolving.Pipeline;

namespace Autofac.Core.Registration;

/// <summary>
/// A load-context scope's copy of a middleware source above it, which the scope asks only about the
/// services it handles itself.
/// </summary>
internal sealed class LocalKeyMiddlewareSource : IServiceMiddlewareSource
{
    private readonly IServiceMiddlewareSource _inner;
    private readonly LoadContextKeyFilter _filter;

    /// <summary>
    /// Initializes a new instance of the <see cref="LocalKeyMiddlewareSource"/> class.
    /// </summary>
    /// <param name="inner">The source above the scope.</param>
    /// <param name="filter">Decides which services the scope handles itself.</param>
    public LocalKeyMiddlewareSource(IServiceMiddlewareSource inner, LoadContextKeyFilter filter)
    {
        _inner = inner;
        _filter = filter;
    }

    /// <inheritdoc/>
    public void ProvideMiddleware(Service service, IComponentRegistryServices availableServices, IResolvePipelineBuilder pipelineBuilder)
    {
        if (_filter.IsLocal(service))
        {
            _inner.ProvideMiddleware(service, availableServices, pipelineBuilder);
        }
    }

    /// <inheritdoc/>
    public override string ToString() => _inner.ToString() ?? string.Empty;
}
#endif
