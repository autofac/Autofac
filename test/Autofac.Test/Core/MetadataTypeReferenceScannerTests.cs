// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NET5_0_OR_GREATER
using System.Buffers.Binary;
using System.Collections.Immutable;
using System.Numerics;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text;
using Autofac.Core;

namespace Autofac.Test.Core;

public class MetadataTypeReferenceScannerTests
{
    private const string ProbeName = "Probe";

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
    public void MayReferenceType_EditAndContinueHeapFlag()
    {
        var metadata = BuildMetadata();
        Assert.False(MetadataTypeReferenceScanner.MayReferenceType(metadata, _absentNamespace, _absentName));

        metadata[TablesStreamOffset(metadata) + 6] |= 0x20;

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
    public void MayReferenceType_LargeHeapsAndIndexes()
    {
        // More than 64 KiB of strings or GUIDs widens heap indexes to 4 bytes, and 2^14 rows
        // in a resolution scope table widens the TypeRef scope column. Ordinary assemblies
        // never reach the scope threshold.
        var metadata = BuildMetadata(fillerTypeReferences: 1 << 14, fillerGuids: (1 << 12) + 1);
        Assert.Equal(0x03, metadata[TablesStreamOffset(metadata) + 6] & 0x03);

        Assert.True(MetadataTypeReferenceScanner.MayReferenceType(metadata, Array.Empty<byte>(), Encoding.UTF8.GetBytes(ProbeName)));
        Assert.True(MetadataTypeReferenceScanner.MayReferenceType(metadata, Encoding.UTF8.GetBytes("Filler"), Encoding.UTF8.GetBytes("T16383")));
        Assert.False(MetadataTypeReferenceScanner.MayReferenceType(metadata, _absentNamespace, _absentName));
    }

    [Fact]
    public void MayReferenceType_NameOffsetPastStringHeap()
    {
        var metadata = BuildMetadata();
        var expected = Encoding.UTF8.GetBytes("Nope");
        Assert.False(MetadataTypeReferenceScanner.MayReferenceType(metadata, Array.Empty<byte>(), expected));

        SetStreamSize(metadata, "#Strings", ProbeNameOffset(metadata));

        Assert.True(MetadataTypeReferenceScanner.MayReferenceType(metadata, Array.Empty<byte>(), expected));
    }

    [Theory]
    [InlineData("", "Prob")]
    [InlineData("", "ProbeX")]
    [InlineData("", "robe")]
    [InlineData("Other", ProbeName)]
    public void MayReferenceType_NearMissName(string typeNamespace, string typeName)
    {
        var metadata = BuildMetadata();

        Assert.False(MetadataTypeReferenceScanner.MayReferenceType(metadata, Encoding.UTF8.GetBytes(typeNamespace), Encoding.UTF8.GetBytes(typeName)));
    }

    [Fact]
    public void MayReferenceType_RowCountsPastTablesStream()
    {
        var metadata = BuildMetadata();
        Assert.False(MetadataTypeReferenceScanner.MayReferenceType(metadata, _absentNamespace, _absentName));

        SetStreamSize(metadata, "#~", 24);

        Assert.True(MetadataTypeReferenceScanner.MayReferenceType(metadata, _absentNamespace, _absentName));
    }

    [Fact]
    public void MayReferenceType_StringHeapEndsAfterExpectedName()
    {
        var metadata = BuildMetadata();
        var expected = Encoding.UTF8.GetBytes("Prob");
        Assert.False(MetadataTypeReferenceScanner.MayReferenceType(metadata, Array.Empty<byte>(), expected));

        SetStreamSize(metadata, "#Strings", ProbeNameOffset(metadata) + expected.Length);

        Assert.True(MetadataTypeReferenceScanner.MayReferenceType(metadata, Array.Empty<byte>(), expected));
    }

    [Fact]
    public void MayReferenceType_StringHeapEndsInsideName()
    {
        var metadata = BuildMetadata();
        var expected = Encoding.UTF8.GetBytes("ProbeX");
        Assert.False(MetadataTypeReferenceScanner.MayReferenceType(metadata, Array.Empty<byte>(), expected));

        SetStreamSize(metadata, "#Strings", ProbeNameOffset(metadata) + 3);

        Assert.True(MetadataTypeReferenceScanner.MayReferenceType(metadata, Array.Empty<byte>(), expected));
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

    [Fact]
    public void MayReferenceType_TypeRefRowsPastTablesStream()
    {
        var metadata = BuildMetadata();
        Assert.False(MetadataTypeReferenceScanner.MayReferenceType(metadata, _absentNamespace, _absentName));

        // Keep the row counts but cut the stream before the first row.
        var valid = BinaryPrimitives.ReadUInt64LittleEndian(metadata.AsSpan(TablesStreamOffset(metadata) + 8));
        SetStreamSize(metadata, "#~", 24 + (4 * BitOperations.PopCount(valid)));

        Assert.True(MetadataTypeReferenceScanner.MayReferenceType(metadata, _absentNamespace, _absentName));
    }

    [Fact]
    public void MayReferenceType_UncompressedTablesStream()
    {
        var metadata = BuildMetadata();
        Assert.False(MetadataTypeReferenceScanner.MayReferenceType(metadata, _absentNamespace, _absentName));

        metadata[FindStreamHeader(metadata, "#~") + 9] = (byte)'-';

        Assert.True(MetadataTypeReferenceScanner.MayReferenceType(metadata, _absentNamespace, _absentName));
    }

    [Fact]
    public void MayReferenceType_UnterminatedStreamName()
    {
        var full = BuildMetadata();
        var firstHeader = 16 + BinaryPrimitives.ReadInt32LittleEndian(full.AsSpan(12)) + 4;

        // Keep the root and one empty stream header whose name runs to the end of the data.
        var metadata = full.AsSpan(0, firstHeader + 16).ToArray();
        metadata.AsSpan(firstHeader, 8).Clear();
        metadata.AsSpan(firstHeader + 8).Fill((byte)'A');

        Assert.True(MetadataTypeReferenceScanner.MayReferenceType(metadata, _absentNamespace, _absentName));
    }

    /// <summary>
    /// Builds a metadata image with one TypeRef named <see cref="ProbeName"/> in the global
    /// namespace, which is the last TypeRef row.
    /// </summary>
    private static byte[] BuildMetadata(int fillerTypeReferences = 0, int fillerGuids = 0)
    {
        var builder = new MetadataBuilder();
        builder.AddModule(0, builder.GetOrAddString("Probe.dll"), builder.GetOrAddGuid(Guid.Empty), default, default);
        var scope = builder.AddAssemblyReference(builder.GetOrAddString("Other"), new Version(1, 0, 0, 0), default, default, default, default);

        for (var i = 0; i < fillerTypeReferences; i++)
        {
            builder.AddTypeReference(scope, builder.GetOrAddString("Filler"), builder.GetOrAddString("T" + i));
        }

        for (var i = 1; i <= fillerGuids; i++)
        {
            builder.GetOrAddGuid(new Guid(i, 0, 0, new byte[8]));
        }

        builder.AddTypeReference(scope, default, builder.GetOrAddString(ProbeName));

        var blob = new BlobBuilder();
        new MetadataRootBuilder(builder).Serialize(blob, 0, 0);
        return blob.ToArray();
    }

    private static int FindStreamHeader(byte[] metadata, string name)
    {
        var position = 16 + BinaryPrimitives.ReadInt32LittleEndian(metadata.AsSpan(12)) + 2;
        int streamCount = BinaryPrimitives.ReadUInt16LittleEndian(metadata.AsSpan(position));
        position += 2;

        for (var stream = 0; stream < streamCount; stream++)
        {
            var nameStart = position + 8;
            var nameLength = Array.IndexOf(metadata, (byte)0, nameStart) - nameStart;
            if (Encoding.ASCII.GetString(metadata, nameStart, nameLength) == name)
            {
                return position;
            }

            position = nameStart + ((nameLength + 4) & ~3);
        }

        throw new InvalidOperationException($"No {name} stream.");
    }

    private static int ProbeNameOffset(byte[] metadata)
    {
        using var provider = MetadataReaderProvider.FromMetadataImage(ImmutableArray.Create(metadata));
        var reader = provider.GetMetadataReader();
        var probe = reader.GetTypeReference(reader.TypeReferences.Last());
        return MetadataTokens.GetHeapOffset(probe.Name);
    }

    private static byte[] ReadMetadata(Assembly assembly)
    {
        using var stream = File.OpenRead(assembly.Location);
        using var peReader = new PEReader(stream);
        return peReader.GetMetadata().GetContent().ToArray();
    }

    private static void SetStreamSize(byte[] metadata, string name, int size)
        => BinaryPrimitives.WriteInt32LittleEndian(metadata.AsSpan(FindStreamHeader(metadata, name) + 4), size);

    private static int TablesStreamOffset(byte[] metadata)
        => BinaryPrimitives.ReadInt32LittleEndian(metadata.AsSpan(FindStreamHeader(metadata, "#~")));
}
#endif
