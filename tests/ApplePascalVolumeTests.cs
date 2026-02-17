using System.Diagnostics;
using ApplePascalVolumeReader.Utilities;

namespace ApplePascalVolumeReader.Tests;

public class ApplePascalVolumeTests
{
    public static TheoryData<string> DiskImages =>
    [
        "Apple II Diskware/Pascal/Apple Fortran FORT1.do",
        "Apple II Diskware/Pascal/Apple Fortran FORT2_ 680-0047-00.dsk",
        "Apple II Diskware/Pascal/Apple II Pascal 1.1 APPLE0_ 680-0003-01.dsk",
        "Apple II Diskware/Pascal/Apple II Pascal 1.1 APPLE1_ 680-0004-01.dsk",
        "Apple II Diskware/Pascal/Apple II Pascal 1.1 APPLE2_ 680-0005-01.dsk",
        "Apple II Diskware/Pascal/Apple II Pascal 1.1 APPLE3_ 680-0006-01.dsk",
        "Apple II Diskware/Pascal/Apple II Pascal 1.3 APPLE0_ 680-0282-A.dsk",
        "Apple II Diskware/Pascal/Apple II Pascal 1.3 APPLE1_ 680-0283-A.dsk",
        "Apple II Diskware/Pascal/Apple II Pascal 1.3 APPLE2_ 680-0284-A.dsk",
        "Apple II Diskware/Pascal/Apple II Pascal 1.3 APPLE3_ 680-0290-A.dsk",
        "Apple II Diskware/Pascal/Apple Pascal 0 - 680-0003-01.dsk",
        "Apple II Diskware/Pascal/Apple Pascal 1 - 680-0004-01.dsk",
        "Apple II Diskware/Pascal/Apple Pascal 2 - 680-0005-01.dsk",
        "Apple II Diskware/Pascal/Apple Pascal 3 - 680-0006-01.dsk",
        "Apple II Diskware/Pascal/Apple Pascal Basics Integer & Applesoft II - 680-0002-01.dsk",
        "Apple II Diskware/Pascal/Apple Presents Apple - B680-0178-A.dsk",
        "Apple II Diskware/Pascal/Apple SuperPILOT Demo Files 951-5038-A.dsk",
        "Apple II Diskware/Pascal/DOS 3.3 Basics - 680-0052-00.dsk",
        "Apple II Diskware/Pascal/Pascal Profile Manager - Startup - 680-0250-A.dsk",
        "Apple II Diskware/Pascal/Quick File II Program - 680-0183-A.dsk",
        "ftp.apple.asimov.net/images/programming/pascal/A2PascalExamples.zip/PASCAL01.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/A2PascalExamples.zip/PASCAL02.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/A2PascalExamples.zip/PASCAL03.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/A2PascalExamples.zip/PASCAL04.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/A2PascalExamples.zip/PASCAL05.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/A2PascalExamples.zip/PASCAL06.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/A2PascalExamples.zip/PASCAL07.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/A2PascalExamples.zip/PASCAL08.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/A2PascalExamples.zip/PASCAL09.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/A2PascalExamples.zip/PASCAL10.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/A2PascalExamples.zip/PASCAL11.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/A2PascalExamples.zip/PASCAL12.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/instant/Apple Presents Apple II Instant Pascal - Side A.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/instant/Apple Presents Apple II Instant Pascal - Side B.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/ucsd/UCSD 1.2 utilities.zip/UCSD Pascal 1.2_0.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/ucsd/UCSD 1.2 utilities.zip/UCSD Pascal 1.2_1.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/ucsd/UCSD 1.2 utilities.zip/UCSD Pascal 1.2_2.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/ucsd/UCSD 1.2 utilities.zip/UCSD Pascal 1.2_3.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/ucsd/UCSD Pascal 1.0_0.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/ucsd/UCSD Pascal 1.0_1.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/ucsd/UCSD Pascal 1.0_2.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/ucsd/UCSD Pascal 1.0_3.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/ucsd/UCSD Pascal 1.1_0.dsk",
        "ftp.apple.asimov.net/images/programming/pascal/ucsd/UCSD Pascal 1.1_1.dsk",
        "ftp.apple.asimov.net/images/programming/pascal/ucsd/UCSD Pascal 1.1_2.dsk",
        "ftp.apple.asimov.net/images/programming/pascal/ucsd/UCSD Pascal 1.1_3.dsk",
        "ftp.apple.asimov.net/images/programming/pascal/ucsd/UCSD Pascal 1.2_0.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/ucsd/UCSD Pascal 1.2_1 Patched.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/ucsd/UCSD Pascal 1.2_1.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/ucsd/UCSD Pascal 1.2_2.DSK",
        "ftp.apple.asimov.net/images/programming/pascal/ucsd/UCSD Pascal 1.2_3.DSK",
    ];

    [Theory]
    [MemberData(nameof(DiskImages))]
    public void Ctor_Stream(string diskName)
    {
        var filePath = Path.Combine("Samples", diskName);
        using var fileStream = File.OpenRead(filePath);

        // .dsk and .do files use DOS 3.3 sector ordering. Wrap with an
        // interleave stream that translates reads to ProDOS block order
        // on-the-fly, without copying the entire image.
        var diskExtension = Path.GetExtension(filePath).ToLowerInvariant();
        using Stream stream = diskExtension is ".dsk" or ".do"
            ? new Dos33InterleaveStream(fileStream)
            : fileStream;

        var image = new ApplePascalVolume(stream);

        // Create output directory based on disk name (without extension)
        string diskNameWithoutExtension = Path.GetFileNameWithoutExtension(diskName);
        string outputDir = Path.Combine("Output", diskNameWithoutExtension);

        // Delete the output directory if it exists
        if (Directory.Exists(outputDir))
        {
            Directory.Delete(outputDir, true);
        }

        Directory.CreateDirectory(outputDir);

        Debug.WriteLine($"Extracting files from disk image: {diskName} ({image.Entries.Length} files)");
        foreach (var entry in image.Entries)
        {
            Debug.WriteLine($"Extracting file: {entry.FileName} (size: {entry.FileSize} bytes, type: {entry.Flags.FileType})");
            var fileExtension = entry.Flags.FileType switch
            {
                ApplePascalFileType.XdskFile => ".BAD",
                ApplePascalFileType.CodeFile => ".CODE",
                ApplePascalFileType.TextFile => ".TEXT",
                ApplePascalFileType.DataFile => ".DATA",
                ApplePascalFileType.GrafFile => ".GRAF",
                ApplePascalFileType.FotoFile => ".FOTO",
                _ => ".BIN"
            };
            var fileName = entry.FileName.ToString()[..entry.FileNameLength];
            if (!fileName.EndsWith(fileExtension, StringComparison.OrdinalIgnoreCase))
            {
                fileName += fileExtension;
            }

            var outputFilePath = Path.Combine(outputDir, fileName);

            if (entry.Flags.FileType == ApplePascalFileType.TextFile)
            {
                var textFile = new TextFile(image, entry);
                File.WriteAllText(outputFilePath, textFile.Value);
            }
            else
            {
                using var outputStream = File.Create(outputFilePath);
                image.GetFileData(entry, outputStream);
            }
        }
    }

    [Fact]
    public void Ctor_NullStream_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>("stream", () => new ApplePascalVolume(null!));
    }
}
