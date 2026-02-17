using System.Text;

namespace ApplePascalVolumeReader;

/// <summary>
/// Represents a text file on an Apple Pascal volume.
/// This is a wrapper around a directory entry that provides convenient access
/// to the file's contents as text, decoding the data using the appropriate
/// character encoding for Apple Pascal text files.
/// </summary>
public readonly struct TextFile
{
    private const int BlockSize = 512;
    private const int HeaderSize = 2 * BlockSize; // 1024 bytes
    private const int PageSize = 2 * BlockSize;   // 1024 bytes per page
    private const byte CR = 0x0D;  // RETURN character (ASCII 13)
    private const byte NUL = 0x00; // NUL padding character
    private const byte DLE = 0x10; // DLE control character (ASCII 16)

    /// <summary>
    /// The text content of the file, decoded from the raw data on the volume.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Initializes a new instance of the <see cref="TextFile"/> struct by reading
    /// and decoding the text content from the volume.
    /// </summary>
    /// <param name="volume">The Apple Pascal volume containing the file.</param>
    /// <param name="entry">The directory entry for the text file.</param>
    /// <exception cref="ArgumentNullException">Thrown if <paramref name="volume"/> is null.</exception>
    public TextFile(ApplePascalVolume volume, ApplePascalDirectoryEntry entry)
    {
        ArgumentNullException.ThrowIfNull(volume);

        int fileSize = entry.FileSize;
        if (fileSize <= HeaderSize)
        {
            Value = string.Empty;
            return;
        }

        var stream = volume.SeekStreamToEntry(entry);

        // Skip the 2-block (1024 byte) header page.
        stream.Seek(HeaderSize, SeekOrigin.Current);

        int dataSize = fileSize - HeaderSize;
        var sb = new StringBuilder(dataSize);

        // Read and decode one page at a time using a stack-allocated buffer.
        Span<byte> page = stackalloc byte[PageSize];

        int remaining = dataSize;
        while (remaining > 0)
        {
            int toRead = Math.Min(remaining, PageSize);
            var pageSlice = page[..toRead];
            stream.ReadExactly(pageSlice);
            remaining -= toRead;

            DecodePage(pageSlice, sb);
        }

        Value = sb.ToString();
    }

    private static void DecodePage(ReadOnlySpan<byte> page, StringBuilder sb)
    {
        // Pre-allocate a char widening buffer once, reused for all plain-text runs.
        Span<char> chars = stackalloc char[page.Length];

        int i = 0;
        while (i < page.Length)
        {
            byte b = page[i];

            if (b == NUL)
            {
                // NUL padding - done with this page.
                return;
            }

            if (b == CR)
            {
                sb.Append('\n');
                i++;
                continue;
            }

            if (b == DLE)
            {
                // DLE-blank code: DLE followed by a byte containing
                // the number of spaces to indent plus 32.
                i++;
                if (i < page.Length)
                {
                    int spaceCount = page[i++] - 32;
                    if (spaceCount > 0)
                    {
                        sb.Append(' ', spaceCount);
                    }
                }
                continue;
            }

            // Scan for a contiguous run of plain characters (not NUL, CR, or DLE)
            // and append them all at once to avoid per-character Append overhead.
            int runStart = i;
            do
            {
                chars[i - runStart] = (char)page[i];
                i++;
            }
            while (i < page.Length && page[i] != NUL && page[i] != CR && page[i] != DLE);

            sb.Append(chars[..(i - runStart)]);
        }
    }
}
