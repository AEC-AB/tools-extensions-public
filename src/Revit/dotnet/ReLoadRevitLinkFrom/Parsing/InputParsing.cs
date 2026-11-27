using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace ReLoadRevitLinkFrom.Parsing;

/// <summary>
/// Thrown when a user input (Folder Path, 'Files' variable) cannot be used. The message is shown to the user.
/// </summary>
internal class InvalidInputException(string message) : Exception(message);

/// <summary>
/// One line of the 'Files' variable.
/// </summary>
internal record FilesEntry(string FileName, Guid ModelGuid, string? ItemUrn);

internal static class FolderPathParser
{
    /// <summary>
    /// Splits a folder path such as <c>Project Files/02_WIP/Mechanical</c> into its folder names.
    /// Accepts '/' and '\' as separators and ignores leading, trailing, and repeated separators.
    /// </summary>
    public static List<string> Split(string? folderPath)
    {
        var segments = (folderPath ?? string.Empty)
            .Split(['/', '\\'])
            .Select(x => x.Trim())
            .Where(x => x.Length > 0)
            .ToList();

        if (segments.Count == 0)
            throw new InvalidInputException("Folder Path is empty. Enter a path such as 'Project Files/02_WIP/Mechanical'.");

        return segments;
    }

    public static bool NameEquals(string? folderName, string segment)
    {
        return string.Equals(folderName?.Trim(), segment, StringComparison.OrdinalIgnoreCase);
    }
}

internal static class FilesVariableParser
{
    private static readonly char[] InvalidPathChars = ['"', '<', '>', '|'];

    /// <summary>
    /// Parses the 'Files' variable. Each non-blank line is <c>Path/File.rvt;ModelGuid</c>,
    /// with <c>;ModelItemUrn</c> appended when <paramref name="requireItemUrn"/> is true (Revit 2021 and older).
    /// Accepts LF and CRLF line endings and ignores blank lines.
    /// </summary>
    public static List<FilesEntry> Parse(string? value, bool requireItemUrn)
    {
        var lines = (value ?? string.Empty)
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim())
            .Where(x => x.Length > 0)
            .ToList();

        if (lines.Count == 0)
            throw new InvalidInputException("The 'Files' variable is empty. Add one line per link.");

        var expected = requireItemUrn
            ? "'Project/Folder/File.rvt;ModelGuid;ModelItemUrn'"
            : "'Project/Folder/File.rvt;ModelGuid'";

        return lines.Select(line =>
        {
            var parts = line.Split(';').Select(x => x.Trim()).ToArray();

            var partsValid = requireItemUrn ? parts.Length == 3 : parts.Length >= 2;
            if (!partsValid)
                throw new InvalidInputException($"Line '{line}' in the 'Files' variable has the wrong format. Use {expected}.");

            // Path.GetFileName throws for these characters on .NET Framework (Revit 2019 to 2024), so check first.
            if (parts[0].IndexOfAny(InvalidPathChars) >= 0 || parts[0].Any(char.IsControl))
                throw new InvalidInputException($"Line '{line}' in the 'Files' variable has the wrong format. Remove quotes and the characters < > |. Use {expected}.");

            var fileName = Path.GetFileName(parts[0]);
            if (string.IsNullOrEmpty(fileName))
                throw new InvalidInputException($"Line '{line}' in the 'Files' variable has no file name. Use {expected}.");

            if (!Guid.TryParse(parts[1], out var modelGuid))
                throw new InvalidInputException($"Line '{line}' in the 'Files' variable has an invalid model GUID. Use {expected}.");

            string? itemUrn = null;
            if (requireItemUrn)
            {
                itemUrn = parts[2];
                if (itemUrn.Length == 0)
                    throw new InvalidInputException($"Line '{line}' in the 'Files' variable has no model item URN. Use {expected}.");
            }

            return new FilesEntry(fileName, modelGuid, itemUrn);
        }).ToList();
    }
}
