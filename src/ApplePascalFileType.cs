namespace ApplePascalVolumeReader;

/// <summary>
/// Defines the file types used in Apple Pascal volumes, as specified in the volume directory entries.
/// </summary>
public enum ApplePascalFileType : ushort
{
    /// <summary>
    /// 0 untypedfile - used for the volume directory header entry
    /// </summary>
    VolumeDirectoryHeader = 0,

    /// <summary>
    /// 1 xdskfile / .BAD - used to mark physically damaged disk blocks
    /// </summary>
    XdskFile = 1,

    /// <summary>
    /// 2 codefile / .CODE - machine-executable code
    /// </summary>
    CodeFile = 2,

    /// <summary>
    /// 3 textfile / .TEXT - human-readable text
    /// </summary>
    TextFile = 3,

    /// <summary>
    /// 4 infofile / .INFO - (not used)
    /// </summary>
    InfoFile = 4,

    /// <summary>
    /// 5 datafile / .DATA - arbitrary data
    /// </summary>
    DataFile = 5,

    /// <summary>
    /// 6 graffile / .GRAF - (not used)
    /// </summary>
    GrafFile = 6,

    /// <summary>
    /// 7 fotofile / .FOTO - (not used)
    /// </summary>
    FotoFile = 7,

    /// <summary>
    /// 8 securedir - (unknown)
    /// </summary>
    SecureDir = 8,
}
