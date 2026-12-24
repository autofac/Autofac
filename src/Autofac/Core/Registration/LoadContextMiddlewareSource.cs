// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NETCOREAPP1_0_OR_GREATER
using System.Runtime.Loader;
using Autofac.Core.Resolving.Pipeline;

namespace Autofac.Core.Registration;

/// <summary>
/// Provides a load-context scope with middleware from the registry above it, without that registry
/// coming to reference types from the scope's <see cref="AssemblyLoadContext"/>.
/// </summary>
/// <remarks>
/// Mirrors <see cref="LoadContextRegistrySource"/>: for a service key involving a context nobody above
/// owns, the scope asks the middleware sources above itself.
/// </remarks>
[SuppressMessage("Microsoft.ApiDesignGuidelines", "CA2213", Justification = "The creator of the component registry is responsible for disposal.")]
internal sealed class LoadContextMiddlewareSource : IServiceMiddlewareSource
{
    private readonly IComponentRegistry _registry;
    private readonly AssemblyLoadContext[] _ownedAbove;

    /// <summary>
    /// Initializes a new instance of the <see cref="LoadContextMiddlewareSource"/> class.
    /// </summary>
    /// <param name="registry">The registry above the scope.</param>
    /// <param name="ownedAbove">The contexts owned by load-context scopes at or above <paramref name="registry"/>.</param>
    public LoadContextMiddlewareSource(IComponentRegistry registry, AssemblyLoadContext[] ownedAbove)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _ownedAbove = ownedAbove;
    }

    /// <summary>
    /// Gets the registry above the scope.
    /// </summary>
    public IComponentRegistry Registry => _registry;

    /// <inheritdoc/>
    public void ProvideMiddleware(Service service, IComponentRegistryServices availableServices, IResolvePipelineBuilder pipelineBuilder)
    {
        if (LoadContextKey.IsLocal(service, _ownedAbove))
        {
            ProvideMiddlewareForLocalKey(_registry, service, availableServices, pipelineBuilder);
        }
        else
        {
            pipelineBuilder.UseRange(_registry.ServiceMiddlewareFor(service));
        }
    }

    private static void ProvideMiddlewareForLocalKey(IComponentRegistry registry, Service service, IComponentRegistryServices availableServices, IResolvePipelineBuilder pipelineBuilder)
    {
        // A registry that already has the service holds its types, so asking it costs nothing more.
        if (registry is not ComponentRegistry componentRegistry || componentRegistry.HasServiceInfo(service))
        {
            pipelineBuilder.UseRange(registry.ServiceMiddlewareFor(service));
            return;
        }

        foreach (var source in registry.ServiceMiddlewareSources)
        {
            switch (source)
            {
                case ExternalRegistryServiceMiddlewareSource external:
                    ProvideMiddlewareForLocalKey(external.Registry, service, availableServices, pipelineBuilder);
                    break;
                case LoadContextMiddlewareSource loadContext:
                    ProvideMiddlewareForLocalKey(loadContext.Registry, service, availableServices, pipelineBuilder);
                    break;
                default:
                    source.ProvideMiddleware(service, availableServices, pipelineBuilder);
                    break;
            }
        }
    }
}
#endif
