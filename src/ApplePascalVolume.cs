using System.Buffers;

namespace ApplePascalVolumeReader;

/// <summary>
/// Represents an Apple Pascal volume.
/// </summary>
public class ApplePascalVolume
{
    private readonly Stream _stream;

    private readonly long _streamStartOffset;

    /// <summary>
    /// Gets the volume directory entry containing metadata about the volume.
    /// </summary>
    public ApplePascalVolumeDirectoryEntry VolumeDirectoryEntry { get; }

    /// <summary>
    /// Gets the entries in the volume directory, representing the files on the volume.
    /// </summary>
    public ApplePascalDirectoryEntry[] Entries { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ApplePascalVolume"/> class.
    /// </summary>
    /// <param name="stream">The stream representing the Apple Pascal volume.</param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown if <paramref name="stream"/> is not seekable or readable, or if the stream is too short to contain a valid Apple Pascal volume directory.</exception>
    public ApplePascalVolume(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanSeek || !stream.CanRead)
        {
            throw new ArgumentException("Stream must be seekable and readable.", nameof(stream));
        }

        _stream = stream;
        _streamStartOffset = stream.Position;

        // Blocks 0 and 1 are reserved as boot blocks.
        // The directory starts in block 2. All disks have a 2048-byte directory
        // spanning blocks 2 through 5 (inclusive), regardless of volume size.
        // Each directory entry is 26 bytes long, providing space for 78 entries.
        // The first entry holds a volume header, so a disk can hold up to 77 files.
        // (The Apple Pascal 1.3 manual warns that, while the ProFile hard drive can
        // be formatted as a Pascal volume, it will still be limited to 77 files.)
        if (_stream.Length - _streamStartOffset < 6 * 512)
        {
            throw new ArgumentException("Stream is too short to contain a valid Apple Pascal volume directory.", nameof(stream));
        }

        // Read the entire directory (blocks 2-5, 2048 bytes) in a single
        // operation. This is much faster than reading 26 bytes at a time,
        // especially when reading through a Dos33InterleaveStream where
        // each read involves seeks on the underlying stream.
        const int DirectorySize = 4 * 512;
        _stream.Seek(_streamStartOffset + 2 * 512, SeekOrigin.Begin);
        Span<byte> directoryData = stackalloc byte[DirectorySize];
        _stream.ReadExactly(directoryData);

        int offset = 0;
        VolumeDirectoryEntry = new ApplePascalVolumeDirectoryEntry(directoryData.Slice(offset, ApplePascalVolumeDirectoryEntry.Size));
        offset += ApplePascalVolumeDirectoryEntry.Size;

        var entries = new ApplePascalDirectoryEntry[VolumeDirectoryEntry.NumberOfFiles];
        for (int i = 0; i < VolumeDirectoryEntry.NumberOfFiles; i++)
        {
            entries[i] = new ApplePascalDirectoryEntry(directoryData.Slice(offset, ApplePascalDirectoryEntry.Size));
            offset += ApplePascalDirectoryEntry.Size;
        }

        Entries = entries;
    }

    /// <summary>
    /// Gets the file data for the specified volume entry as a byte array.
    /// </summary>
    /// <param name="entry">The volume entry representing the file to read.</param>
    /// <returns>A byte array containing the file data.</returns>
    public byte[] GetFileData(ApplePascalDirectoryEntry entry)
    {
        // Seek to the start of the file data in the stream.
        SeekStreamToEntry(entry);

        // Read the entire file data into a byte array and return it.
        var fileData = new byte[entry.FileSize];
        _stream.ReadExactly(fileData);
        return fileData;
    }

    /// <summary>
    /// Reads the file data for the specified volume entry into the provided span.
    /// </summary>
    /// <param name="entry">The volume entry representing the file to read.</param>
    /// <param name="destination">The span to which the file data will be written. Must be at least <see cref="ApplePascalDirectoryEntry.FileSize"/> bytes long.</param>
    /// <exception cref="ArgumentException">Thrown if the destination span is too small or if the file start block is out of bounds.</exception>
    public void GetFileData(ApplePascalDirectoryEntry entry, Span<byte> destination)
    {
        int fileSize = entry.FileSize;
        if (destination.Length < fileSize)
        {
            throw new ArgumentException($"Destination span must be at least {fileSize} bytes long.", nameof(destination));
        }

        // Seek to the start of the file data in the stream.
        SeekStreamToEntry(entry);

        // Read the file data into the destination span.
        _stream.ReadExactly(destination[..fileSize]);
    }

    /// <summary>
    /// Gets the file data for the specified volume entry and writes it to the provided output stream.
    /// </summary>
    /// <param name="entry">The volume entry representing the file to read.</param>
    /// <param name="output">The stream to which the file data will be written. Must be writable.</param>
    /// <returns>The number of bytes read from the file.</returns>
    /// <exception cref="ArgumentException">Thrown if the output stream is not writable or if the file start block is out of bounds of the stream.</exception>
    /// <exception cref="EndOfStreamException">Thrown if the end of the stream is reached before reading the entire file.</exception>
    public int GetFileData(ApplePascalDirectoryEntry entry, Stream output)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (!output.CanWrite)
        {
            throw new ArgumentException("Output stream must be writable.", nameof(output));
        }

        // Seek to the start of the file data in the stream.
        SeekStreamToEntry(entry);

        // Read in chunks using a pooled buffer to avoid large allocations.
        int fileSize = entry.FileSize;
        int remaining = fileSize;

        byte[] buffer = ArrayPool<byte>.Shared.Rent(4096);
        try
        {
            while (remaining > 0)
            {
                int bytesRead = _stream.Read(buffer.AsSpan(0, Math.Min(remaining, buffer.Length)));
                if (bytesRead == 0)
                {
                    throw new EndOfStreamException("Unexpected end of stream while reading file data.");
                }

                output.Write(buffer.AsSpan(0, bytesRead));
                remaining -= bytesRead;
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        return fileSize;
    }

    internal Stream SeekStreamToEntry(ApplePascalDirectoryEntry entry)
    {
        long fileDataOffset = _streamStartOffset + entry.FileStartBlock * 512;
        if (fileDataOffset < _streamStartOffset || fileDataOffset > _streamStartOffset + _stream.Length)
        {
            throw new ArgumentException("File start block is out of bounds of the stream.", nameof(entry));
        }

        _stream.Seek(fileDataOffset, SeekOrigin.Begin);
        return _stream;
    }
}
