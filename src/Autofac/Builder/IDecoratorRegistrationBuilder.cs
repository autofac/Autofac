// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core.Resolving.Pipeline;
using Autofac.Features.Decorators;

namespace Autofac.Builder;

/// <summary>
/// Configures a decorator registration.
/// </summary>
/// <typeparam name="TLimit">The most specific type to which instances of the decorator can be cast.</typeparam>
/// <remarks>
/// <para>
/// Unlike <see cref="IRegistrationBuilder{TLimit, TActivatorData, TRegistrationStyle}"/>, this offers no
/// service, key, or lifetime configuration: a decorator provides only the service it decorates, and
/// takes its lifetime from the component it decorates.
/// </para>
/// <para>
/// The registration is created when the container is built, so configuration applied any time before
/// then takes effect. Every member throws <see cref="InvalidOperationException"/> after that.
/// </para>
/// </remarks>
public interface IDecoratorRegistrationBuilder<out TLimit>
{
    /// <summary>
    /// Gets or sets the condition that determines whether the decorator is applied.
    /// </summary>
    /// <value>
    /// A function that, given an <see cref="IDecoratorContext"/>, returns <see langword="true"/> if the
    /// decorator should be applied; or <see langword="null"/> to apply it always.
    /// </value>
    /// <remarks>
    /// This starts as the condition passed to <c>RegisterDecorator</c>, so it can be read to combine
    /// another condition with it. To replace it, prefer
    /// <see cref="Autofac.RegistrationExtensions.WithCondition{T}(IDecoratorRegistrationBuilder{T}, Func{IDecoratorContext, bool})"/>.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// Thrown if the container has already been built.
    /// </exception>
    Func<IDecoratorContext, bool>? Condition
    {
        get;
        set;
    }

    /// <summary>
    /// Gets the metadata of the decorator registration.
    /// </summary>
    /// <remarks>
    /// Use this to read or replace a value already present. To add one, prefer
    /// <see cref="Autofac.RegistrationExtensions.WithMetadata{T}(IDecoratorRegistrationBuilder{T}, string, object)"/>.
    /// </remarks>
    /// <exception cref="InvalidOperationException">
    /// Thrown if the container has already been built.
    /// </exception>
    IDictionary<string, object?> Metadata
    {
        get;
    }

    /// <summary>
    /// Configures the resolve pipeline of the decorator registration.
    /// </summary>
    /// <param name="configurationAction">An action that adds middleware to the decorator's pipeline.</param>
    /// <returns>The builder, to allow continued configuration.</returns>
    /// <remarks>
    /// The middleware runs when the decorator is activated, so it sees, and can replace, the decorator
    /// instance rather than the component being decorated.
    /// </remarks>
    /// <exception cref="ArgumentNullException">
    /// Thrown if <paramref name="configurationAction" /> is <see langword="null" />.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// Thrown if the container has already been built.
    /// </exception>
    IDecoratorRegistrationBuilder<TLimit> ConfigurePipeline(Action<IResolvePipelineBuilder> configurationAction);
}
