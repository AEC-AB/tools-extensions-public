using System.Text;
using System.Linq;
using System.IO;

namespace dRofusDeleteUnusedOccurrences;

public enum OccurrenceAction
{
    SkippedArchived,
    WaitStatus,
    Archive,
    DeleteMissingStatus,
    DeleteStatus
}

public record OccurrenceActionItem(
    int dRofusOccurenceId,
    string? StatusValue,
    OccurrenceAction ActionToTake
);

/// <summary>
/// An occurrence that dRofus refused to archive or delete (e.g. 403 Forbidden).
/// </summary>
public record FailedOccurrenceItem(
    int dRofusOccurenceId,
    string Operation,
    string Reason
)
{
    /// <summary>The status set on the item after it failed, if any (see FailedDeleteStatus).</summary>
    public string? StatusSet { get; init; }

    /// <summary>Why the failed-delete status could not be set, if it was attempted and failed.</summary>
    public string? StatusError { get; init; }

    public string Describe() =>
        $"{Operation} failed - {Reason}" +
        (StatusSet is not null ? $"; status set to {StatusSet}" : "") +
        (StatusError is not null ? $"; {StatusError}" : "");
}

public record dRofusDeleteUnusedOccurrencesResult() : IExtensionResult
{
    public ActionType Action { get; set; }
    public ExecutionResult Result { get; set; } = ExecutionResult.Failed;

    public string? ReportPath { get; set; }

    /// <summary>
    /// Set when the CSV report could not be written to <see cref="ReportPath"/>.
    /// </summary>
    public string? ReportError { get; set; }

    /// <summary>
    /// List of all processed items with their action
    /// </summary>
    public List<OccurrenceActionItem> Items { get; init; } = [];

    /// <summary>
    /// Total count of items skipped because they exist in model
    /// </summary>
    public int SkippedItemsCount { get; set; }

    /// <summary>
    /// Items dRofus refused to archive or delete. They are skipped and the run is reported as partially succeeded.
    /// </summary>
    public List<FailedOccurrenceItem> FailedItems { get; init; } = [];

    public dRofusDeleteUnusedOccurrencesResult Succeeded(ActionType actionType)
    {
        Action = actionType;
        Result = ExecutionResult.Succeeded;
        return this;
    }

    /// <summary>
    /// Marks the run as Succeeded, or PartiallySucceeded when some items failed or the report could not be saved.
    /// </summary>
    public dRofusDeleteUnusedOccurrencesResult Complete(ActionType actionType)
    {
        Action = actionType;
        Result = FailedItems.Count > 0 || ReportError is not null
            ? ExecutionResult.PartiallySucceeded
            : ExecutionResult.Succeeded;
        return this;
    }

    public string? AsText()
    {
        if (Result == ExecutionResult.Failed)
            return "Failed to delete unused occurrences";

        var totalNumberOfItems = Items.Count + SkippedItemsCount;
        var stringBuilder = new StringBuilder();
        var status = Result == ExecutionResult.Succeeded ? "Succeeded" : "Partially succeeded";

        if (Action == ActionType.DryRun)
            stringBuilder.AppendLine("THIS IS JUST A CHECK AND WILL NOT DELETE OR ARCHIVE ITEMS");

        stringBuilder.AppendLine($"Processing of {totalNumberOfItems} items {status}!");

        if (string.IsNullOrEmpty(ReportPath) == false)
        {
            stringBuilder.AppendLine(ReportError is null
                ? $"Report saved to: {ReportPath}"
                : $"Failed to save report to: {ReportPath} - {ReportError}");
        }

        stringBuilder.AppendLine();

        // Report skipped items count without adding them to the Items list
        var actionText = Action == ActionType.DryRun ? "to be skipped" : "skipped";
        stringBuilder.AppendLine($"Number of items {actionText} because they exist in model: {SkippedItemsCount}");

        WriteActionDetails(stringBuilder, OccurrenceAction.SkippedArchived, "because they have archive status", "skipped");
        WriteActionDetails(stringBuilder, OccurrenceAction.WaitStatus, "because they have wait status", "skipped");
        WriteActionDetails(stringBuilder, OccurrenceAction.Archive, "to be archived", "archived");
        WriteActionDetails(stringBuilder, OccurrenceAction.DeleteMissingStatus, "to be deleted because they have no status", "deleted");
        WriteActionDetails(stringBuilder, OccurrenceAction.DeleteStatus, "to be deleted because they have status that is not locked", "deleted");

        if (FailedItems.Count > 0)
        {
            stringBuilder.AppendLine();
            stringBuilder.AppendLine($"Number of items that failed and were skipped: {FailedItems.Count}");
            foreach (var failed in FailedItems)
                stringBuilder.AppendLine($"  - {failed.dRofusOccurenceId}: {failed.Describe()}");
        }

        return stringBuilder.ToString().Trim();
    }

    void WriteActionDetails(StringBuilder sb, OccurrenceAction action, string reason, string verb)
    {
        var count = Items.Count(i => i.ActionToTake == action);
        if (count == 0) return;

        var actionText = Action == ActionType.DryRun ? $"to be {verb}" : verb;
        sb.AppendLine($"Number of items {actionText} {reason}: {count}");
    }

    /// <summary>
    /// Exports the results to a CSV string format
    /// </summary>
    /// <returns>A CSV formatted string containing details of all items</returns>
    public string AsCsv()
    {
        if (Result == ExecutionResult.Failed)
            return "Failed to delete unused occurrences";

        var csv = new StringBuilder();

        // Add CSV header
        csv.AppendLine("dRofusOccurenceId,StatusValue,Action,ActionDescription");

        // Map action types to descriptions
        string GetActionDescription(OccurrenceAction action) => action switch
        {
            OccurrenceAction.SkippedArchived => "Has archive status",
            OccurrenceAction.WaitStatus => "Has wait status",
            OccurrenceAction.Archive => "To be archived",
            OccurrenceAction.DeleteMissingStatus => "To be deleted (no status)",
            OccurrenceAction.DeleteStatus => "To be deleted (status not locked)",
            _ => "Unknown"
        };

        // Add all items in the Items collection
        foreach (var item in Items)
        {
            var statusValue = CsvEscape(item.StatusValue ?? "");

            var failed = FailedItems.FirstOrDefault(f => f.dRofusOccurenceId == item.dRofusOccurenceId);
            var description = failed is null
                ? GetActionDescription(item.ActionToTake)
                : CsvEscape($"FAILED: {failed.Operation} - {failed.Reason}" +
                            (failed.StatusSet is not null ? $"; status set to {failed.StatusSet}" : "") +
                            (failed.StatusError is not null ? $"; {failed.StatusError}" : ""));

            csv.AppendLine($"{item.dRofusOccurenceId},{statusValue},{item.ActionToTake},{description}");
        }

        return csv.ToString();
    }

    // Quote a CSV value when it contains a comma or a quote.
    static string CsvEscape(string value) =>
        value.Contains(',') || value.Contains('"') ? $"\"{value.Replace("\"", "\"\"")}\"" : value;

    /// <summary>
    /// Saves the results to a CSV file. The full path is always stored in <see cref="ReportPath"/>
    /// so it shows up in the result text; if writing fails the reason is stored in <see cref="ReportError"/>.
    /// </summary>
    /// <param name="filePath">Path where the CSV file will be saved</param>
    /// <returns>True if the file was successfully saved, false otherwise</returns>
    public bool SaveToCsv(string filePath)
    {
        try
        {
            var fullPath = Path.GetFullPath(filePath);
            ReportPath = fullPath;

            var directory = Path.GetDirectoryName(fullPath);
            if (string.IsNullOrEmpty(directory) == false)
                Directory.CreateDirectory(directory);

            File.WriteAllText(fullPath, AsCsv());
            ReportError = null;
            return true;
        }
        catch (Exception e)
        {
            ReportPath ??= filePath;
            ReportError = e.Message;
            return false;
        }
    }
}