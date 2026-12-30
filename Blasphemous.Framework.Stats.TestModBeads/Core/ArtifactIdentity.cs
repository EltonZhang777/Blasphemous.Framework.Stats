using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace Blasphemous.Framework.Stats.TestModBeads.Core;

/// <summary>Identity text paired with an explicit availability fact.</summary>
internal sealed class IdentityCapture
{
    internal bool Available { get; private set; }
    internal string Text { get; private set; }

    private IdentityCapture(bool available, string text)
    {
        Available = available;
        Text = text;
    }

    internal static IdentityCapture Create(bool available, string text)
    {
        return new IdentityCapture(available, text ?? string.Empty);
    }

    internal static IdentityCapture Unavailable(string text)
    {
        return new IdentityCapture(false, text ?? string.Empty);
    }
}

/// <summary>BCL-only file identity helpers. No game or plugin type is referenced.</summary>
internal static class FileIdentityProbe
{
    private static readonly string[] ExpectedArchiveEntries =
    {
        "plugins/Blasphemous.Framework.Stats.TestModBeads.dll",
        "plugins/StatsFramework.dll",
        "plugins/Blasphemous.NewbieEltonLibs.dll",
    };

    private static readonly uint[] CrcTable = CreateCrcTable();
    private const long MaxEntryUncompressedBytes = 128L * 1024L * 1024L;
    private const long MaxTotalUncompressedBytes = 256L * 1024L * 1024L;

    internal static IdentityCapture ReadArchive(string? path)
    {
        if (path == null || path.Trim().Length == 0)
            return IdentityCapture.Unavailable("unavailable reason=path-empty");
        try
        {
            string fileName = EvidenceText.Sanitize(Path.GetFileName(path), 120);
            if (fileName.Length == 0)
                return IdentityCapture.Unavailable("unavailable reason=file-name-empty");
            if (!File.Exists(path))
                return IdentityCapture.Unavailable("unavailable reason=file-not-found");
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                long size = stream.Length;
                if (size <= 0) return IdentityCapture.Unavailable("unavailable reason=empty-archive");
                ValidateAcceptanceZip(stream, size);
                stream.Position = 0;
                string hash = ComputeSha256(stream);
                return IdentityCapture.Create(true,
                    "filename=" + fileName + " size-bytes=" + size.ToString(CultureInfo.InvariantCulture) + " sha256=" + hash);
            }
        }
        catch (ArchiveValidationException exception)
        {
            return IdentityCapture.Unavailable("unavailable reason=" + exception.Code);
        }
        catch (Exception exception)
        {
            return IdentityCapture.Unavailable("unavailable reason=" + EvidenceText.Sanitize(exception.GetType().Name, 64));
        }
    }

    internal static bool TryHashFile(string? path, out string hash, out string reason)
    {
        hash = string.Empty;
        reason = string.Empty;
        if (path == null || path.Trim().Length == 0)
        {
            reason = "path-empty";
            return false;
        }
        try
        {
            if (!File.Exists(path))
            {
                reason = "file-not-found";
                return false;
            }
            using (FileStream stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length <= 0)
                {
                    reason = "zero-byte";
                    return false;
                }
                hash = ComputeSha256(stream);
            }
            return true;
        }
        catch (Exception exception)
        {
            reason = EvidenceText.Sanitize(exception.GetType().Name, 64);
            hash = string.Empty;
            return false;
        }
    }

    private sealed class ArchiveValidationException : Exception
    {
        internal string Code { get; private set; }

        internal ArchiveValidationException(string code) : base(code)
        {
            Code = code;
        }
    }

    private sealed class CentralEntry
    {
        internal byte[] RawName = new byte[0];
        internal int ExpectedIndex;
        internal uint Flags;
        internal uint Method;
        internal uint Crc;
        internal uint CompressedSize;
        internal uint UncompressedSize;
        internal uint ExternalAttributes;
        internal uint LocalOffset;
        internal long DataStart;
        internal long RecordEnd;
    }

    private static void ValidateAcceptanceZip(Stream stream, long length)
    {
        if (length < 22) throw Invalid("not-zip");
        if (length > 0xFFFFFFFFL) throw Invalid("zip-too-large");

        int tailLength = (int)Math.Min(length, 22L + 65535L);
        byte[] tail = new byte[tailLength];
        ReadAt(stream, length - tailLength, tail, tailLength);
        int eocdRelative = -1;
        for (int index = tailLength - 22; index >= 0; index--)
        {
            if (U32(tail, index) != 0x06054b50U) continue;
            int commentLength = (int)U16(tail, index + 20);
            if (index + 22 + commentLength == tailLength)
            {
                eocdRelative = index;
                break;
            }
        }
        if (eocdRelative < 0) throw Invalid("zip-eocd-missing");
        long eocdOffset = length - tailLength + eocdRelative;

        int e = eocdRelative;
        uint diskNumber = U16(tail, e + 4);
        uint centralDisk = U16(tail, e + 6);
        uint entriesOnDisk = U16(tail, e + 8);
        uint totalEntries = U16(tail, e + 10);
        uint centralSize = U32(tail, e + 12);
        uint centralOffset = U32(tail, e + 16);
        if (diskNumber == 0xFFFFU || centralDisk == 0xFFFFU || entriesOnDisk == 0xFFFFU || totalEntries == 0xFFFFU
            || centralSize == 0xFFFFFFFFU || centralOffset == 0xFFFFFFFFU)
            throw Invalid("zip64-unsupported");
        if (diskNumber != 0 || centralDisk != 0) throw Invalid("multi-disk-unsupported");
        if (entriesOnDisk != ExpectedArchiveEntries.Length || totalEntries != ExpectedArchiveEntries.Length)
            throw Invalid("unexpected-entry-count");
        if (centralSize < 46L * ExpectedArchiveEntries.Length || centralSize > int.MaxValue) throw Invalid("central-directory-invalid");
        if ((long)centralOffset + centralSize != eocdOffset) throw Invalid("central-bounds-invalid");

        byte[] central = new byte[(int)centralSize];
        ReadAt(stream, centralOffset, central, central.Length);
        List<CentralEntry> entries = new List<CentralEntry>();
        bool[] seen = new bool[ExpectedArchiveEntries.Length];
        long totalDeclaredUncompressed = 0;
        int cursor = 0;
        for (int entryIndex = 0; entryIndex < ExpectedArchiveEntries.Length; entryIndex++)
        {
            if (cursor + 46 > central.Length || U32(central, cursor) != 0x02014b50U)
                throw Invalid("central-directory-signature-invalid");
            uint flags = U16(central, cursor + 8);
            uint method = U16(central, cursor + 10);
            uint crc = U32(central, cursor + 16);
            uint compressed = U32(central, cursor + 20);
            uint uncompressed = U32(central, cursor + 24);
            int nameLength = (int)U16(central, cursor + 28);
            int extraLength = (int)U16(central, cursor + 30);
            int commentLength = (int)U16(central, cursor + 32);
            uint diskStart = U16(central, cursor + 34);
            uint externalAttributes = U32(central, cursor + 38);
            uint localOffset = U32(central, cursor + 42);
            int next = cursor + 46 + nameLength + extraLength + commentLength;
            if (next < cursor || next > central.Length) throw Invalid("central-entry-bounds-invalid");
            if (diskStart == 0xFFFFU || compressed == 0xFFFFFFFFU || uncompressed == 0xFFFFFFFFU || localOffset == 0xFFFFFFFFU)
                throw Invalid("zip64-unsupported");
            if (diskStart != 0) throw Invalid("multi-disk-unsupported");
            ValidateFlagsAndMethod(flags, method);
            ValidateExtra(central, cursor + 46 + nameLength, extraLength);
            byte[] rawName = new byte[nameLength];
            Buffer.BlockCopy(central, cursor + 46, rawName, 0, nameLength);
            if (IsDirectoryEntry(rawName, externalAttributes)) throw Invalid("directory-entry-not-allowed");
            int expectedIndex = FindExpectedEntry(rawName);
            if (expectedIndex < 0) throw Invalid("unexpected-entry-name");
            if (seen[expectedIndex]) throw Invalid("duplicate-entry");
            seen[expectedIndex] = true;
            if (compressed == 0 || uncompressed == 0 || compressed > int.MaxValue
                || uncompressed > MaxEntryUncompressedBytes)
                throw Invalid("entry-size-invalid");
            totalDeclaredUncompressed += uncompressed;
            if (totalDeclaredUncompressed > MaxTotalUncompressedBytes) throw Invalid("entry-size-invalid");

            CentralEntry entry = new CentralEntry();
            entry.RawName = rawName;
            entry.ExpectedIndex = expectedIndex;
            entry.Flags = flags;
            entry.Method = method;
            entry.Crc = crc;
            entry.CompressedSize = compressed;
            entry.UncompressedSize = uncompressed;
            entry.ExternalAttributes = externalAttributes;
            entry.LocalOffset = localOffset;
            entries.Add(entry);
            cursor = next;
        }
        if (cursor != central.Length) throw Invalid("central-directory-trailing-data");
        for (int index = 0; index < seen.Length; index++)
            if (!seen[index]) throw Invalid("missing-entry");

        foreach (CentralEntry entry in entries) ValidateLocalRecord(stream, entry, centralOffset, length);
        entries.Sort(delegate (CentralEntry left, CentralEntry right) { return left.LocalOffset.CompareTo(right.LocalOffset); });
        long position = 0;
        foreach (CentralEntry entry in entries)
        {
            if (entry.LocalOffset != position) throw Invalid("local-records-not-contiguous");
            position = entry.RecordEnd;
        }
        if (position != centralOffset) throw Invalid("local-records-bounds-invalid");
        foreach (CentralEntry entry in entries) ValidateEntryData(stream, entry);
    }

    private static void ValidateLocalRecord(Stream stream, CentralEntry entry, uint centralOffset, long length)
    {
        long localOffset = entry.LocalOffset;
        if (localOffset > centralOffset || localOffset + 30L > length) throw Invalid("local-header-bounds-invalid");
        byte[] header = new byte[30];
        ReadAt(stream, localOffset, header, header.Length);
        if (U32(header, 0) != 0x04034b50U) throw Invalid("local-header-signature-invalid");
        uint flags = U16(header, 6);
        uint method = U16(header, 8);
        uint crc = U32(header, 14);
        uint compressed = U32(header, 18);
        uint uncompressed = U32(header, 22);
        int nameLength = (int)U16(header, 26);
        int extraLength = (int)U16(header, 28);
        if (flags != entry.Flags || method != entry.Method) throw Invalid("local-central-flags-mismatch");
        if (crc == 0xFFFFFFFFU || compressed == 0xFFFFFFFFU || uncompressed == 0xFFFFFFFFU)
            throw Invalid("zip64-unsupported");
        bool descriptor = (flags & 0x0008U) != 0;
        if (!descriptor)
        {
            if (crc != entry.Crc || compressed != entry.CompressedSize || uncompressed != entry.UncompressedSize)
                throw Invalid("local-central-size-mismatch");
        }
        else
        {
            if ((crc != 0 && crc != entry.Crc)
                || (compressed != 0 && compressed != entry.CompressedSize)
                || (uncompressed != 0 && uncompressed != entry.UncompressedSize))
                throw Invalid("local-central-size-mismatch");
        }
        long nameOffset = localOffset + 30L;
        long extraOffset = nameOffset + nameLength;
        long dataStart = extraOffset + extraLength;
        if (dataStart > centralOffset || dataStart > length) throw Invalid("local-header-bounds-invalid");
        byte[] localName = new byte[nameLength];
        ReadAt(stream, nameOffset, localName, nameLength);
        if (!BytesEqual(localName, entry.RawName)) throw Invalid("local-central-name-mismatch");
        byte[] extra = new byte[extraLength];
        ReadAt(stream, extraOffset, extra, extraLength);
        ValidateExtraBytes(extra);
        long dataEnd = dataStart + (long)entry.CompressedSize;
        if (dataEnd > centralOffset || dataEnd > length) throw Invalid("entry-data-bounds-invalid");
        entry.DataStart = dataStart;
        long recordEnd = dataEnd;
        if (descriptor)
        {
            if (dataEnd + 12L > centralOffset || dataEnd + 12L > length) throw Invalid("data-descriptor-bounds-invalid");
            byte[] possibleSignature = new byte[4];
            ReadAt(stream, dataEnd, possibleSignature, 4);
            long descriptorOffset = U32(possibleSignature, 0) == 0x08074b50U ? dataEnd + 4L : dataEnd;
            int descriptorSize = U32(possibleSignature, 0) == 0x08074b50U ? 12 : 12;
            if (descriptorOffset + descriptorSize > centralOffset || descriptorOffset + descriptorSize > length)
                throw Invalid("data-descriptor-bounds-invalid");
            byte[] descriptorBytes = new byte[descriptorSize];
            ReadAt(stream, descriptorOffset, descriptorBytes, descriptorSize);
            uint descriptorCrc = U32(descriptorBytes, 0);
            uint descriptorCompressed = U32(descriptorBytes, 4);
            uint descriptorUncompressed = U32(descriptorBytes, 8);
            if (descriptorCrc != entry.Crc || descriptorCompressed != entry.CompressedSize
                || descriptorUncompressed != entry.UncompressedSize)
                throw Invalid("data-descriptor-mismatch");
            recordEnd = descriptorOffset + descriptorSize;
        }
        entry.RecordEnd = recordEnd;
    }

    private static void ValidateEntryData(Stream stream, CentralEntry entry)
    {
        uint crc = 0xFFFFFFFFU;
        long outputCount = 0;
        byte[] buffer = new byte[8192];
        if (entry.Method == 0)
        {
            if (entry.CompressedSize != entry.UncompressedSize) throw Invalid("stored-size-mismatch");
            stream.Position = entry.DataStart;
            int remaining = (int)entry.CompressedSize;
            while (remaining > 0)
            {
                int read = stream.Read(buffer, 0, Math.Min(buffer.Length, remaining));
                if (read <= 0) throw Invalid("entry-data-truncated");
                crc = UpdateCrc(crc, buffer, 0, read);
                outputCount += read;
                remaining -= read;
            }
        }
        else
        {
            byte[] compressed = new byte[(int)entry.CompressedSize];
            ReadAt(stream, entry.DataStart, compressed, compressed.Length);
            try
            {
                using (MemoryStream input = new MemoryStream(compressed, false))
                using (DeflateStream deflate = new DeflateStream(input, CompressionMode.Decompress, false))
                {
                    int read;
                    while ((read = deflate.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        outputCount += read;
                        if (outputCount > entry.UncompressedSize) throw Invalid("entry-uncompressed-size-mismatch");
                        crc = UpdateCrc(crc, buffer, 0, read);
                    }
                }
            }
            catch (ArchiveValidationException)
            {
                throw;
            }
            catch (Exception)
            {
                throw Invalid("entry-data-unreadable");
            }
        }
        if (outputCount != entry.UncompressedSize || ~crc != entry.Crc)
            throw Invalid("entry-crc-or-size-mismatch");
    }

    private static void ValidateFlagsAndMethod(uint flags, uint method)
    {
        if ((flags & 0x0001U) != 0 || (flags & 0x0040U) != 0 || (flags & 0x2000U) != 0)
            throw Invalid("encrypted-entry-unsupported");
        if ((flags & ~0x080EU) != 0) throw Invalid("unsupported-zip-flags");
        if (method != 0U && method != 8U) throw Invalid("unsupported-compression-method");
    }

    private static void ValidateExtra(byte[] data, int offset, int length)
    {
        if (length == 0) return;
        byte[] extra = new byte[length];
        Buffer.BlockCopy(data, offset, extra, 0, length);
        ValidateExtraBytes(extra);
    }

    private static void ValidateExtraBytes(byte[] extra)
    {
        int offset = 0;
        while (offset < extra.Length)
        {
            if (offset + 4 > extra.Length) throw Invalid("extra-field-invalid");
            uint headerId = U16(extra, offset);
            int size = (int)U16(extra, offset + 2);
            offset += 4;
            if (offset + size > extra.Length) throw Invalid("extra-field-invalid");
            if (headerId == 0x0001U) throw Invalid("zip64-unsupported");
            offset += size;
        }
    }

    private static bool IsDirectoryEntry(byte[] rawName, uint externalAttributes)
    {
        if (rawName.Length == 0) return true;
        byte last = rawName[rawName.Length - 1];
        if (last == (byte)'/' || last == (byte)'\\') return true;
        if ((externalAttributes & 0x10U) != 0) return true;
        uint unixMode = (externalAttributes >> 16) & 0xFFFFU;
        return (unixMode & 0xF000U) == 0x4000U;
    }

    private static int FindExpectedEntry(byte[] rawName)
    {
        for (int expected = 0; expected < ExpectedArchiveEntries.Length; expected++)
        {
            string name = ExpectedArchiveEntries[expected];
            if (name.Length != rawName.Length) continue;
            bool equal = true;
            for (int index = 0; index < rawName.Length; index++)
            {
                if (rawName[index] != (byte)name[index])
                {
                    equal = false;
                    break;
                }
            }
            if (equal) return expected;
        }
        return -1;
    }

    private static bool BytesEqual(byte[] left, byte[] right)
    {
        if (left.Length != right.Length) return false;
        for (int index = 0; index < left.Length; index++)
            if (left[index] != right[index]) return false;
        return true;
    }

    private static uint U16(byte[] data, int offset)
    {
        if (offset < 0 || offset + 2 > data.Length) throw Invalid("field-bounds-invalid");
        return (uint)(data[offset] | (data[offset + 1] << 8));
    }

    private static uint U32(byte[] data, int offset)
    {
        if (offset < 0 || offset + 4 > data.Length) throw Invalid("field-bounds-invalid");
        return (uint)(data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16) | (data[offset + 3] << 24));
    }

    private static void ReadAt(Stream stream, long offset, byte[] buffer, int count)
    {
        if (offset < 0 || count < 0 || offset + count > stream.Length) throw Invalid("archive-bounds-invalid");
        stream.Position = offset;
        int readTotal = 0;
        while (readTotal < count)
        {
            int read = stream.Read(buffer, readTotal, count - readTotal);
            if (read <= 0) throw Invalid("archive-truncated");
            readTotal += read;
        }
    }

    private static ArchiveValidationException Invalid(string code)
    {
        return new ArchiveValidationException(code);
    }

    private static uint[] CreateCrcTable()
    {
        uint[] table = new uint[256];
        for (uint index = 0; index < 256; index++)
        {
            uint value = index;
            for (int bit = 0; bit < 8; bit++)
                value = (value & 1U) != 0 ? 0xEDB88320U ^ (value >> 1) : value >> 1;
            table[index] = value;
        }
        return table;
    }

    private static uint UpdateCrc(uint crc, byte[] data, int offset, int count)
    {
        for (int index = 0; index < count; index++)
            crc = CrcTable[(crc ^ data[offset + index]) & 0xFFU] ^ (crc >> 8);
        return crc;
    }

    private static string ComputeSha256(Stream stream)
    {
        using (SHA256 algorithm = SHA256.Create())
        {
            byte[] digest = algorithm.ComputeHash(stream);
            StringBuilder builder = new StringBuilder(digest.Length * 2);
            for (int index = 0; index < digest.Length; index++)
                builder.Append(digest[index].ToString("x2", CultureInfo.InvariantCulture));
            return builder.ToString();
        }
    }
}
