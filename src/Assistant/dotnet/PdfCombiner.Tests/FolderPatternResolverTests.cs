using System.Linq;

namespace PdfCombiner.Tests;

public class FolderPatternResolverTests
{
    private readonly InMemoryFileSystem _fileSystem;
    private readonly FolderPatternResolver _resolver;

    public FolderPatternResolverTests()
    {
        _fileSystem = new InMemoryFileSystem();
        _fileSystem.AddDirectory(@"C:\Docs");
        _resolver = new FolderPatternResolver(_fileSystem);
    }

    [Fact]
    public void Parse_ShouldReturnFolder_WhenDirectoryExists()
    {
        var (folder, pattern) = _resolver.Parse(@"C:\Docs");

        Assert.Equal(@"C:\Docs", folder);
        Assert.Equal(string.Empty, pattern);
    }

    [Fact]
    public void Parse_ShouldUseCurrentDirectory_WhenPatternOmitsDirectory()
    {
        _fileSystem.CurrentDirectory = @"D:\Work";

        var (folder, pattern) = _resolver.Parse("*.pdf");

        Assert.Equal(@"D:\Work", folder);
        Assert.Equal("*.pdf", pattern);
    }

    [Fact]
    public void GetPdfFiles_ShouldDefaultToAllPdfAndOrderResults()
    {
        _fileSystem.SetFiles(@"C:\Docs", "*.pdf", @"C:\Docs\z.pdf", @"C:\Docs\a.pdf");

        var files = _resolver.GetPdfFiles(@"C:\Docs", string.Empty);

        Assert.Equal(new[] { @"C:\Docs\a.pdf", @"C:\Docs\z.pdf" }, files);
        Assert.Equal("*.pdf", _fileSystem.FileSearches.Last().pattern);
    }

    [Fact]
    public void GetPdfFiles_ShouldAppendPdfWildcardWhenPlainNameProvided()
    {
        _fileSystem.SetFiles(@"C:\Docs", "report*.pdf", @"C:\Docs\report-final.pdf");

        var files = _resolver.GetPdfFiles(@"C:\Docs", "report");

        Assert.Single(files, @"C:\Docs\report-final.pdf");
        Assert.Equal("report*.pdf", _fileSystem.FileSearches.Last().pattern);
    }

    [Fact]
    public void GetPdfFiles_ShouldPlaceBaseFileBeforeNumberedVariants()
    {
        _fileSystem.AddDirectory(@"C:\Temp");
        _fileSystem.SetFiles(
            @"C:\Temp",
            "Schema*.pdf",
            @"C:\Temp\Schema-1.pdf",
            @"C:\Temp\Schema-2.pdf",
            @"C:\Temp\Schema-3.pdf",
            @"C:\Temp\Schema.pdf");

        var files = _resolver.GetPdfFiles(@"C:\Temp", "Schema*.pdf");

        Assert.Equal(
            new[]
            {
                @"C:\Temp\Schema.pdf",
                @"C:\Temp\Schema-1.pdf",
                @"C:\Temp\Schema-2.pdf",
                @"C:\Temp\Schema-3.pdf"
            },
            files);
    }

    [Fact]
    public void GetPdfFiles_ShouldUseNaturalNumericOrdering()
    {
        _fileSystem.AddDirectory(@"C:\Temp");
        _fileSystem.SetFiles(
            @"C:\Temp",
            "Schema*.pdf",
            @"C:\Temp\Schema-10.pdf",
            @"C:\Temp\Schema-11.pdf",
            @"C:\Temp\Schema-08.pdf",
            @"C:\Temp\Schema-09.pdf");

        var files = _resolver.GetPdfFiles(@"C:\Temp", "Schema*.pdf");

        Assert.Equal(
            new[]
            {
                @"C:\Temp\Schema-08.pdf",
                @"C:\Temp\Schema-09.pdf",
                @"C:\Temp\Schema-10.pdf",
                @"C:\Temp\Schema-11.pdf"
            },
            files);
    }

    [Fact]
    public void GetPdfFiles_ShouldTreatDecimalSectionBaseBeforeVariants()
    {
        _fileSystem.AddDirectory(@"C:\Temp");
        _fileSystem.SetFiles(
            @"C:\Temp",
            "Vedlegg*.pdf",
            @"C:\Temp\Vedlegg til Del II D.3-01.pdf",
            @"C:\Temp\Vedlegg til Del II D.3-02.pdf",
            @"C:\Temp\Vedlegg til Del II D.3.pdf");

        var files = _resolver.GetPdfFiles(@"C:\Temp", "Vedlegg*.pdf");

        Assert.Equal(
            new[]
            {
                @"C:\Temp\Vedlegg til Del II D.3.pdf",
                @"C:\Temp\Vedlegg til Del II D.3-01.pdf",
                @"C:\Temp\Vedlegg til Del II D.3-02.pdf"
            },
            files);
    }

        [Fact]
    public void GetPdfFiles_ShouldHandleComplexPatterns()
    {
        _fileSystem.AddDirectory(@"C:\Temp");
        _fileSystem.SetFiles(
            @"C:\Temp",
            "1234-X-01-E-433-60-001*.pdf",
            @"C:\Temp\1234-X-01-E-433-60-001-02.pdf",
            @"C:\Temp\1234-X-01-E-433-60-001.pdf",
            @"C:\Temp\1234-X-01-E-433-60-001-01.pdf");

        var files = _resolver.GetPdfFiles(@"C:\Temp", "1234-X-01-E-433-60-001*.pdf");

        Assert.Equal(
            new[]
            {
                @"C:\Temp\1234-X-01-E-433-60-001.pdf",
                @"C:\Temp\1234-X-01-E-433-60-001-01.pdf",
                @"C:\Temp\1234-X-01-E-433-60-001-02.pdf",
            },
            files);
    }
}
