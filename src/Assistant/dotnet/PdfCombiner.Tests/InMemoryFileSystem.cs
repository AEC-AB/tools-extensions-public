using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;

namespace PdfCombiner.Tests;

internal sealed class InMemoryFileSystem : IFileSystem
{
    private readonly HashSet<string> _directories = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<(string folder, string pattern), string[]> _files = new();

    public string CurrentDirectory { get; set; } = @"C:\Temp";

    public List<(string folder, string pattern)> FileSearches { get; } = new();

    public void AddDirectory(string path)
    {
        if (!string.IsNullOrWhiteSpace(path))
        {
            _directories.Add(Normalize(path));
        }
    }

    public void SetFiles(string folder, string pattern, params string[] files)
    {
        var key = (Normalize(folder), pattern);
        _files[key] = files ?? Array.Empty<string>();
    }

    public bool DirectoryExists(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        return _directories.Contains(Normalize(path));
    }

    public string GetCurrentDirectory() => CurrentDirectory;

    public string[] GetFiles(string path, string searchPattern, SearchOption option)
    {
        FileSearches.Add((path, searchPattern));

        var key = (Normalize(path), searchPattern);
        if (_files.TryGetValue(key, out var files))
        {
            return files;
        }

        return Array.Empty<string>();
    }

    private static string Normalize(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return string.Empty;
        }

        return Path.TrimEndingDirectorySeparator(path).Replace('/', '\\');
    }
}
