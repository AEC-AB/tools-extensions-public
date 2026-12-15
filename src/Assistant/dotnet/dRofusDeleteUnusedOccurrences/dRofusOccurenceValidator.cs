using dRofusClient.Occurrences;
using System.Linq;

namespace dRofusDeleteUnusedOccurrences;

public class dRofusOccurenceValidator
{
    public dRofusDeleteUnusedOccurrencesResult Validate(
        ICollection<int> elementIds,
        List<dRofusOccurence> items,
        string statusField,
        string archiveStatus,
        string waitStatus,
        ICollection<string> lockedStatuses)
    {
        var result = new dRofusDeleteUnusedOccurrencesResult();
        var elementIdsSet = elementIds.ToHashSet();

        var actionItems = new List<OccurrenceActionItem>();
        int skippedCount = 0;

        foreach (var item in items)
        {
            if (item.Id is not { } id)
                throw new ArgumentNullException(nameof(item.Id));

            var statusValue = item.GetPropertyAsString(statusField);

            if (elementIdsSet.Contains(id))
            {
                // Just increment the counter instead of adding to Items list
                skippedCount++;
                continue;
            }

            if (statusValue is null || string.IsNullOrWhiteSpace(statusValue))
            {
                actionItems.Add(new OccurrenceActionItem(id, statusValue, OccurrenceAction.DeleteMissingStatus));
            }
            else if (statusValue == archiveStatus)
            {
                actionItems.Add(new OccurrenceActionItem(id, statusValue, OccurrenceAction.SkippedArchived));
            }
            else if (statusValue == waitStatus)
            {
                actionItems.Add(new OccurrenceActionItem(id, statusValue, OccurrenceAction.WaitStatus));
            }
            else if (lockedStatuses.Contains(statusValue))
            {
                actionItems.Add(new OccurrenceActionItem(id, statusValue, OccurrenceAction.Archive));
            }
            else
            {
                actionItems.Add(new OccurrenceActionItem(id, statusValue, OccurrenceAction.DeleteStatus));
            }
        }

        result = result with { Items = actionItems, SkippedItemsCount = skippedCount };
        return result;
    }
}