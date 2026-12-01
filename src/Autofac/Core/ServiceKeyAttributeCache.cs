// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

using System.Reflection;
using Autofac.Util;

namespace Autofac.Core;

/// <summary>
/// Caches lookups for <see cref="ServiceKeyAttribute"/> to avoid repeated reflection scans.
/// </summary>
/// <remarks>
/// This class doesn't actually do the caching itself, but provides a single
/// point of access to the cache for both parameters and properties. This is an
/// important distinction because this class is not responsible for flushing
/// reflection info - that's handled by the <see cref="ReflectionCacheSet"/>.
/// </remarks>
internal static class ServiceKeyAttributeCache
{
#if NET
    [SuppressMessage("Major Bug", "S3443:Remove this use of 'GetType' on a 'System.Type'", Justification = "Captures the runtime's RuntimeType class so non-runtime Type implementations can be recognized.")]
    private static readonly Type _runtimeTypeType = typeof(object).GetType();

    // Set once the runtime shows it cannot expose raw metadata, so later assemblies skip the
    // attempt. A race only costs another thread one more attempt.
    private static bool _rawMetadataUnavailable;

    private static ReadOnlySpan<byte> ServiceKeyAttributeNamespace => "Autofac"u8;

    private static ReadOnlySpan<byte> ServiceKeyAttributeName => "ServiceKeyAttribute"u8;
#endif

    /// <summary>
    /// Determines whether a parameter is decorated with <see cref="ServiceKeyAttribute"/>.
    /// </summary>
    /// <param name="parameter">The parameter to inspect.</param>
    /// <returns><see langword="true"/> when the attribute is present; otherwise <see langword="false"/>.</returns>
    public static bool ParameterHasServiceKey(ParameterInfo parameter)
    {
        if (parameter == null)
        {
            throw new ArgumentNullException(nameof(parameter));
        }

        return ReflectionCacheSet.Shared.Internal.ServiceKeyParameterAttributes.GetOrAdd(
            parameter,
            static p =>
            {
                if (p.IsDefined(typeof(ServiceKeyAttribute), inherit: true))
                {
                    return true;
                }

                return p.TryGetDeclaringProperty(out var property) && PropertyHasServiceKey(property);
            });
    }

    /// <summary>
    /// Determines whether a property is decorated with <see cref="ServiceKeyAttribute"/>.
    /// </summary>
    /// <param name="property">The property to inspect.</param>
    /// <returns><see langword="true"/> when the attribute is present; otherwise <see langword="false"/>.</returns>
    public static bool PropertyHasServiceKey(PropertyInfo property)
    {
        if (property == null)
        {
            throw new ArgumentNullException(nameof(property));
        }

        return ReflectionCacheSet.Shared.Internal.ServiceKeyPropertyAttributes.GetOrAdd(
            property,
            static p => p.IsDefined(typeof(ServiceKeyAttribute), inherit: true));
    }

    /// <summary>
    /// Determines whether the constructors and properties declared on a type could carry
    /// <see cref="ServiceKeyAttribute"/>, without inspecting those members.
    /// </summary>
    /// <param name="type">The type whose declared members would be inspected.</param>
    /// <returns>
    /// <see langword="false"/> only when the metadata of the type's assembly has no reference to
    /// <see cref="ServiceKeyAttribute"/>, so no member declared in it can carry the attribute;
    /// otherwise <see langword="true"/>.
    /// </returns>
    /// <remarks>
    /// <see cref="ServiceKeyAttribute"/> is sealed, so applying it in any assembly other than
    /// Autofac adds a TypeRef row for <c>Autofac.ServiceKeyAttribute</c> to that assembly's
    /// metadata. The answer is cached per assembly. Types and assemblies whose metadata cannot be
    /// read as a whole, such as dynamic assemblies, non-runtime types, and secondary modules,
    /// always return <see langword="true"/> so the caller keeps scanning their members. So does
    /// every type under Native AOT and under Mono on .NET 8, which cannot expose raw metadata;
    /// later Mono versions expose it and are read like CoreCLR. The raw metadata does not include
    /// hot reload deltas, so a <see cref="ServiceKeyAttribute"/> added by hot reload to an
    /// assembly that had none is not seen until the application restarts.
    /// </remarks>
    [SuppressMessage("Major Bug", "S3443:Remove this use of 'GetType' on a 'System.Type'", Justification = "The check deliberately asks whether the Type object is the runtime's own RuntimeType, since only those are backed by the assembly metadata read here.")]
    public static bool TypeMayDeclareServiceKey(Type type)
    {
        if (type == null)
        {
            throw new ArgumentNullException(nameof(type));
        }

#if NET
        if (type.GetType() != _runtimeTypeType)
        {
            return true;
        }

        var assembly = type.Assembly;
        if (type.Module != assembly.ManifestModule)
        {
            return true;
        }

        return ReflectionCacheSet.Shared.Internal.ServiceKeyReferenceByAssembly.GetOrAdd(
            assembly,
            static a => AssemblyMayReferenceServiceKey(a));
#else
        return true;
#endif
    }

#if NET
    [SuppressMessage("Security Hotspot", "S6640:Avoid using this unsafe code block", Justification = "TryGetRawMetadata exposes the loaded assembly's metadata as a pointer, which is wrapped in a bounds-checked span. The span never leaves this method and the assembly is kept alive until the read finishes.")]
    private static unsafe bool AssemblyMayReferenceServiceKey(Assembly assembly)
    {
        if (_rawMetadataUnavailable || assembly.IsDynamic || assembly == typeof(ServiceKeyAttribute).Assembly)
        {
            return true;
        }

        try
        {
            if (!System.Reflection.Metadata.AssemblyExtensions.TryGetRawMetadata(assembly, out var blob, out var length))
            {
                return true;
            }

            return MetadataTypeReferenceScanner.MayReferenceType(
                new ReadOnlySpan<byte>(blob, length),
                ServiceKeyAttributeNamespace,
                ServiceKeyAttributeName);
        }
        catch (NotImplementedException)
        {
            // Mono on .NET 8 throws here instead of returning false. Later Mono versions return
            // the metadata.
            _rawMetadataUnavailable = true;
            return true;
        }
        finally
        {
            // The metadata blob belongs to the assembly; keep it alive until the read finishes.
            GC.KeepAlive(assembly);
        }
    }
#endif
}
