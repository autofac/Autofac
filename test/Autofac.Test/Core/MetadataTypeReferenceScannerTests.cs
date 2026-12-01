// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NET5_0_OR_GREATER
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;
using Autofac.Core;

namespace Autofac.Test.Core;

public class MetadataTypeReferenceScannerTests
{
    private static readonly byte[] _absentNamespace = Encoding.UTF8.GetBytes("Autofac.Test.Absent");

    private static readonly byte[] _absentName = Encoding.UTF8.GetBytes("NoSuchType");

    [Fact]
    public void MayReferenceType_CorruptSignature()
    {
        var metadata = ReadMetadata(typeof(MetadataTypeReferenceScannerTests).Assembly);
        metadata[0] ^= 0xFF;

        Assert.True(MetadataTypeReferenceScanner.MayReferenceType(metadata, _absentNamespace, _absentName));
    }

    [Fact]
    public void MayReferenceType_EmptyMetadata()
    {
        Assert.True(MetadataTypeReferenceScanner.MayReferenceType(ReadOnlySpan<byte>.Empty, _absentNamespace, _absentName));
    }

    [Fact]
    public void MayReferenceType_EveryLoadedAssembly()
    {
        // The scanner must agree with MetadataReader: every TypeRef is found, and a type that
        // no assembly references is ruled out.
        var checkedAssemblies = 0;

        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (assembly.IsDynamic || string.IsNullOrEmpty(assembly.Location))
            {
                continue;
            }

            using var stream = File.OpenRead(assembly.Location);
            using var peReader = new PEReader(stream);
            var metadata = peReader.GetMetadata().GetContent().ToArray();
            var reader = peReader.GetMetadataReader();

            foreach (var handle in reader.TypeReferences)
            {
                var typeReference = reader.GetTypeReference(handle);
                var typeNamespace = reader.GetString(typeReference.Namespace);
                var typeName = reader.GetString(typeReference.Name);

                Assert.True(
                    MetadataTypeReferenceScanner.MayReferenceType(metadata, Encoding.UTF8.GetBytes(typeNamespace), Encoding.UTF8.GetBytes(typeName)),
                    $"{assembly.GetName().Name} references {typeNamespace}.{typeName}.");
            }

            Assert.False(MetadataTypeReferenceScanner.MayReferenceType(metadata, _absentNamespace, _absentName), assembly.GetName().Name);
            checkedAssemblies++;
        }

        Assert.NotEqual(0, checkedAssemblies);
    }

    [Fact]
    public void MayReferenceType_TruncatedMetadata()
    {
        var metadata = ReadMetadata(typeof(MetadataTypeReferenceScannerTests).Assembly);

        for (var length = 0; length < metadata.Length; length += 7)
        {
            Assert.True(
                MetadataTypeReferenceScanner.MayReferenceType(metadata.AsSpan(0, length), _absentNamespace, _absentName),
                $"Metadata cut to {length} of {metadata.Length} bytes was read as complete.");
        }
    }

    private static byte[] ReadMetadata(Assembly assembly)
    {
        using var stream = File.OpenRead(assembly.Location);
        using var peReader = new PEReader(stream);
        return peReader.GetMetadata().GetContent().ToArray();
    }
}
#endif
