// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core.Activators.Reflection;
using Autofac.Core.Resolving.Pipeline;

namespace Autofac.Core.Resolving.Middleware;

/// <summary>
/// Injects properties into newly activated instances, for <c>PropertiesAutowired</c>.
/// </summary>
/// <remarks>
/// The reflection activator looks for this middleware when the container is built, so that a registration allowing
/// circular dependencies also sets its required properties once the resolve has finished (issue #1380).
/// </remarks>
internal sealed class PropertiesAutowiredMiddleware : IResolveMiddleware
{
    private readonly IPropertySelector _propertySelector;

    /// <summary>
    /// Initializes a new instance of the <see cref="PropertiesAutowiredMiddleware"/> class.
    /// </summary>
    /// <param name="propertySelector">Selects the properties to inject.</param>
    /// <param name="allowCircularDependencies">Whether to inject properties once the whole resolve has finished.</param>
    public PropertiesAutowiredMiddleware(IPropertySelector propertySelector, bool allowCircularDependencies)
    {
        _propertySelector = propertySelector;
        AllowCircularDependencies = allowCircularDependencies;
    }

    /// <summary>
    /// Gets a value indicating whether properties are injected once the whole resolve has finished.
    /// </summary>
    public bool AllowCircularDependencies
    {
        get;
    }

    /// <inheritdoc/>
    public PipelinePhase Phase => PipelinePhase.Activation;

    /// <inheritdoc/>
    public void Execute(ResolveRequestContext context, Action<ResolveRequestContext> next)
    {
        // Continue down the pipeline.
        next(context);

        if (!context.NewInstanceActivated)
        {
            return;
        }

        if (AllowCircularDependencies)
        {
            var capturedInstance = context.Instance;
            var propertySelector = _propertySelector;

            // If we are allowing circular deps, then we need to run when all requests have completed (similar to Activated).
            context.RequestCompleting += (o, args) =>
            {
                var eventContext = args.RequestContext;
                AutowiringPropertyInjector.InjectProperties(eventContext, capturedInstance!, propertySelector, eventContext.Parameters);
            };
        }
        else
        {
            AutowiringPropertyInjector.InjectProperties(context, context.Instance!, _propertySelector, context.Parameters);
        }
    }

    /// <inheritdoc/>
    public override string ToString() => "PropertiesAutowired";
}
