using Spectre.Console;
using Spectre.Console.Cli;
using ApplePascalVolumeReader;
using ApplePascalVolumeReader.Utilities;

public sealed class Program
{
    public static int Main(string[] args)
    {
        var app = new CommandApp<ExtractCommand>();
        app.Configure(config =>
        {
            config.SetApplicationName("apple-pascal-volume-dumper");
            config.ValidateExamples();
        });

        return app.Run(args);
    }
}

sealed class ExtractSettings : CommandSettings
{
    [CommandArgument(0, "<input>")]
    public required string Input { get; init; }

    [CommandOption("-o|--output")]
    public string? Output { get; init; }
}

sealed class ExtractCommand : AsyncCommand<ExtractSettings>
{
    public override async Task<int> ExecuteAsync(CommandContext context, ExtractSettings settings, CancellationToken cancellationToken)
    {
        var input = new FileInfo(settings.Input);
        if (!input.Exists)
        {
            AnsiConsole.MarkupLine($"[red]Input file not found[/]: {input.FullName}");
            return -1;
        }

        AnsiConsole.MarkupLine($"[cyan]Reading Apple Pascal volume[/]: {input.Name}");
        AnsiConsole.WriteLine();

        await using var fileStream = input.OpenRead();

        // .dsk and .do files use DOS 3.3 sector ordering. Wrap with an
        // interleave stream that translates reads to ProDOS block order
        // on-the-fly, without copying the entire image.
        var diskExtension = Path.GetExtension(input.Name).ToLowerInvariant();
        Stream stream = diskExtension is ".dsk" or ".do"
            ? new Dos33InterleaveStream(fileStream)
            : fileStream;

        ApplePascalVolume volume;

        try
        {
            volume = new ApplePascalVolume(stream);
        }
        catch (Exception ex)
        {
            AnsiConsole.MarkupLine($"[red]Error reading Apple Pascal volume[/]: {ex.Message}");
            return -1;
        }

        // Display volume information
        var table = new Table();
        table.Border(TableBorder.Rounded);
        table.AddColumn("Property");
        table.AddColumn("Value");

        var dir = volume.VolumeDirectoryEntry;
        table.AddRow("Volume Name", dir.VolumeName.ToString().Substring(0, dir.VolumeNameLength));
        table.AddRow("Number of Blocks", dir.NumberOfBlocks.ToString());
        table.AddRow("Number of Files", dir.NumberOfFiles.ToString());
        table.AddRow("Last Access Date", FormatTimestamp(dir.LastAccessDate));
        table.AddRow("Most Recently Set Date", FormatTimestamp(dir.MostRecentlySetDate));

        AnsiConsole.Write(table);
        AnsiConsole.WriteLine();

        // Display file listing
        if (volume.Entries.Length > 0)
        {
            var fileTable = new Table();
            fileTable.Border(TableBorder.Rounded);
            fileTable.AddColumn("File Name");
            fileTable.AddColumn("Type");
            fileTable.AddColumn("Size (bytes)");
            fileTable.AddColumn("Start Block");
            fileTable.AddColumn("Last Modified");

            foreach (var entry in volume.Entries)
            {
                fileTable.AddRow(
                    entry.FileName.ToString().Substring(0, entry.FileNameLength),
                    entry.Flags.FileType.ToString(),
                    entry.FileSize.ToString("N0"),
                    entry.FileStartBlock.ToString(),
                    FormatTimestamp(entry.LastModificationDate));
            }

            AnsiConsole.Write(fileTable);
            AnsiConsole.WriteLine();
        }

        // Determine output path
        var outputPath = settings.Output ?? Path.GetFileNameWithoutExtension(input.Name);
        var outputDir = new DirectoryInfo(outputPath);
        if (!outputDir.Exists)
        {
            outputDir.Create();
        }

        var extractedFiles = new List<string>();

        // Extract files
        await AnsiConsole.Status()
            .StartAsync("Extracting files...", async ctx =>
            {
                foreach (var entry in volume.Entries)
                {
                    var fileName = entry.FileName.ToString()[..entry.FileNameLength];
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

                    if (!fileName.EndsWith(fileExtension, StringComparison.OrdinalIgnoreCase))
                    {
                        fileName += fileExtension;
                    }

                    var outputFilePath = Path.Combine(outputDir.FullName, fileName);

                    if (entry.Flags.FileType == ApplePascalFileType.TextFile)
                    {
                        var textFile = new TextFile(volume, entry);
                        await File.WriteAllTextAsync(outputFilePath, textFile.Value, cancellationToken);
                    }
                    else
                    {
                        await using var outputStream = File.Create(outputFilePath);
                        volume.GetFileData(entry, outputStream);
                    }

                    extractedFiles.Add(outputFilePath);
                }
            });

        AnsiConsole.WriteLine();
        AnsiConsole.MarkupLine($"[green]Extraction complete[/]");
        AnsiConsole.MarkupLine($"Output directory: [yellow]{outputDir.FullName}[/]");
        AnsiConsole.WriteLine();

        AnsiConsole.MarkupLine("[cyan]Extracted files:[/]");
        foreach (var file in extractedFiles)
        {
            var fileInfo = new FileInfo(file);
            AnsiConsole.MarkupLine($"  - [yellow]{Path.GetFileName(file)}[/] ({fileInfo.Length:N0} bytes)");
        }

        return 0;
    }

    private static string FormatTimestamp(ApplePascalTimestamp timestamp)
    {
        var dateTime = timestamp.ToDateTime();
        return dateTime == DateTime.MinValue ? "(none)" : dateTime.ToString("yyyy-MM-dd");
    }
}
