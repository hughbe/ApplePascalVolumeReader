using System.Buffers.Binary;
using System.Diagnostics;
using ApplePascalVolumeReader.Utilities;

namespace ApplePascalVolumeReader;

/// <summary>
/// Represents a file entry in the Apple Pascal volume directory.
/// Each entry corresponds to a file on the volume and contains metadata about
/// the file, such as its name, size, and modification date.
/// </summary>
public readonly struct ApplePascalDirectoryEntry
{
    /// <summary>
    /// The size of the Apple Pascal volume entry in bytes.
    /// </summary>
    public const int Size = 26;

    /// <summary>
    /// Gets the starting block number of the file on the volume.
    /// </summary>
    public ushort FileStartBlock { get; }

    /// <summary>
    /// Gets the first block number past the end of the file (i.e. last block + 1).
    /// </summary>
    public ushort FirstBlockPastEndOfFile { get; }

    /// <summary>
    /// Gets the flags for the file entry, which include the file type and other metadata.
    /// </summary>
    public ApplePascalDirectoryEntryFlags Flags { get; }

    /// <summary>
    /// Gets the length of the file name.
    /// </summary>
    public byte FileNameLength { get; }

    /// <summary>
    /// Gets the file name as a String15.
    /// The actual length of the name is determined by the FileNameLength property.
    /// </summary>
    public String15 FileName { get; }

    /// <summary>
    /// Gets the number of bytes used in the last block of the file.
    /// This is necessary because the file may not use all 512 bytes of the last block.
    /// </summary>
    public ushort NumberOfBytesInLastBlock { get; }

    /// <summary>
    /// Gets the last modification date of the file.
    /// </summary>
    public ApplePascalTimestamp LastModificationDate { get; }

    /// <summary>
    /// Gets the total size of the file in bytes, calculated from the block numbers and the number of bytes in the last block.
    /// </summary>
    public int FileSize => ((FirstBlockPastEndOfFile - FileStartBlock - 1) * 512) + NumberOfBytesInLastBlock;

    /// <summary>
    /// Initializes a new instance of the <see cref="ApplePascalDirectoryEntry"/> struct.
    /// </summary>
    /// <param name="data">The byte data representing the volume entry.</param>
    /// <exception cref="ArgumentException">Thrown if the data length is not correct.</exception>
    public ApplePascalDirectoryEntry(ReadOnlySpan<byte> data)
    {
        if (data.Length != Size)
        {
            throw new ArgumentException($"Data must be exactly {Size} bytes long.", nameof(data));
        }

        // Structure documented in https://ciderpress2.com/formatdoc/Pascal-notes.html
        int offset = 0;

        // file start block number
        FileStartBlock = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset, 2));
        offset += 2;

        // first block past end of file (i.e. last block + 1)
        FirstBlockPastEndOfFile = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset, 2));
        offset += 2;

        if (FirstBlockPastEndOfFile < FileStartBlock)
        {
            throw new ArgumentException("Invalid directory entry: First block past end of file must be greater than or equal to file start block.", nameof(data));
        }

        // file type in bits 0-3; bit 15 used "for filer wildcards"; other bits reserved
        Flags = new ApplePascalDirectoryEntryFlags(data.Slice(offset, ApplePascalDirectoryEntryFlags.Size));
        offset += ApplePascalDirectoryEntryFlags.Size;

        // file name, prefixed with length byte
        FileNameLength = data[offset];
        offset += 1;

        if (FileNameLength > 15)
        {
            throw new ArgumentException("Invalid directory entry: File name length byte must be between 0 and 15.", nameof(data));
        }

        // number of bytes used in last block
        FileName = new String15(data.Slice(offset, 15));
        offset += 15;

        // number of bytes used in last block
        NumberOfBytesInLastBlock = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset, 2));
        offset += 2;

        if (NumberOfBytesInLastBlock > 512)
        {
            throw new ArgumentException("Invalid directory entry: Number of bytes in last block must be between 0 and 512.", nameof(data));
        }

        // modification date
        LastModificationDate = new ApplePascalTimestamp(data.Slice(offset, ApplePascalTimestamp.Size));
        offset += ApplePascalTimestamp.Size;

        Debug.Assert(offset == data.Length, "Did not consume all bytes in ApplePascalDirectoryEntry");
    }
}
