// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core.Registration;
using Autofac.Core.Resolving.Pipeline;
using Autofac.Features.Decorators;

namespace Autofac.Builder;

/// <summary>
/// Collects decorator configuration until the container build registers the decorator.
/// </summary>
/// <typeparam name="TLimit">The most specific type to which instances of the decorator can be cast.</typeparam>
internal sealed class DecoratorRegistrationBuilder<TLimit> : IDecoratorRegistrationBuilder<TLimit>
{
    private readonly Type _serviceType;
    private readonly RegistrationData _registrationData;
    private readonly IResolvePipelineBuilder _pipelineBuilder;
    private readonly Action<IComponentRegistryBuilder, DecoratorService> _register;
    private Func<IDecoratorContext, bool>? _condition;
    private bool _registered;

    /// <summary>
    /// Initializes a new instance of the <see cref="DecoratorRegistrationBuilder{TLimit}"/> class.
    /// </summary>
    /// <param name="serviceType">The service type being decorated.</param>
    /// <param name="registrationData">The registration data of the decorator.</param>
    /// <param name="pipelineBuilder">The resolve pipeline of the decorator.</param>
    /// <param name="condition">The initial decoration condition, if any.</param>
    /// <param name="register">Adds the decorator to the registry, given the decorator service to provide.</param>
    public DecoratorRegistrationBuilder(
        Type serviceType,
        RegistrationData registrationData,
        IResolvePipelineBuilder pipelineBuilder,
        Func<IDecoratorContext, bool>? condition,
        Action<IComponentRegistryBuilder, DecoratorService> register)
    {
        _serviceType = serviceType;
        _registrationData = registrationData;
        _pipelineBuilder = pipelineBuilder;
        _condition = condition;
        _register = register;
    }

    /// <inheritdoc/>
    public Func<IDecoratorContext, bool>? Condition
    {
        get
        {
            ThrowIfRegistered();
            return _condition;
        }

        set
        {
            ThrowIfRegistered();
            _condition = value;
        }
    }

    /// <inheritdoc/>
    public IDictionary<string, object?> Metadata
    {
        get
        {
            ThrowIfRegistered();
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

        ThrowIfRegistered();
        configurationAction(_pipelineBuilder);
        return this;
    }

    /// <summary>
    /// Ends configuration and adds the decorator to the registry. Runs as a container build callback.
    /// </summary>
    /// <param name="registryBuilder">The registry being built.</param>
    /// <remarks>
    /// The registrations share the metadata dictionary, and open generic decorators copy the pipeline on
    /// resolve threads, so neither may change from here on.
    /// </remarks>
    public void Register(IComponentRegistryBuilder registryBuilder)
    {
        _registered = true;
        _register(registryBuilder, new DecoratorService(_serviceType, _condition));
    }

    private void ThrowIfRegistered()
    {
        if (_registered)
        {
            throw new InvalidOperationException(DecoratorRegistrationBuilderResources.ContainerAlreadyBuilt);
        }
    }
}
