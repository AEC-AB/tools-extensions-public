using System.IO;

namespace PdfCombiner;

public interface IFileSystem
{
    bool DirectoryExists(string path);
    string GetCurrentDirectory();
    string[] GetFiles(string path, string searchPattern, SearchOption option);
}
