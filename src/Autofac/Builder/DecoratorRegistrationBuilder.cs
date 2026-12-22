// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core.Resolving.Pipeline;
using Autofac.Features.Decorators;

namespace Autofac.Builder;

/// <summary>
/// Collects decorator configuration until the container build turns it into a registration.
/// </summary>
/// <typeparam name="TLimit">The most specific type to which instances of the decorator can be cast.</typeparam>
internal sealed class DecoratorRegistrationBuilder<TLimit> : IDecoratorRegistrationBuilder<TLimit>
{
    private readonly RegistrationData _registrationData;
    private readonly IResolvePipelineBuilder _pipelineBuilder;
    private Func<IDecoratorContext, bool>? _condition;
    private bool _built;

    /// <summary>
    /// Initializes a new instance of the <see cref="DecoratorRegistrationBuilder{TLimit}"/> class.
    /// </summary>
    /// <param name="registrationData">The registration data of the decorator.</param>
    /// <param name="pipelineBuilder">The resolve pipeline of the decorator.</param>
    /// <param name="condition">The initial decoration condition, if any.</param>
    public DecoratorRegistrationBuilder(RegistrationData registrationData, IResolvePipelineBuilder pipelineBuilder, Func<IDecoratorContext, bool>? condition)
    {
        _registrationData = registrationData;
        _pipelineBuilder = pipelineBuilder;
        _condition = condition;
    }

    /// <inheritdoc/>
    public IDictionary<string, object?> Metadata
    {
        get
        {
            ThrowIfBuilt();
            return _registrationData.Metadata;
        }
    }

    /// <inheritdoc/>
    public IDecoratorRegistrationBuilder<TLimit> ConfigurePipeline(Action<IResolvePipelineBuilder> configurationAction)
    {
        if (configurationAction is null)
        {
            throw new ArgumentNullException(nameof(configurationAction));
        }

        ThrowIfBuilt();
        configurationAction(_pipelineBuilder);
        return this;
    }

    /// <inheritdoc/>
    public IDecoratorRegistrationBuilder<TLimit> WithCondition(Func<IDecoratorContext, bool> condition)
    {
        if (condition is null)
        {
            throw new ArgumentNullException(nameof(condition));
        }

        ThrowIfBuilt();
        _condition = condition;
        return this;
    }

    /// <summary>
    /// Ends configuration and creates the decorator service, carrying the configured condition.
    /// </summary>
    /// <param name="serviceType">The service type being decorated.</param>
    /// <returns>The decorator service.</returns>
    /// <remarks>
    /// The built registrations share the metadata dictionary, and open generic decorators clone the
    /// pipeline on resolve threads, so neither may change from here on.
    /// </remarks>
    public DecoratorService Build(Type serviceType)
    {
        _built = true;
        return new DecoratorService(serviceType, _condition);
    }

    private void ThrowIfBuilt()
    {
        if (_built)
        {
            throw new InvalidOperationException(DecoratorRegistrationBuilderResources.ContainerAlreadyBuilt);
        }
    }
}
