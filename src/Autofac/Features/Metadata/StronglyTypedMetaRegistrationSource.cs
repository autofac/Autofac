// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Reflection;
using Autofac.Builder;
using Autofac.Core;
using Autofac.Core.Registration;
using Autofac.Util;
using Autofac.Util.Cache;

namespace Autofac.Features.Metadata;

/// <summary>
/// Support the <see cref="Meta{T, TMetadata}"/>
/// types automatically whenever type T is registered with the container.
/// Metadata values come from the component registration's metadata.
/// </summary>
internal sealed class StronglyTypedMetaRegistrationSource : IRegistrationSource
{
    private const string ReflectionCacheName = $"{nameof(StronglyTypedMetaRegistrationSource)}.Cache";

    private static readonly MethodInfo _createMetaRegistrationMethod = typeof(StronglyTypedMetaRegistrationSource).GetDeclaredMethod(nameof(CreateMetaRegistration));

    private delegate IComponentRegistration RegistrationCreator(Service providedService, Service valueService, ServiceRegistration valueRegistration);

    /// <inheritdoc/>
    public bool IsAdapterForIndividualComponents => true;

    /// <inheritdoc/>
    [UnconditionalSuppressMessage(
        "AOT",
        "IL3050:RequiresDynamicCode",
        Justification = "This source is registered for every container but only builds the Meta<T, TMetadata> registration via MakeGenericMethod when a consumer actually resolves that relationship. The closed-type resolve path never reaches this. Consumers that resolve Meta<T, TMetadata> over value-type arguments take on the dynamic-code requirement.")]
    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2060:MakeGenericMethod",
        Justification = "The generic arguments are the relationship's value and metadata types supplied by the consumer at resolve time; preserving them is the responsibility of the consumer that resolves the relationship.")]
    public IEnumerable<IComponentRegistration> RegistrationsFor(Service service, Func<Service, IEnumerable<ServiceRegistration>> registrationAccessor)
    {
        if (registrationAccessor == null)
        {
            throw new ArgumentNullException(nameof(registrationAccessor));
        }

        if (service is not IServiceWithType swt ||
            !swt.ServiceType.IsGenericTypeDefinedBy(typeof(Meta<,>)))
        {
            return Enumerable.Empty<IComponentRegistration>();
        }

        var genericArguments = swt.ServiceType.GenericTypeArguments.ToArray();
        var valueType = genericArguments[0];
        var metaType = genericArguments[1];

        if (!metaType.IsClass)
        {
            return Enumerable.Empty<IComponentRegistration>();
        }

        var valueService = swt.ChangeType(valueType);

        var methodCache = ReflectionCacheSet.Shared.GetOrCreateCache<ReflectionCacheTupleDictionary<Type, RegistrationCreator>>(ReflectionCacheName);

        var registrationCreator = methodCache.GetOrAdd((valueType, metaType), t =>
        {
            return _createMetaRegistrationMethod.MakeGenericMethod(t.Item1, t.Item2).CreateDelegate<RegistrationCreator>(null);
        });

        return registrationAccessor(valueService)
            .Select(v => registrationCreator.Invoke(service, valueService, v));
    }

    /// <inheritdoc/>
    public override string ToString()
    {
        return MetaRegistrationSourceResources.StronglyTypedMetaRegistrationSourceDescription;
    }

    [UnconditionalSuppressMessage(
        "AOT",
        "IL3050:RequiresDynamicCode",
        Justification = "Builds a strongly-typed Meta<T, TMetadata> metadata view via expression compilation. Reached only when a consumer resolves that relationship through this always-registered implicit source (dispatched by relationship type, which cannot surface the requirement at the consumer's call site). Consumers that resolve Meta<T, TMetadata> take on the dynamic-code requirement.")]
    private static IComponentRegistration CreateMetaRegistration<T, [DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors | DynamicallyAccessedMemberTypes.PublicProperties)] TMetadata>(Service providedService, Service valueService, ServiceRegistration implementation)
    {
        var metadataProvider = MetadataViewProvider.GetMetadataViewProvider<TMetadata>();

        var rb = RegistrationBuilder
            .ForDelegate((c, p) =>
            {
                // Registered handlers can add metadata, and the value is resolved only after it is read.
                implementation.Registration.Target.WaitUntilRegistered();
                var metadata = metadataProvider(implementation.Registration.Target.Metadata);
                return new Meta<T, TMetadata>((T)c.ResolveComponent(new ResolveRequest(valueService, implementation, p)), metadata);
            })
            .As(providedService)
            .Targeting(implementation.Registration);

        return rb.CreateRegistration();
    }
}
