// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP1_0_OR_GREATER
using Autofac.Core.Resolving.Pipeline;

namespace Autofac.Core.Registration;

/// <summary>
/// Links a load-context scope to the middleware of the registry above it for every service the scope
/// doesn't handle itself.
/// </summary>
[SuppressMessage("Microsoft.ApiDesignGuidelines", "CA2213", Justification = "The creator of the component registry is responsible for disposal.")]
internal sealed class LoadContextParentMiddlewareSource : IServiceMiddlewareSource
{
    private readonly LoadContextKeyFilter _filter;

    /// <summary>
    /// Initializes a new instance of the <see cref="LoadContextParentMiddlewareSource"/> class.
    /// </summary>
    /// <param name="registry">The registry above the scope.</param>
    /// <param name="filter">Decides which services the scope handles itself.</param>
    public LoadContextParentMiddlewareSource(IComponentRegistry registry, LoadContextKeyFilter filter)
    {
        Registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _filter = filter;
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
        if (!_filter.IsLocal(service))
        {
            pipelineBuilder.UseRange(Registry.ServiceMiddlewareFor(service));
        }
    }
}
#endif
