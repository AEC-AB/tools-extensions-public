using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace PdfCombiner;

public partial class FolderPatternResolver(IFileSystem fileSystem)
{
    private readonly IFileSystem _fileSystem = fileSystem;

    [LibraryImport("shlwapi.dll", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int StrCmpLogicalW(string x, string y);

    public (string folderPath, string filePattern) Parse(string folderPattern)
    {
        if (string.IsNullOrWhiteSpace(folderPattern))
        {
            throw new ArgumentException("Folder pattern is required", nameof(folderPattern));
        }

        if (_fileSystem.DirectoryExists(folderPattern))
        {
            return (folderPattern, string.Empty);
        }

        if (folderPattern.Contains('*') || folderPattern.Contains('?'))
        {
            var directoryPath = Path.GetDirectoryName(folderPattern);
            var fileName = Path.GetFileName(folderPattern);

            if (string.IsNullOrEmpty(directoryPath))
            {
                directoryPath = _fileSystem.GetCurrentDirectory();
            }

            return (directoryPath, fileName);
        }

        var potentialDirectory = folderPattern;

        if (Path.HasExtension(folderPattern))
        {
            potentialDirectory = Path.GetDirectoryName(folderPattern);
            if (string.IsNullOrEmpty(potentialDirectory))
            {
                potentialDirectory = _fileSystem.GetCurrentDirectory();
            }
        }

        return (potentialDirectory, string.Empty);
    }

    public string[] GetPdfFiles(string folderPath, string filePattern)
    {
        var searchPattern = string.IsNullOrWhiteSpace(filePattern) ? "*.pdf" : filePattern;

        if (!searchPattern.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) &&
            !searchPattern.Contains('*') &&
            !searchPattern.Contains('?'))
        {
            searchPattern += "*.pdf";
        }
        else if (!searchPattern.Contains('.'))
        {
            searchPattern += ".pdf";
        }

        var files = _fileSystem.GetFiles(folderPath, searchPattern, SearchOption.TopDirectoryOnly);

        var sorted = files.OrderBy(f => f, Comparer<string>.Create(StrCmpLogicalW)).ToList();
        return [.. sorted];
    }
}
