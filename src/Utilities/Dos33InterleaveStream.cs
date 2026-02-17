namespace ApplePascalVolumeReader.Utilities;

/// <summary>
/// A read-only stream that wraps a DOS 3.3 sector-ordered disk image and
/// presents its contents in ProDOS block order. Sector translation is
/// performed on-the-fly without copying the entire image, eliminating
/// the need for a second full-size buffer.
/// </summary>
/// <remarks>
/// The caller is responsible for disposing the underlying stream; this
/// wrapper does not take ownership.
/// </remarks>
public sealed class Dos33InterleaveStream : Stream
{
    private readonly Stream _stream;
    private readonly long _streamStartOffset;
    private readonly long _length;
    private long _position;

    private const int SectorSize = 256;
    private const int SectorsPerTrack = 16;

    /// <summary>
    /// Maps a ProDOS logical sector index to the corresponding DOS 3.3
    /// logical sector index within a track.
    /// </summary>
    private static ReadOnlySpan<byte> ProDosToDos33SectorMap =>
        [0, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1, 15];

    /// <summary>
    /// Initializes a new instance of the <see cref="Dos33InterleaveStream"/> class.
    /// </summary>
    /// <param name="stream">
    /// A seekable, readable stream containing the DOS 3.3 sector-ordered disk image.
    /// The image is read starting from the stream's current position.
    /// </param>
    public Dos33InterleaveStream(Stream stream)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (!stream.CanSeek || !stream.CanRead)
        {
            throw new ArgumentException("Stream must be seekable and readable.", nameof(stream));
        }

        _stream = stream;
        _streamStartOffset = stream.Position;
        _length = stream.Length - _streamStartOffset;
    }

    /// <inheritdoc />
    public override bool CanRead => true;

    /// <inheritdoc />
    public override bool CanSeek => true;

    /// <inheritdoc />
    public override bool CanWrite => false;

    /// <inheritdoc />
    public override long Length => _length;

    /// <inheritdoc />
    public override long Position
    {
        get => _position;
        set => _position = value;
    }

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin)
    {
        _position = origin switch
        {
            SeekOrigin.Begin => offset,
            SeekOrigin.Current => _position + offset,
            SeekOrigin.End => _length + offset,
            _ => throw new ArgumentOutOfRangeException(nameof(origin))
        };
        return _position;
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    /// <inheritdoc />
    public override int Read(Span<byte> buffer)
    {
        int totalRead = 0;
        while (totalRead < buffer.Length && _position < _length)
        {
            // Determine which ProDOS-order sector we're in using
            // bit operations (SectorSize=256 and SectorsPerTrack=16
            // are both powers of two).
            int sectorIndex = (int)((uint)_position >> 8);
            int offsetInSector = (int)(_position & 0xFF);
            int track = sectorIndex >> 4;
            int prodosSectorInTrack = sectorIndex & 0xF;

            // Map to the corresponding DOS 3.3 sector.
            int dos33SectorInTrack = ProDosToDos33SectorMap[prodosSectorInTrack];

            long dos33Offset = _streamStartOffset
                + ((long)((track << 4) | dos33SectorInTrack) << 8)
                + offsetInSector;

            int remainingInSector = SectorSize - offsetInSector;
            int toRead = Math.Min(remainingInSector, buffer.Length - totalRead);
            toRead = (int)Math.Min(toRead, _length - _position);

            _stream.Seek(dos33Offset, SeekOrigin.Begin);
            int bytesRead = _stream.Read(buffer.Slice(totalRead, toRead));
            if (bytesRead == 0)
            {
                break;
            }

            totalRead += bytesRead;
            _position += bytesRead;
        }

        return totalRead;
    }

    /// <inheritdoc />
    public override void Flush() { }

    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
