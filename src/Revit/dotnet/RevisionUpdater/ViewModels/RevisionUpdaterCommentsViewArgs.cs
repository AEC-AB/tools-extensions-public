using RevisionUpdater.Updates;

namespace RevisionUpdater.ViewModels;

public record RevisionUpdaterCommentsViewArgs
{
    public required string Message { get; init; }
    public required TimeSpan AutoCloseTimeSpan { get; init; }
    public required List<RevisionUpdaterUpdateComparerResults> ComparePreviews { get; init; }
    public required string? HelpUrl { get; set; }
    public required string Comment { get; init; }

    public RevisionUpdaterCommentsViewModel CreateViewModel()
    {
        return new RevisionUpdaterCommentsViewModel(this);
    }

    public required Action ShowElementsDetails { get; init; }
}
