// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using Autofac.Core;

namespace Autofac.Features.LazyDependencies;

/// <summary>
/// Support the <see cref="Lazy{T}"/>
/// type automatically whenever type T is registered with the container.
/// When a dependency of a lazy type is used, the instantiation of the underlying
/// component will be delayed until the Value property is first accessed.
/// </summary>
internal sealed class LazyRegistrationSource : ImplicitRegistrationSource
{
    private static readonly TypedService _componentContextService = new(typeof(IComponentContext));

    /// <summary>
    /// Initializes a new instance of the <see cref="LazyRegistrationSource"/> class.
    /// </summary>
    public LazyRegistrationSource()
        : base(typeof(Lazy<>))
    {
    }

    /// <inheritdoc/>
    public override string Description => LazyRegistrationSourceResources.LazyRegistrationSourceDescription;

    /// <inheritdoc/>
    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2091:UnrecognizedReflectionPattern",
        Justification = "Lazy<T> nominally wants a public parameterless constructor on T, but this Lazy is constructed with an explicit value factory that resolves T through the container - T's own constructor is never invoked by Lazy<T> here.")]
    protected override object ResolveInstance<T>(IComponentContext ctx, in ResolveRequest request)
    {
        var capturedContext = (IComponentContext)ctx.ResolveService(_componentContextService);
        var requestCopy = request;
        return new Lazy<T>(() => (T)capturedContext.ResolveComponent(requestCopy));
    }
}
