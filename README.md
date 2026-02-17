# ApplePascalVolumeReader

A lightweight .NET library for reading Apple Pascal volumes from Apple II disk images. Supports parsing the volume directory, enumerating files with metadata, and extracting file data. Handles DOS 3.3 sector-ordered (.dsk/.do) disk images via built-in interleave conversion.

## Features

- Read Apple Pascal volume directories and file entries
- Extract individual files from Pascal volumes
- Decode Apple Pascal text files (header stripping, page layout, DLE-blank decompression)
- Parse file metadata: name, type, size, modification date
- Support for all Apple Pascal file types (code, text, data, etc.)
- Built-in DOS 3.3 to ProDOS sector interleave conversion
- Support for .NET 9.0
- Zero external dependencies (core library)

## Installation

Add the project reference to your .NET application:

```sh
dotnet add reference path/to/ApplePascalVolumeReader.csproj
```

Or, if published on NuGet:

```sh
dotnet add package ApplePascalVolumeReader
```

## Usage

### Reading a Pascal Volume

```csharp
using ApplePascalVolumeReader;
using ApplePascalVolumeReader.Utilities;

// Open a disk image file
using var fileStream = File.OpenRead("disk.dsk");

// .dsk and .do files use DOS 3.3 sector ordering. Wrap with an
// interleave stream that translates reads to ProDOS block order
// on-the-fly, without copying the entire image.
using Stream stream = new Dos33InterleaveStream(fileStream);

// Parse the Pascal volume
var volume = new ApplePascalVolume(stream);

// Get volume information
var dir = volume.VolumeDirectoryEntry;
Console.WriteLine($"Volume Name: {dir.VolumeName}");
Console.WriteLine($"Number of Blocks: {dir.NumberOfBlocks}");
Console.WriteLine($"Number of Files: {dir.NumberOfFiles}");
```

### Listing and Extracting Files

```csharp
foreach (var entry in volume.Entries)
{
    Console.WriteLine($"{entry.FileName} ({entry.Flags.FileType}, {entry.FileSize} bytes)");

    // Extract the file data
    byte[] data = volume.GetFileData(entry);
    File.WriteAllBytes(entry.FileName.ToString(), data);
}

// Or write directly to a stream for large files
using var outputStream = File.Create("output.bin");
volume.GetFileData(volume.Entries[0], outputStream);
```

### Decoding Text Files

Apple Pascal text files use a special format with a header page, two-block text pages, CR line endings, and optional DLE-blank space compression. The `TextFile` struct handles all of this automatically:

```csharp
foreach (var entry in volume.Entries)
{
    if (entry.Flags.FileType == ApplePascalFileType.TextFile)
    {
        var textFile = new TextFile(volume, entry);
        Console.WriteLine(textFile.Value);
    }
}
```

## API Overview

### ApplePascalVolume

The main class for reading Apple Pascal volumes.

- `ApplePascalVolume(Stream stream)` - Opens a Pascal volume from a seekable, readable stream
- `VolumeDirectoryEntry` - Gets the volume directory entry containing volume metadata
- `Entries` - Gets the file entries in the volume directory
- `GetFileData(ApplePascalDirectoryEntry)` - Extracts file data as a byte array
- `GetFileData(ApplePascalDirectoryEntry, Span<byte>)` - Extracts file data into a caller-provided span (zero-allocation)
- `GetFileData(ApplePascalDirectoryEntry, Stream)` - Extracts file data to a stream

### ApplePascalVolumeDirectoryEntry

Contains the volume header metadata (26 bytes):

- `SystemAreaBlockNumber` - System area start block (always 0)
- `NextBlockNumber` - First block after directory (always 6)
- `FileType` - File type (always VolumeDirectoryHeader)
- `VolumeNameLength` - Length of the volume name (0-7)
- `VolumeName` - Volume name (up to 7 characters)
- `NumberOfBlocks` - Number of 512-byte blocks in the volume
- `NumberOfFiles` - Number of files in the directory (max 77)
- `LastAccessDate` - Last access date
- `MostRecentlySetDate` - Most recently set date

### ApplePascalDirectoryEntry

Contains file entry metadata (26 bytes):

- `FileStartBlock` - Starting block number of the file
- `FirstBlockPastEndOfFile` - First block past end of file (last block + 1)
- `Flags` - Entry flags including file type
- `FileNameLength` - Length of the file name (0-15)
- `FileName` - File name (up to 15 characters)
- `NumberOfBytesInLastBlock` - Bytes used in the last block (0-512)
- `LastModificationDate` - Last modification date
- `FileSize` - Total file size in bytes (calculated)

### ApplePascalFileType

Enum of file types used in Apple Pascal volumes:

- `VolumeDirectoryHeader` (0) - Volume directory header
- `XdskFile` (1) - .BAD - Damaged disk blocks
- `CodeFile` (2) - .CODE - Machine-executable code
- `TextFile` (3) - .TEXT - Human-readable text
- `InfoFile` (4) - .INFO
- `DataFile` (5) - .DATA - Arbitrary data
- `GrafFile` (6) - .GRAF
- `FotoFile` (7) - .FOTO
- `SecureDir` (8)

### TextFile

Decodes Apple Pascal text files, handling the special on-disk format:

- `TextFile(ApplePascalVolume, ApplePascalDirectoryEntry)` - Reads and decodes a text file from the volume
- `Value` - The decoded text content as a string

The decoder skips the 2-block (1024-byte) header page, reads two-block text pages with CR (ASCII 13) line endings, strips NUL (ASCII 0) page padding, and expands DLE-blank (ASCII 16) space compression.

### Dos33InterleaveStream

A read-only stream wrapper that translates ProDOS block-order reads into DOS 3.3 sector positions on-the-fly, without copying the entire image:

- `Dos33InterleaveStream(Stream)` - Wraps a DOS 3.3 sector-ordered stream

## Building

Build the project using the .NET SDK:

```sh
dotnet build
```

Run tests:

```sh
dotnet test
```

## ApplePascalVolumeDumper CLI

Extract files from an Apple Pascal volume disk image. The dumper displays volume metadata, lists files, and extracts all files to a directory. Text files (.TEXT) are automatically decoded from Apple Pascal's on-disk format to plain text.

### Install/Build

```sh
dotnet build dumper/ApplePascalVolumeDumper.csproj -c Release
```

### Usage

```sh
apple-pascal-volume-dumper <input> [-o|--output <path>]
```

#### Arguments

- `<input>`: Path to the disk image file (.dsk, .do, .po)
- `-o|--output`: Output directory for extracted files (defaults to input filename without extension)

#### Example

```sh
# Extract to default directory
apple-pascal-volume-dumper "Apple Pascal 1.1 APPLE0.dsk"

# Extract to specific directory
apple-pascal-volume-dumper "Apple Pascal 1.1 APPLE0.dsk" -o extracted

# Output:
# Reading Apple Pascal volume: Apple Pascal 1.1 APPLE0.dsk
#
# ┌───────────────────────┬────────────┐
# │ Property              │ Value      │
# ├───────────────────────┼────────────┤
# │ Volume Name           │ APPLE0     │
# │ Number of Blocks      │ 280        │
# │ Number of Files       │ 5          │
# │ Last Access Date      │ (none)     │
# │ Most Recently Set Date│ 1981-08-12 │
# └───────────────────────┴────────────┘
#
# ┌───────────┬──────────┬─────────────┬─────────────┬───────────────┐
# │ File Name │ Type     │ Size (bytes)│ Start Block │ Last Modified │
# ├───────────┼──────────┼─────────────┼─────────────┼───────────────┤
# │ SYSTEM    │ CodeFile │ 12,800      │ 6           │ 1981-08-12    │
# │ ...       │ ...      │ ...         │ ...         │ ...           │
# └───────────┴──────────┴─────────────┴─────────────┴───────────────┘
#
# Extraction complete
# Output directory: /path/to/Apple Pascal 1.1 APPLE0
#
# Extracted files:
#   - SYSTEM.CODE (12,800 bytes)
#   - ...
```

## Requirements

- .NET 9.0 or later

## License

MIT License. See [LICENSE](LICENSE) for details.

Copyright (c) 2025 Hugh Bellamy

## About Apple Pascal Volumes

Apple Pascal is a programming language and operating system that ran on Apple II computers. The Apple Pascal filesystem organizes data on disk using a simple flat directory structure:

- Blocks 0-1: Boot blocks (reserved)
- Blocks 2-5: Volume directory (2048 bytes, up to 77 file entries + 1 volume header)
- Block 6+: File data stored contiguously

Each directory entry is 26 bytes and contains the file name, type, block range, and modification date. The volume supports up to 77 files regardless of disk size.

Disk images in DOS 3.3 sector order (.dsk, .do) require sector interleave conversion to ProDOS block order before the Pascal filesystem can be read. The `Dos33InterleaveStream` wrapper translates reads on-the-fly with zero additional allocation.

## Related Projects


- [AppleDiskImageReader](https://github.com/hughbe/AppleDiskImageReader) - Reader for Apple II universal disk (.2mg) images
- [AppleIIDiskReader](https://github.com/hughbe/AppleIIDiskReader) - Reader for Apple II DOS 3.3 disk (.dsk) images
- [ProDosVolumeReader](https://github.com/hughbe/ProDosVolumeReader) - Reader for ProDOS (.po) volumes
- [WozDiskImageReader](https://github.com/hughbe/WozDiskImageReader) - Reader for WOZ (.woz) disk images
- [DiskCopyReader](https://github.com/hughbe/DiskCopyReader) - Reader for Disk Copy 4.2 (.dc42) images
- [MfsReader](https://github.com/hughbe/MfsReader) - Reader for MFS (Macintosh File System) volumes
- [HfsReader](https://github.com/hughbe/HfsReader) - Reader for HFS (Hierarchical File System) volumes
- [HfsPlusReader](https://github.com/hughbe/HfsPlusReader) - Reader for HFS+ (Hierarchical File System+) volumes
- [ApplePartitionMapReader](https://github.com/hughbe/ApplePartitionMapReader) - Reader for Apple Partition Map (APM) images
- [ResourceForkReader](https://github.com/hughbe/ResourceForkReader) - Reader for Macintosh resource forks
- [BinaryIIReader](https://github.com/hughbe/BinaryIIReader) - Reader for Binary II (.bny, .bxy) archives
- [StuffItReader](https://github.com/hughbe/StuffItReader) - Reader for StuffIt (.sit) archives
- [ShrinkItReader](https://github.com/hughbe/ShrinkItReader) - Reader for ShrinkIt (.shk, .sdk) archives

## Documentation

- [Apple Pascal Volume Format - CiderPress2](https://ciderpress2.com/formatdoc/Pascal-notes.html)
- [Pascal 1.3 Manual](https://archive.org/details/apple-ii-pascal-1.3)
