using CW.Assistant.Extensions.Contracts;

namespace dRofusDeleteUnusedOccurrences.Tests;

/// <summary>
/// The CSV report path is always shown in the result text, including when saving fails.
/// </summary>
public sealed class dRofusDeleteUnusedOccurrencesReportTests : IDisposable
{
    readonly string _tempDir = Path.Combine(Path.GetTempPath(), "dRofusReportTests_" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    static dRofusDeleteUnusedOccurrencesResult CreateResult()
    {
        var result = new dRofusDeleteUnusedOccurrencesResult
        {
            Items = { new OccurrenceActionItem(1, "UNLOCKED", OccurrenceAction.DeleteStatus) }
        };
        return result.Complete(ActionType.Run);
    }

    [Fact]
    public void Saved_report_path_is_in_result_text()
    {
        // Folder does not exist yet; it should be created
        var path = Path.Combine(_tempDir, "sub", "report.csv");
        var result = CreateResult();

        Assert.True(result.SaveToCsv(path));
        result.Complete(ActionType.Run);

        Assert.True(File.Exists(path));
        Assert.Equal(ExecutionResult.Succeeded, result.Result);
        Assert.Contains($"Report saved to: {Path.GetFullPath(path)}", result.AsText());
    }

    [Fact]
    public void Failed_save_reports_path_and_error_and_is_partially_succeeded()
    {
        Directory.CreateDirectory(_tempDir);
        var path = Path.Combine(_tempDir, "locked.csv");
        var result = CreateResult();

        // Hold the file open exclusively, like when the CSV is open in Excel
        using (new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
        {
            Assert.False(result.SaveToCsv(path));
        }
        result.Complete(ActionType.Run);

        Assert.Equal(ExecutionResult.PartiallySucceeded, result.Result);
        Assert.NotNull(result.ReportError);
        Assert.Contains($"Failed to save report to: {Path.GetFullPath(path)}", result.AsText());
    }

    [Fact]
    public void No_report_path_means_no_report_line()
    {
        var text = CreateResult().AsText();

        Assert.DoesNotContain("Report saved to", text);
        Assert.DoesNotContain("Failed to save report", text);
    }
}
