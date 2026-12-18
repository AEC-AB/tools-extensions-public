using dRofusClient.Occurrences;

namespace dRofusDeleteUnusedOccurrences.Tests;

public class dRofusOccurenceValidatorTests
{
    const string StatusField = "status_field";
    const string DeletedStatus = "F6";
    const string WaitStatus = "F2";
    static readonly List<string> _lockedStatuses = ["F3", "F4", "F5"];

    internal static dRofusOccurence CreateItem(int id, string status)
    {
        return new dRofusOccurence
        {
            Id = id,
            AdditionalProperties = { { StatusField, status } }
        };
    }

    internal static dRofusDeleteUnusedOccurrencesResult Validate(ICollection<int> elementIds, List<dRofusOccurence> items)
    {
        var validator = new dRofusOccurenceValidator();
        var result = validator.Validate(elementIds, items, StatusField, DeletedStatus, WaitStatus, _lockedStatuses);
        return result;
    }

    [Fact]
    internal void GetItemsToDelete()
    {
        List<int> elementIds = [];
        var items = new List<dRofusOccurence>
        {
            CreateItem(2, null!),
            CreateItem(3, "F1"),
            CreateItem(5, ""),
            CreateItem(6, "test"),
        };

        var result = Validate(elementIds, items);

        var toDelete = result.Items
            .Where(i => i.ActionToTake == OccurrenceAction.DeleteMissingStatus || i.ActionToTake == OccurrenceAction.DeleteStatus)
            .ToList();

        Assert.Equal(4, toDelete.Count);
        Assert.Contains(toDelete, i => i.dRofusOccurenceId == 2 && i.ActionToTake == OccurrenceAction.DeleteMissingStatus);
        Assert.Contains(toDelete, i => i.dRofusOccurenceId == 5 && i.ActionToTake == OccurrenceAction.DeleteMissingStatus);
        Assert.Contains(toDelete, i => i.dRofusOccurenceId == 3 && i.ActionToTake == OccurrenceAction.DeleteStatus);
        Assert.Contains(toDelete, i => i.dRofusOccurenceId == 6 && i.ActionToTake == OccurrenceAction.DeleteStatus);
    }

    [Fact]
    internal void GetItemsToArchive()
    {
        List<int> elementIds = [];
        var items = new List<dRofusOccurence>
        {
            CreateItem(2, "F3"),
            CreateItem(3, "F4"),
            CreateItem(5, "F5"),
        };

        var result = Validate(elementIds, items);

        var toArchive = result.Items
            .Where(i => i.ActionToTake == OccurrenceAction.Archive)
            .ToList();

        Assert.Equal(3, toArchive.Count);
        Assert.Contains(toArchive, i => i.dRofusOccurenceId == 2);
        Assert.Contains(toArchive, i => i.dRofusOccurenceId == 3);
        Assert.Contains(toArchive, i => i.dRofusOccurenceId == 5);
    }

    [Fact]
    internal void SkippedItems()
    {
        List<int> elementIds = [1, 2, 3, 4, 5, 6, 7, 8];
        var items = new List<dRofusOccurence>
        {
            CreateItem(1, null!),
            CreateItem(2, "F1"),
            CreateItem(3, "F2"),
            CreateItem(4, "F3"),
            CreateItem(5, "F4"),
            CreateItem(6, "F5"),
            CreateItem(7, "F6"),
            CreateItem(8, ""),
        };

        var result = Validate(elementIds, items);

        Assert.Empty(result.Items);
    }

    [Fact]
    internal void MissingStatusItems()
    {
        List<int> elementIds = [];
        var items = new List<dRofusOccurence>
        {
            CreateItem(2, null!),
        };

        var result = Validate(elementIds, items);

        var missing = result.Items.Where(i => i.ActionToTake == OccurrenceAction.DeleteMissingStatus).ToList();
        Assert.Single(missing);
        Assert.Equal(2, missing[0].dRofusOccurenceId);
    }

    [Fact]
    internal void WaitStatusItems()
    {
        List<int> elementIds = [];
        var items = new List<dRofusOccurence>
        {
            CreateItem(2, "F2"),
        };

        var result = Validate(elementIds, items);

        var wait = result.Items.Where(i => i.ActionToTake == OccurrenceAction.WaitStatus).ToList();
        Assert.Single(wait);
        Assert.Equal(2, wait[0].dRofusOccurenceId);
    }

    [Fact]
    internal void SkippedArchivedItems()
    {
        List<int> elementIds = [];
        var items = new List<dRofusOccurence>
        {
            CreateItem(2, "F6"),
        };

        var result = Validate(elementIds, items);

        var skippedArchived = result.Items.Where(i => i.ActionToTake == OccurrenceAction.SkippedArchived).ToList();
        Assert.Single(skippedArchived);
        Assert.Equal(2, skippedArchived[0].dRofusOccurenceId);
    }

    [Fact]
    internal void ArchiveStatusItems()
    {
        List<int> elementIds = [];
        var items = new List<dRofusOccurence>
        {
            CreateItem(2, "F3"),
            CreateItem(3, "F4"),
            CreateItem(4, "F5"),
        };

        var result = Validate(elementIds, items);

        var archive = result.Items.Where(i => i.ActionToTake == OccurrenceAction.Archive).ToList();
        Assert.Equal(3, archive.Count);
        Assert.Contains(archive, i => i.dRofusOccurenceId == 2);
        Assert.Contains(archive, i => i.dRofusOccurenceId == 3);
        Assert.Contains(archive, i => i.dRofusOccurenceId == 4);
    }
}