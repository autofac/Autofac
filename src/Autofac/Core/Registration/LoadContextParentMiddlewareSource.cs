// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP1_0_OR_GREATER
using Autofac.Core.Resolving.Pipeline;

namespace Autofac.Core.Registration;

/// <summary>
/// Links a load-context scope to the middleware of the registry above it for every service the scope
/// doesn't look up itself.
/// </summary>
[SuppressMessage("Microsoft.ApiDesignGuidelines", "CA2213", Justification = "The creator of the component registry is responsible for disposal.")]
internal sealed class LoadContextParentMiddlewareSource : IServiceMiddlewareSource
{
    private readonly LoadContextBoundary _boundary;

    /// <summary>
    /// Initializes a new instance of the <see cref="LoadContextParentMiddlewareSource"/> class.
    /// </summary>
    /// <param name="registry">The registry above the scope.</param>
    /// <param name="boundary">Decides which services the scope looks up itself.</param>
    public LoadContextParentMiddlewareSource(IComponentRegistry registry, LoadContextBoundary boundary)
    {
        Registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _boundary = boundary;
    }

    /// <summary>
    /// Gets the registry above the scope.
    /// </summary>
    public IComponentRegistry Registry
    {
        get;
    }

    /// <inheritdoc/>
    public void ProvideMiddleware(Service service, IComponentRegistryServices availableServices, IResolvePipelineBuilder pipelineBuilder)
    {
        if (!_boundary.LooksUpInScope(service))
        {
            pipelineBuilder.UseRange(Registry.ServiceMiddlewareFor(service));
        }
    }
}
#endif
