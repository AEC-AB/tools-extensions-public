
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace PdfCombiner;

public class PdfCombinerCommand : IAssistantExtension<PdfCombinerArgs>
{
    private readonly IFileSystem _fileSystem;
    private readonly FolderPatternResolver _folderPatternResolver;

    public PdfCombinerCommand()
        : this(new SystemFileSystem())
    {
    }

    public PdfCombinerCommand(IFileSystem fileSystem)
    {
        _fileSystem = fileSystem;
        _folderPatternResolver = new FolderPatternResolver(_fileSystem);
    }

    public async Task<IExtensionResult> RunAsync(IAssistantExtensionContext context, PdfCombinerArgs args, CancellationToken cancellationToken)
    {
        await Task.CompletedTask;
        try
        {
            // Validate input
            if (string.IsNullOrWhiteSpace(args.FolderPattern))
            {
                return Result.Text.Failed("Folder or file pattern is required.");
            }

            // Parse folder pattern to separate folder and pattern
            var (folderPath, filePattern) = _folderPatternResolver.Parse(args.FolderPattern);

            if (!_fileSystem.DirectoryExists(folderPath))
            {
                return Result.Text.Failed($"Folder does not exist: {folderPath}");
            }

            // Get PDF files based on pattern
            var pdfFiles = _folderPatternResolver.GetPdfFiles(folderPath, filePattern);

            if (pdfFiles.Length == 0)
            {
                var patternMessage = string.IsNullOrWhiteSpace(filePattern)
                    ? "No PDF files found in the specified folder."
                    : $"No PDF files matching pattern '{filePattern}' found in the specified folder.";
                return Result.Text.Failed(patternMessage);
            }

            // Validate output file path
            if (string.IsNullOrWhiteSpace(args.OutputFilePath))
            {
                return Result.Text.Failed("Output file path is required.");
            }

            var outputPath = args.OutputFilePath;
            if (!outputPath.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                outputPath += ".pdf";
            }

            // Ensure output directory exists
            var outputDirectory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(outputDirectory) && !Directory.Exists(outputDirectory))
            {
                try
                {
                    Directory.CreateDirectory(outputDirectory);
                }
                catch (Exception ex)
                {
                    return Result.Text.Failed($"Cannot create output directory '{outputDirectory}': {ex.Message}");
                }
            }

            // Merge PDFs
            MergePdfs(pdfFiles, outputPath, cancellationToken);

            var message = $"Successfully merged {pdfFiles.Length} PDF files into '{outputPath}'.";
            return Result.Text.Succeeded(message);
        }
        catch (Exception ex)
        {
            return Result.Text.Failed($"Error merging PDFs: {ex.Message}");
        }
    }

    private static void MergePdfs(string[] inputFiles, string outputFile, CancellationToken cancellationToken)
    {
        using var output = new PdfDocument();

        foreach (var file in inputFiles)
        {
            using var input = PdfReader.Open(file, PdfDocumentOpenMode.Import);

            for (int i = 0; i < input.PageCount; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                output.AddPage(input.Pages[i]);
            }
        }

        output.Save(outputFile);
    }
}
