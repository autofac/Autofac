// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;
using Autofac.Core.Registration;
using Autofac.Core.Resolving;
using Autofac.Core.Resolving.Pipeline;

namespace Autofac.Features.Decorators;

/// <summary>
/// Service middleware that decorates activated instances of a service.
/// </summary>
internal sealed class DecoratorMiddleware : IResolveMiddleware
{
    private readonly DecoratorService _decoratorService;
    private readonly IComponentRegistration _decoratorRegistration;

    /// <summary>
    /// Initializes a new instance of the <see cref="DecoratorMiddleware"/> class.
    /// </summary>
    /// <param name="decoratorService">The decorator service.</param>
    /// <param name="decoratorRegistration">The decorator registration.</param>
    public DecoratorMiddleware(DecoratorService decoratorService, IComponentRegistration decoratorRegistration)
    {
        _decoratorService = decoratorService ?? throw new ArgumentNullException(nameof(decoratorService));
        _decoratorRegistration = decoratorRegistration ?? throw new ArgumentNullException(nameof(decoratorRegistration));
    }

    /// <inheritdoc/>
    public PipelinePhase Phase => PipelinePhase.Decoration;

    /// <inheritdoc/>
    public override string ToString() => nameof(DecoratorMiddleware) + " [" + _decoratorRegistration.Activator.LimitType.Name + "]";

    /// <inheritdoc/>
    public void Execute(ResolveRequestContext context, Action<ResolveRequestContext> next)
    {
        // Go down the pipeline first, need that instance.
        next(context);

        // Don't do this if we didn't activate an instance (for example because of decorator instance sharing).
        if (context.Instance is null)
        {
            return;
        }

        // Check if decoration is disabled.
        if (context.Registration.Options.HasOption(RegistrationOptions.DisableDecoration))
        {
            return;
        }

        if (context.Operation is not IDependencyTrackingResolveOperation dependencyTrackingResolveOperation)
        {
            // Skipping decorator middleware, since IResolveOperation is not IDependencyTrackingResolveOperation
            // Which contains required functionality EnterNewDependencyDetectionBlock
            return;
        }

        // This middleware is only ever added to IServiceWithType pipelines, so this cast will always succeed.
        var swt = (IServiceWithType)context.Service;

        var serviceType = swt.ServiceType;

        if (context.DecoratorContext is null)
        {
            context.DecoratorContext = DecoratorContext.Create(context, context.Instance.GetType(), serviceType, context.Instance);
        }
        else if (context.DecoratorContext.DecoratorApplied)
        {
            // Update the context with the previous decorator's output.
            // Doing this here, rather than in the decorator middleware that resulted in the instance
            // means we do not need to needlessly update the decorator context on the final decorator.
            // A previous decorator whose condition was not met produced no output, so there is nothing to record.
            context.DecoratorContext = context.DecoratorContext.UpdateContext(context.Instance);
        }

        if (!_decoratorService.Condition(context.DecoratorContext))
        {
            return;
        }

        // Issue 1330: A component registered with multiple services may need to
        // be decorated when resolved in a different context. Lambda registered
        // decorators assume an exact typed parameter but the multi-service
        // registered decorators need the resolved version that can determine
        // compatibility by casting.
        //
        // Issue 1459: The compatible parameter must only supply the decorated
        // instance to constructor parameters that the instance can actually be
        // assigned to. A parameter typed as a more derived service than the one
        // being decorated (for example, a sub-interface) satisfies
        // IsAssignableFrom on the parameter type, but the decorated instance may
        // not actually be of that more derived type. In that case the parameter
        // should fall through to normal autowiring rather than receiving the
        // decorated instance (which would otherwise throw an InvalidCastException).
        var currentInstance = context.DecoratorContext.CurrentInstance;
        var typedServiceParameter = new TypedParameter(serviceType, currentInstance);
        var compatibleServiceParameter = new CompatibleServiceParameter(serviceType, currentInstance);
        var contextParameter = new TypedParameter(typeof(IDecoratorContext), context.DecoratorContext);

        Parameter[] resolveParameters;

        if (context.Parameters is Parameter[] existingParameters)
        {
            // Copying the array directly avoids allocating an enumerator for it.
            resolveParameters = new Parameter[existingParameters.Length + 3];
            existingParameters.CopyTo(resolveParameters, 0);
        }
        else
        {
            resolveParameters = new Parameter[context.Parameters.Count() + 3];
            var idx = 0;

            foreach (var existing in context.Parameters)
            {
                resolveParameters[idx] = existing;
                idx++;
            }
        }

        resolveParameters[resolveParameters.Length - 3] = typedServiceParameter;
        resolveParameters[resolveParameters.Length - 2] = compatibleServiceParameter;
        resolveParameters[resolveParameters.Length - 1] = contextParameter;

        // We're going to define a service registration that does not contain any service
        // pipeline additions.
        // Adding a service pipeline middleware to a decorator service is not valid anyway.
        var resolveRequest = new ResolveRequest(
            _decoratorService,
            new ServiceRegistration(ServicePipelines.DefaultServicePipeline, _decoratorRegistration),
            resolveParameters,
            context.Registration);

        using (dependencyTrackingResolveOperation.EnterNewDependencyDetectionBlock())
        {
            var decoratedInstance = context.ResolveComponent(resolveRequest);

            context.Instance = decoratedInstance;
        }

        context.DecoratorContext.DecoratorApplied = true;
    }
}
