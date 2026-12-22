// Copyright (c) Autofac Project. All rights reserved.
// Licensed under the MIT License. See LICENSE in the project root for license information.

#if NET
using System.Numerics;

namespace Autofac.Core;

/// <summary>
/// Looks for a type reference in raw ECMA-335 metadata by reading only the TypeRef table.
/// </summary>
/// <remarks>
/// <para>
/// This runs during the first container build, where JIT time matters as much as run time.
/// <c>System.Reflection.Metadata.MetadataReader</c> prepares every table and costs about 2 ms on
/// first use, more than a small container saves. Reading only the bytes needed, with plain
/// arithmetic rather than span helpers, compiles in about 1 ms.
/// </para>
/// <para>
/// It follows ECMA-335 partition II, section 24: the stream headers, the table row counts, and
/// the TypeRef rows. Anything it does not recognize, including edit-and-continue metadata and
/// any out-of-range offset, counts as a match, so a malformed or unexpected image can only make
/// the caller do the full member scan.
/// </para>
/// </remarks>
internal static class MetadataTypeReferenceScanner
{
    private const uint MetadataSignature = 0x424A5342;
    private const uint TablesStreamName = 0x00007E23; // "#~\0\0"
    private const uint UncompressedTablesStreamName = 0x00002D23; // "#-\0\0"
    private const uint StringsStreamNameStart = 0x72745323; // "#Str"
    private const uint StringsStreamNameEnd = 0x73676E69; // "ings"
    private const int ModuleTable = 0x00;
    private const int TypeRefTable = 0x01;
    private const int ModuleRefTable = 0x1A;
    private const int AssemblyRefTable = 0x23;
    private const byte LargeStringHeap = 0x01;
    private const byte LargeGuidHeap = 0x02;
    private const byte KnownHeapSizes = 0x07;

    /// <summary>
    /// Determines whether metadata may contain a reference to the named type.
    /// </summary>
    /// <param name="metadata">The metadata of one module, starting at its metadata root.</param>
    /// <param name="typeNamespace">The UTF-8 namespace of the type.</param>
    /// <param name="typeName">The UTF-8 name of the type.</param>
    /// <returns>
    /// <see langword="false"/> only when the TypeRef table was read in full and no row names the
    /// type; otherwise <see langword="true"/>.
    /// </returns>
    public static bool MayReferenceType(ReadOnlySpan<byte> metadata, ReadOnlySpan<byte> typeNamespace, ReadOnlySpan<byte> typeName)
    {
        if (!TryFindStreams(metadata, out var tables, out var strings) || tables.Length < 24)
        {
            return true;
        }

        // #~ header: reserved (4), major (1), minor (1), heap sizes (1), reserved (1), valid (8),
        // sorted (8), then a row count for each table in the valid mask.
        var heapSizes = tables[6];
        if ((heapSizes & ~KnownHeapSizes) != 0)
        {
            // Other flags mark edit-and-continue deltas or extra header data.
            return true;
        }

        var valid = ReadUInt64(tables, 8);
        var rowCountsEnd = 24 + (4L * BitOperations.PopCount(valid));
        if (rowCountsEnd > tables.Length)
        {
            return true;
        }

        var moduleRows = RowCount(tables, valid, ModuleTable);
        var typeRefRows = RowCount(tables, valid, TypeRefTable);
        var largestScope = Math.Max(Math.Max(moduleRows, typeRefRows), Math.Max(RowCount(tables, valid, ModuleRefTable), RowCount(tables, valid, AssemblyRefTable)));

        var stringIndexSize = (heapSizes & LargeStringHeap) != 0 ? 4 : 2;
        var guidIndexSize = (heapSizes & LargeGuidHeap) != 0 ? 4 : 2;

        // Module rows: generation (2), name (string), MVID, ENC ID, ENC base ID (GUIDs).
        // TypeRef rows: resolution scope (a coded index over four tables with a 2-bit tag),
        // name (string), namespace (string).
        var moduleRowSize = 2 + stringIndexSize + (3 * guidIndexSize);
        var scopeSize = largestScope < (1 << 14) ? 2 : 4;
        var typeRefRowSize = scopeSize + (2 * stringIndexSize);

        var typeRefStart = rowCountsEnd + ((long)moduleRows * moduleRowSize);
        var typeRefEnd = typeRefStart + ((long)typeRefRows * typeRefRowSize);
        if (typeRefEnd > tables.Length)
        {
            return true;
        }

        for (var row = (int)typeRefStart; row < typeRefEnd; row += typeRefRowSize)
        {
            var name = ReadIndex(tables, row + scopeSize, stringIndexSize);
            var space = ReadIndex(tables, row + scopeSize + stringIndexSize, stringIndexSize);

            if (MayEqual(strings, name, typeName) && MayEqual(strings, space, typeNamespace))
            {
                return true;
            }
        }

        return false;
    }

    private static bool TryFindStreams(ReadOnlySpan<byte> metadata, out ReadOnlySpan<byte> tables, out ReadOnlySpan<byte> strings)
    {
        tables = default;
        strings = default;
        var foundTables = false;
        var foundStrings = false;

        // Root: signature (4), major (2), minor (2), reserved (4), version length (4), version,
        // flags (2), stream count (2), then stream headers.
        if (metadata.Length < 20 || ReadUInt32(metadata, 0) != MetadataSignature)
        {
            return false;
        }

        var versionLength = ReadUInt32(metadata, 12);
        if (versionLength > (uint)metadata.Length - 20)
        {
            return false;
        }

        var position = 16 + (int)versionLength + 2;
        int streamCount = ReadUInt16(metadata, position);
        position += 2;

        for (var stream = 0; stream < streamCount; stream++)
        {
            // Stream header: offset (4), size (4), then a null-terminated name padded to 4 bytes.
            // The names needed here fit in 12 bytes, so 16 bytes always covers the comparison.
            if (position > metadata.Length - 16)
            {
                return false;
            }

            var offset = ReadUInt32(metadata, position);
            var size = ReadUInt32(metadata, position + 4);
            if (offset > (uint)metadata.Length || size > (uint)metadata.Length - offset)
            {
                return false;
            }

            var name = ReadUInt32(metadata, position + 8);
            if (name == TablesStreamName)
            {
                tables = metadata.Slice((int)offset, (int)size);
                foundTables = true;
            }
            else if (name == StringsStreamNameStart && ReadUInt32(metadata, position + 12) == StringsStreamNameEnd &&
                position + 16 < metadata.Length && metadata[position + 16] == 0)
            {
                strings = metadata.Slice((int)offset, (int)size);
                foundStrings = true;
            }
            else if (name == UncompressedTablesStreamName)
            {
                // Uncompressed tables, written for edit and continue.
                return false;
            }

            position += 8 + NameLength(metadata, position + 8);
        }

        return foundTables && foundStrings;
    }

    /// <summary>
    /// Gets the padded length of a stream name, or a length past the end when it is unterminated.
    /// </summary>
    private static int NameLength(ReadOnlySpan<byte> metadata, int start)
    {
        var end = start;
        while (end < metadata.Length && metadata[end] != 0)
        {
            end++;
        }

        return ((end - start) + 4) & ~3;
    }

    private static uint RowCount(ReadOnlySpan<byte> tables, ulong valid, int table)
    {
        var bit = 1UL << table;
        if ((valid & bit) == 0)
        {
            return 0;
        }

        // Row counts are stored only for present tables, in table order.
        return ReadUInt32(tables, 24 + (4 * BitOperations.PopCount(valid & (bit - 1))));
    }

    /// <summary>
    /// Determines whether the null-terminated string at <paramref name="offset"/> could equal
    /// <paramref name="expected"/>. An offset or string that runs past the heap counts as a match.
    /// </summary>
    private static bool MayEqual(ReadOnlySpan<byte> strings, uint offset, ReadOnlySpan<byte> expected)
    {
        if (offset >= (uint)strings.Length)
        {
            return true;
        }

        var start = (int)offset;
        for (var i = 0; i < expected.Length; i++)
        {
            if (start + i >= strings.Length)
            {
                return true;
            }

            if (strings[start + i] != expected[i])
            {
                return false;
            }
        }

        return start + expected.Length >= strings.Length || strings[start + expected.Length] == 0;
    }

    private static uint ReadIndex(ReadOnlySpan<byte> data, int position, int size)
        => size == 2 ? ReadUInt16(data, position) : ReadUInt32(data, position);

    private static ushort ReadUInt16(ReadOnlySpan<byte> data, int position)
        => (ushort)(data[position] | (data[position + 1] << 8));

    private static uint ReadUInt32(ReadOnlySpan<byte> data, int position)
        => (uint)(data[position] | (data[position + 1] << 8) | (data[position + 2] << 16) | (data[position + 3] << 24));

    private static ulong ReadUInt64(ReadOnlySpan<byte> data, int position)
        => ReadUInt32(data, position) | ((ulong)ReadUInt32(data, position + 4) << 32);
}
#endif
