using System.Buffers.Binary;
using System.Diagnostics;
using ApplePascalVolumeReader.Utilities;

namespace ApplePascalVolumeReader;

/// <summary>
/// Represents the volume directory entry for an Apple Pascal volume.
/// This entry is located in the first block of the volume and contains metadata
/// about the volume, including its name, size, and file count.
/// </summary>
public readonly struct ApplePascalVolumeDirectoryEntry
{
    /// <summary>
    /// The size of the Apple Pascal volume directory entry in bytes.
    /// </summary>
    public const int Size = 26;

    /// <summary>
    /// Gets the system area block number (always 0 for volume directory entry).
    /// </summary>
    public ushort SystemAreaBlockNumber { get; }

    /// <summary>
    /// Gets the next block number (always 6 for volume directory entry).
    /// </summary>
    public ushort NextBlockNumber { get; }

    /// <summary>
    /// Gets the file type (always 0 for volume directory entry).
    /// </summary>
    public ApplePascalFileType FileType { get; }

    /// <summary>
    /// Gets the length of the volume name.
    /// </summary>
    public byte VolumeNameLength { get; }

    /// <summary>
    /// Gets the volume name as a String7. The actual length of the name is determined by the VolumeNameLength property.
    /// </summary>
    public String7 VolumeName { get; }

    /// <summary>
    /// Gets the number of blocks in the volume.
    /// </summary>
    public ushort NumberOfBlocks { get; }

    /// <summary>
    /// Gets the number of files in the directory.
    /// </summary>
    public ushort NumberOfFiles { get; }

    /// <summary>
    /// Gets the last access date/time as an ApplePascalTimestamp.
    /// </summary>
    public ApplePascalTimestamp LastAccessDate { get; }

    /// <summary>
    /// Gets the most recently set date/time as an ApplePascalTimestamp.
    /// </summary>
    public ApplePascalTimestamp MostRecentlySetDate { get; }

    /// <summary>
    /// Gets the reserved field (4 bytes, always zero for volume directory entry).
    /// </summary>
    public uint Reserved { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ApplePascalVolumeDirectoryEntry"/> struct.
    /// </summary>
    /// <param name="data">The byte data representing the directory entry.</param>
    /// <exception cref="ArgumentException">Thrown if the data length is not correct or if any of the fields contain invalid values.</exception>
    public ApplePascalVolumeDirectoryEntry(ReadOnlySpan<byte> data)
    {
        if (data.Length != Size)
        {
            throw new ArgumentException($"Data must be exactly {Size} bytes long.", nameof(data));
        }

        // Structure documented in https://ciderpress2.com/formatdoc/Pascal-notes.html
        int offset = 0;

        // System area start block number (always 0)
        SystemAreaBlockNumber = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset, 2));
        offset += 2;

        if (SystemAreaBlockNumber != 0)
        {
            throw new ArgumentException("Invalid directory entry: System area block number must be 0.", nameof(data));
        }

        // Next block (first block after directory; always 6)
        NextBlockNumber = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset, 2));
        offset += 2;

        if (NextBlockNumber != 6)
        {
            throw new ArgumentException("Invalid directory entry: Next block number must be 6.", nameof(data));
        }

        // +$04 / 2: file type ($00)
        FileType = (ApplePascalFileType)BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset, 2));
        offset += 2;

        if (FileType != ApplePascalFileType.VolumeDirectoryHeader)
        {
            throw new ArgumentException("Invalid directory entry: File type must be 0 (VolumeDirectoryHeader).", nameof(data));
        }

        // +$06 / 8: volume name, prefixed with length byte
        VolumeNameLength = data[offset];
        offset += 1;

        if (VolumeNameLength > 7)
        {
            throw new ArgumentException("Invalid directory entry: Volume name length byte must be between 0 and 7.", nameof(data));
        }

        VolumeName = new String7(data.Slice(offset, String7.Size));
        offset += String7.Size;

        // +$0e / 2: number of blocks in volume
        NumberOfBlocks = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset, 2));
        offset += 2;

        if (NumberOfBlocks < 5)
        {
            throw new ArgumentException("Invalid directory entry: Number of blocks must be at least 5.", nameof(data));
        }

        // +$10 / 2: number of files in directory
        NumberOfFiles = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset, 2));
        offset += 2;

        if (NumberOfFiles > 77)
        {
            throw new ArgumentException("Invalid directory entry: Number of files must be between 0 and 77.", nameof(data));
        }

        // +$12 / 2: last access time (declared as "integer", definition unclear; always zero?)
        LastAccessDate = new ApplePascalTimestamp(data.Slice(offset, ApplePascalTimestamp.Size));
        offset += ApplePascalTimestamp.Size;

        // +$14 / 2: most recently set date value
        MostRecentlySetDate = new ApplePascalTimestamp(data.Slice(offset, ApplePascalTimestamp.Size));
        offset += ApplePascalTimestamp.Size;

        // +$16 / 4: (reserved)
        Reserved = BinaryPrimitives.ReadUInt32LittleEndian(data.Slice(offset, 4));
        offset += 4;

        Debug.Assert(offset == data.Length, "All data should be consumed after parsing directory entry.");
    }
}
