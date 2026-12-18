using System.IO;

namespace PdfCombiner;

public class SystemFileSystem : IFileSystem
{
    public bool DirectoryExists(string path) => Directory.Exists(path);

    public string GetCurrentDirectory() => Directory.GetCurrentDirectory();

    public string[] GetFiles(string path, string searchPattern, SearchOption option) =>
        Directory.GetFiles(path, searchPattern, option);
}
