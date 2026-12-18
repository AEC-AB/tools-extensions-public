using CW.Assistant.Extensions.Contracts;

namespace dRofusDeleteUnusedOccurrences.Tests;

public class dRofusDeleteUnusedOccurrencesResultTests
{

    [Fact]
    internal void ReportFail()
    {
        var result = new dRofusDeleteUnusedOccurrencesResult();
        Assert.True(result.Result == ExecutionResult.Failed);
    }

    [Fact]
    internal void ReportSucceeded()
    {
        var result = new dRofusDeleteUnusedOccurrencesResult();
        result.Succeeded(ActionType.DryRun);
        Assert.True(result.Result == ExecutionResult.Succeeded);
    }

    [Fact]
    internal void AsText()
    {
        var items = new List<OccurrenceActionItem>
        {
            // No more Skipped items in the list
            new(2, "wait", OccurrenceAction.WaitStatus),
            new(3, "archived", OccurrenceAction.SkippedArchived),
            new(4, "locked", OccurrenceAction.Archive),
            new(5, null, OccurrenceAction.DeleteMissingStatus),
            new(6, "unlocked", OccurrenceAction.DeleteStatus)
        };
        var result = new dRofusDeleteUnusedOccurrencesResult
        {
            Items = items,
            SkippedItemsCount = 3 // Set the count of skipped items
        };
        result.Succeeded(ActionType.DryRun);
        var message = result.AsText();

        Assert.Contains("to be deleted because they have no status: 1", message);
        Assert.Contains("to be deleted because they have status that is not locked: 1", message);
        Assert.Contains("to be archived: 1", message);
        Assert.Contains("to be skipped because they have wait status: 1", message);
        Assert.Contains("to be skipped because they have archive status: 1", message);
        Assert.Contains("to be skipped because they exist in model: 3", message); // Check new property output
        Assert.Contains("Processing of 8 items", message); // Total should include SkippedItemsCount
    }
}