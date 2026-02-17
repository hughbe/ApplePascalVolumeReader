using System.Buffers.Binary;
using System.Diagnostics;

namespace ApplePascalVolumeReader;

/// <summary>
/// Represents the flags field of an Apple Pascal volume entry.
/// The file type is stored in bits 0-3, bit 15 is used for filer wildcards,
/// and other bits are reserved.
/// </summary>
public readonly struct ApplePascalDirectoryEntryFlags
{
    /// <summary>
    /// Gets the size of the Apple Pascal volume entry flags in bytes.
    /// </summary>
    public const int Size = 2;

    /// <summary>
    /// Gets the raw 2-byte flags value.
    /// </summary>
    public ushort RawValue { get; }

    /// <summary>
    /// Gets the file type from bits 0-3.
    /// </summary>
    public ApplePascalFileType FileType => (ApplePascalFileType)(RawValue & 0x0F);

    /// <summary>
    /// Gets a value indicating whether the filer wildcard flag (bit 15) is set.
    /// </summary>
    public bool FilerWildcard => (RawValue & 0x8000) != 0;

    /// <summary>
    /// Initializes a new instance of the <see cref="ApplePascalDirectoryEntryFlags"/> struct.
    /// </summary>
    /// <param name="data">The byte data.</param>
    /// <exception cref="ArgumentException">Thrown if the data length is not correct.</exception>
    public ApplePascalDirectoryEntryFlags(ReadOnlySpan<byte> data)
    {
        if (data.Length != Size)
        {
            throw new ArgumentException($"Data must be exactly {Size} bytes long.", nameof(data));
        }

        // Structure documented in https://ciderpress2.com/formatdoc/Pascal-notes.html
        int offset = 0;

        RawValue = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset, 2));
        offset += 2;

        Debug.Assert(offset == data.Length, "Did not consume all bytes in ApplePascalDirectoryEntryFlags");
    }
}
