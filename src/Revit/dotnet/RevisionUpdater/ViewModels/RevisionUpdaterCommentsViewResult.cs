namespace RevisionUpdater.ViewModels;

public record RevisionUpdaterCommentsViewResult
{
    public required string? Comment { get; init; }
    public required bool AutoClosed { get; init; }
    public bool IsSnoozeRequested { get; internal set; }
}
