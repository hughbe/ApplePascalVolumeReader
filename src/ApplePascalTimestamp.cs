using System.Buffers.Binary;
using System.Diagnostics;

namespace ApplePascalVolumeReader;

/// <summary>
/// Represents a Apple Pascal date and time.
/// </summary>
public readonly struct ApplePascalTimestamp
{
    /// <summary>
    /// Gets the size of the Apple Pascal date/time structure in bytes.
    /// </summary>
    public const int Size = 2;

    /// <summary>
    /// Gets the raw 2-byte Apple Pascal date/time value.
    /// </summary>
    public ushort RawData { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ApplePascalTimestamp"/> struct.
    /// </summary>
    /// <param name="data">The byte data.</param>
    /// <exception cref="ArgumentException">Thrown if the data length is not correct.</exception>
    public ApplePascalTimestamp(ReadOnlySpan<byte> data)
    {
        if (data.Length != Size)
        {
            throw new ArgumentException($"Data must be exactly {Size} bytes long.", nameof(data));
        }

        // Structure documented in https://ciderpress2.com/formatdoc/Pascal-notes.html
        int offset = 0;

        RawData = BinaryPrimitives.ReadUInt16LittleEndian(data.Slice(offset, 2));
        offset += 2;

        Debug.Assert(offset == data.Length, "Did not consume all bytes in ApplePascalTimestamp");
    }

    /// <summary>
    /// Converts the Apple Pascal date/time to a <see cref="DateTime"/> object.
    /// </summary>
    /// <returns>>The corresponding <see cref="DateTime"/>.</returns>
    public DateTime ToDateTime()
    {
        var month = RawData & 0x0F;
        if (month == 0)
        {
            // A zero month means "meaningless date".
            return DateTime.MinValue;
        }

        var year = (RawData >> 9) & 0x7F;
        if (year < 40)
        {
            // 0-39 maps to 2000-2039.
            year += 100;
        }

        var day = (RawData >> 4) & 0x1F;

        return new DateTime(1900 + year, month, day);
    }

    /// <summary>
    /// Implicit conversion from <see cref="ApplePascalTimestamp"/> to <see cref="DateTime"/>.
    /// </summary>
    /// <param name="ApplePascalTimestamp">The Apple Pascal date/time.</param>
    public static implicit operator DateTime(ApplePascalTimestamp ApplePascalTimestamp) => ApplePascalTimestamp.ToDateTime();
}
