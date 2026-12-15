using dRofusClient;
using dRofusClient.Occurrences;
using dRofusDeleteUnusedOccurrences.Collectors;

namespace dRofusDeleteUnusedOccurrences.Tests;

/// <summary>
/// Test implementation of dRofusDeleteUnusedOccurrences that bypasses the normal occurrence collection
/// and uses a predefined list of occurrences for testing purposes.
/// </summary>
public class TestdRofusDeleteUnusedOccurrences : dRofusDeleteUnusedOccurrences
{
    private readonly List<dRofusOccurence> _testOccurrences;

    public TestdRofusDeleteUnusedOccurrences(IdRofusClient client, string statusField, List<dRofusOccurence> testOccurrences)
        : base(client, statusField)
    {
        _testOccurrences = testOccurrences;
    }

    public override async Task<dRofusDeleteUnusedOccurrencesResult> DeleteUnusedOccurrences(
        string modelName,
        ICollection<int> elementIds,
        string statusField,
        string modelNameField,
        string archiveStatus,
        string waitStatus,
        ICollection<string> lockedStatuses,
        ActionType actionType,
        CancellationToken cancellationToken,
        string? failedDeleteStatus = null)
    {
        // Use the predefined test occurrences instead of collecting them
        var validator = new dRofusOccurenceValidator();
        var result = validator.Validate(elementIds, _testOccurrences, statusField, archiveStatus, waitStatus, lockedStatuses);

        if (actionType == ActionType.Run)
        {
            // Simulate the actual actions that would be taken in a real run
            var itemsToMark = result.Items
                .Where(i => i.ActionToTake == OccurrenceAction.Archive)
                .Select(i => i.dRofusOccurenceId)
                .ToList();

            var itemsToDelete = result.Items
                .Where(i => i.ActionToTake == OccurrenceAction.DeleteMissingStatus || i.ActionToTake == OccurrenceAction.DeleteStatus)
                .Select(i => i.dRofusOccurenceId)
                .ToList();

            // These method calls would normally make real API calls, but since we're using a mock client, they won't
            result.FailedItems.AddRange(await MarkItemsForArchival(itemsToMark, archiveStatus, cancellationToken));
            result.FailedItems.AddRange(await MarkItemsForDeletion(itemsToDelete, cancellationToken));
        }

        result.Complete(actionType);
        return result;
    }
}