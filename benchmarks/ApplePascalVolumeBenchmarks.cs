using System.Buffers.Binary;
using System.Text;
using BenchmarkDotNet.Attributes;
using ApplePascalVolumeReader;
using ApplePascalVolumeReader.Utilities;

namespace ApplePascalVolumeReader.Benchmarks;

/// <summary>
/// Benchmarks for reading and extracting Apple Pascal volumes,
/// comparing ProDOS-ordered streams with DOS 3.3 interleave streams.
/// </summary>
[MemoryDiagnoser]
[ShortRunJob]
public class ApplePascalVolumeBenchmarks
{
    private byte[] _prodosData = null!;
    private byte[] _dos33Data = null!;

    [GlobalSetup]
    public void Setup()
    {
        // Build a valid Apple Pascal volume in ProDOS block order.
        const int numberOfBlocks = 280; // Standard 140KB floppy
        const int volumeSize = numberOfBlocks * 512;
        _prodosData = new byte[volumeSize];

        var dir = _prodosData.AsSpan(2 * 512);
        int offset = 0;

        // Volume directory entry (26 bytes)
        BinaryPrimitives.WriteUInt16LittleEndian(dir.Slice(offset), 0);              offset += 2; // system area block (always 0)
        BinaryPrimitives.WriteUInt16LittleEndian(dir.Slice(offset), 6);              offset += 2; // next block (always 6)
        BinaryPrimitives.WriteUInt16LittleEndian(dir.Slice(offset), 0);              offset += 2; // file type (0 = volume header)
        dir[offset] = 5;                                                              offset += 1; // volume name length
        Encoding.ASCII.GetBytes("BENCH", dir.Slice(offset, 5));                       offset += 7; // volume name (7 bytes padded)
        BinaryPrimitives.WriteUInt16LittleEndian(dir.Slice(offset), numberOfBlocks);  offset += 2; // number of blocks
        BinaryPrimitives.WriteUInt16LittleEndian(dir.Slice(offset), 3);               offset += 2; // 3 files
        BinaryPrimitives.WriteUInt16LittleEndian(dir.Slice(offset), 0);               offset += 2; // last access date
        BinaryPrimitives.WriteUInt16LittleEndian(dir.Slice(offset), 0);               offset += 2; // most recently set date
        BinaryPrimitives.WriteUInt32LittleEndian(dir.Slice(offset), 0);               offset += 4; // reserved

        // File 1: blocks 6-16 (~5 KB text file)
        WriteFileEntry(dir, ref offset, 6, 16, 3, "FILE1", 512);

        // File 2: blocks 16-46 (~15 KB code file)
        WriteFileEntry(dir, ref offset, 16, 46, 2, "FILE2", 256);

        // File 3: blocks 46-106 (~30 KB data file)
        WriteFileEntry(dir, ref offset, 46, 106, 5, "FILE3", 128);

        // Fill the text file (FILE1, blocks 6-16) with realistic text content:
        // 2-block header (all zeros) followed by text pages with DLE-blank
        // compression, CR line endings, and NUL page padding.
        WriteTextFileContent(_prodosData.AsSpan(6 * 512, 10 * 512));

        // Fill remaining file data with random content so reads are realistic.
        Random.Shared.NextBytes(_prodosData.AsSpan(16 * 512, 90 * 512));

        // Create the DOS 3.3 ordered version by reverse-interleaving.
        _dos33Data = ConvertToDos33Order(_prodosData);
    }

    // --- Volume creation benchmarks ---

    [Benchmark(Description = "Create volume (ProDOS order)")]
    public ApplePascalVolume CreateVolume_ProDos()
    {
        using var stream = new MemoryStream(_prodosData);
        return new ApplePascalVolume(stream);
    }

    [Benchmark(Description = "Create volume (DOS 3.3 + InterleaveStream)")]
    public ApplePascalVolume CreateVolume_Dos33_Interleave()
    {
        var stream = new MemoryStream(_dos33Data);
        var interleaved = new Dos33InterleaveStream(stream);
        return new ApplePascalVolume(interleaved);
    }

    // --- File extraction benchmarks ---

    [Benchmark(Description = "Extract all files (ProDOS order)")]
    public int ExtractAllFiles_ProDos()
    {
        using var stream = new MemoryStream(_prodosData);
        var volume = new ApplePascalVolume(stream);
        int total = 0;
        foreach (var entry in volume.Entries)
            total += volume.GetFileData(entry, Stream.Null);
        return total;
    }

    [Benchmark(Description = "Extract all files (DOS 3.3 + InterleaveStream)")]
    public int ExtractAllFiles_Dos33_Interleave()
    {
        var stream = new MemoryStream(_dos33Data);
        var interleaved = new Dos33InterleaveStream(stream);
        var volume = new ApplePascalVolume(interleaved);
        int total = 0;
        foreach (var entry in volume.Entries)
            total += volume.GetFileData(entry, Stream.Null);
        return total;
    }

    // --- File extraction to byte[] benchmarks ---

    [Benchmark(Description = "Extract all files to byte[] (ProDOS order)")]
    public int ExtractAllFilesToByteArray_ProDos()
    {
        using var stream = new MemoryStream(_prodosData);
        var volume = new ApplePascalVolume(stream);
        int total = 0;
        foreach (var entry in volume.Entries)
            total += volume.GetFileData(entry).Length;
        return total;
    }

    [Benchmark(Description = "Extract all files to byte[] (DOS 3.3 + InterleaveStream)")]
    public int ExtractAllFilesToByteArray_Dos33_Interleave()
    {
        var stream = new MemoryStream(_dos33Data);
        var interleaved = new Dos33InterleaveStream(stream);
        var volume = new ApplePascalVolume(interleaved);
        int total = 0;
        foreach (var entry in volume.Entries)
            total += volume.GetFileData(entry).Length;
        return total;
    }

    // --- TextFile decoding benchmarks ---

    [Benchmark(Description = "Decode text file (ProDOS order)")]
    public int DecodeTextFile_ProDos()
    {
        using var stream = new MemoryStream(_prodosData);
        var volume = new ApplePascalVolume(stream);
        var textFile = new TextFile(volume, volume.Entries[0]);
        return textFile.Value.Length;
    }

    [Benchmark(Description = "Decode text file (DOS 3.3 + InterleaveStream)")]
    public int DecodeTextFile_Dos33_Interleave()
    {
        var stream = new MemoryStream(_dos33Data);
        var interleaved = new Dos33InterleaveStream(stream);
        var volume = new ApplePascalVolume(interleaved);
        var textFile = new TextFile(volume, volume.Entries[0]);
        return textFile.Value.Length;
    }

    // --- Helpers ---

    private static void WriteFileEntry(Span<byte> dir, ref int offset, ushort startBlock, ushort endBlock, ushort fileType, string name, ushort bytesInLastBlock)
    {
        BinaryPrimitives.WriteUInt16LittleEndian(dir.Slice(offset), startBlock);        offset += 2;
        BinaryPrimitives.WriteUInt16LittleEndian(dir.Slice(offset), endBlock);          offset += 2;
        BinaryPrimitives.WriteUInt16LittleEndian(dir.Slice(offset), fileType);          offset += 2;
        dir[offset] = (byte)name.Length;                                                 offset += 1;
        Encoding.ASCII.GetBytes(name, dir.Slice(offset, name.Length));                   offset += 15;
        BinaryPrimitives.WriteUInt16LittleEndian(dir.Slice(offset), bytesInLastBlock);  offset += 2;
        BinaryPrimitives.WriteUInt16LittleEndian(dir.Slice(offset), 0);                 offset += 2; // modification date
    }

    /// <summary>
    /// Writes realistic Apple Pascal text file content into the given span.
    /// Format: 2-block header (zeros) + text pages (1024 bytes each) with
    /// DLE-blank compression, CR line endings, and NUL page padding.
    /// </summary>
    private static void WriteTextFileContent(Span<byte> data)
    {
        const int pageSize = 1024;

        // Header is 2 blocks (1024 bytes) - leave as zeros.
        int offset = pageSize;

        // Fill remaining pages with text content.
        while (offset + pageSize <= data.Length)
        {
            int pageOffset = offset;
            int pageEnd = offset + pageSize;

            // Write several lines per page.
            for (int line = 0; line < 20 && pageOffset + 40 < pageEnd; line++)
            {
                // DLE-blank: indent by (line % 4) * 2 spaces.
                int indent = (line % 4) * 2;
                if (indent > 0)
                {
                    data[pageOffset++] = 0x10; // DLE
                    data[pageOffset++] = (byte)(indent + 32);
                }

                // Write some ASCII text.
                var text = "PROGRAM TEST; BEGIN WRITELN END."u8;
                int toCopy = Math.Min(text.Length, pageEnd - pageOffset - 1);
                text[..toCopy].CopyTo(data[pageOffset..]);
                pageOffset += toCopy;

                // CR line ending.
                data[pageOffset++] = 0x0D;
            }

            // Remaining bytes are NUL (already zero).
            offset = pageEnd;
        }
    }

    /// <summary>
    /// Reverse-interleaves a ProDOS-ordered image to DOS 3.3 sector order,
    /// so we can benchmark reading it back.
    /// </summary>
    private static byte[] ConvertToDos33Order(byte[] prodosData)
    {
        const int sectorSize = 256;
        const int sectorsPerTrack = 16;
        const int blocksPerTrack = 8;
        const int blockSize = 512;

        ReadOnlySpan<byte> map = [0, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1, 15];

        var dos33Data = new byte[prodosData.Length];
        int numTracks = prodosData.Length / (sectorsPerTrack * sectorSize);

        for (int track = 0; track < numTracks; track++)
        {
            for (int block = 0; block < blocksPerTrack; block++)
            {
                int dos33Sector1 = map[block * 2];
                int dos33Sector2 = map[block * 2 + 1];

                int srcOffset = (track * blocksPerTrack + block) * blockSize;
                int dstOffset1 = (track * sectorsPerTrack + dos33Sector1) * sectorSize;
                int dstOffset2 = (track * sectorsPerTrack + dos33Sector2) * sectorSize;

                Buffer.BlockCopy(prodosData, srcOffset, dos33Data, dstOffset1, sectorSize);
                Buffer.BlockCopy(prodosData, srcOffset + sectorSize, dos33Data, dstOffset2, sectorSize);
            }
        }

        return dos33Data;
    }
}
