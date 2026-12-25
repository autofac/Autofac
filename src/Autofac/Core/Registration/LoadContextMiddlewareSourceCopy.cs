// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP1_0_OR_GREATER
using Autofac.Core.Resolving.Pipeline;

namespace Autofac.Core.Registration;

/// <summary>
/// A load-context scope's copy of a service middleware source in a registry above it, which asks that same
/// source about only the services the scope looks up itself.
/// </summary>
internal sealed class LoadContextMiddlewareSourceCopy : IServiceMiddlewareSource
{
    private readonly IServiceMiddlewareSource _source;
    private readonly LoadContextBoundary _boundary;

    /// <summary>
    /// Initializes a new instance of the <see cref="LoadContextMiddlewareSourceCopy"/> class.
    /// </summary>
    /// <param name="source">The source in a registry above the scope.</param>
    /// <param name="boundary">Decides which services the scope looks up itself.</param>
    public LoadContextMiddlewareSourceCopy(IServiceMiddlewareSource source, LoadContextBoundary boundary)
    {
        _source = source;
        _boundary = boundary;
    }

    /// <inheritdoc/>
    public void ProvideMiddleware(Service service, IComponentRegistryServices availableServices, IResolvePipelineBuilder pipelineBuilder)
    {
        if (_boundary.LooksUpInScope(service))
        {
            _source.ProvideMiddleware(service, availableServices, pipelineBuilder);
        }
    }

    /// <inheritdoc/>
    public override string ToString() => _source.ToString() ?? string.Empty;
}
#endif
