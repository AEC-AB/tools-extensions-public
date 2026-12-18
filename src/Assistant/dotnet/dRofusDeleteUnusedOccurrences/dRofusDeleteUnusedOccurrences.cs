using System.Net.Http;
using dRofusClient;
using dRofusClient.Occurrences;
using dRofusDeleteUnusedOccurrences.Collectors;
using dRofusDeleteUnusedOccurrences.Exceptions;

namespace dRofusDeleteUnusedOccurrences;

public class dRofusDeleteUnusedOccurrences(IdRofusClient client, string statusField)
{
    readonly IdRofusClient _client = client;
    readonly string _statusField = statusField;

    public virtual async Task<dRofusDeleteUnusedOccurrencesResult> DeleteUnusedOccurrences(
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
        var occurenceCollector = new dRofusOccurenceCollector(_client);
        var collectorArgs = new dRofusOccurenceCollectorArgs(modelName, statusField, modelNameField);
        var items = await occurenceCollector.Collect(collectorArgs, cancellationToken);

        var validator = new dRofusOccurenceValidator();
        var result = validator.Validate(elementIds, items, statusField, archiveStatus, waitStatus, lockedStatuses);

        if (actionType == ActionType.Run)
        {
            try
            {
                // Use new Items list to get items to archive
                var itemsToMark = result.Items
                    .Where(i => i.ActionToTake == OccurrenceAction.Archive)
                    .Select(i => i.dRofusOccurenceId)
                    .ToList();
                var failed = await MarkItemsForArchival(itemsToMark, archiveStatus, cancellationToken);
                result.FailedItems.AddRange(failed);
            }
            catch (HttpRequestException e)
            {
                if (e.Message.Contains("404"))
                    throw new FailedException("Failed to archive some items, some item was not found.");
                throw new FailedException($"Failed to archive items, status code returned from dRofus: {e.StatusCode} - {e.Message}");
            }

            try
            {
                // Use new Items list to get items to delete
                var itemsToDelete = result.Items
                    .Where(i => i.ActionToTake == OccurrenceAction.DeleteMissingStatus || i.ActionToTake == OccurrenceAction.DeleteStatus)
                    .Select(i => i.dRofusOccurenceId)
                    .ToList();
                var failed = await MarkItemsForDeletion(itemsToDelete, cancellationToken);

                if (string.IsNullOrWhiteSpace(failedDeleteStatus) == false)
                    failed = await MarkFailedDeletions(failed, failedDeleteStatus, cancellationToken);

                result.FailedItems.AddRange(failed);
            }
            catch (HttpRequestException e)
            {
                if (e.Message.Contains("404"))
                    throw new FailedException("Failed to delete some items, some item was not found.");
                throw new FailedException($"Failed to delete items, status code returned from dRofus: {e.StatusCode} - {e.Message}");
            }
        }

        result.Complete(actionType);
        return result;
    }

    /// <summary>
    /// Sets the archive status on each item. Items dRofus refuses with 403 Forbidden are
    /// skipped and returned; any other HTTP error aborts the run.
    /// </summary>
    public async Task<List<FailedOccurrenceItem>> MarkItemsForArchival(List<int> idsToMark, string archiveStatus, CancellationToken cancellationToken)
    {
        var failed = new List<FailedOccurrenceItem>();
        foreach (var id in idsToMark)
        {
            var occurrence = new dRofusOccurence
            {
                Id = id,
                AdditionalProperties = { { _statusField, archiveStatus } }
            };

            try
            {
                await _client.UpdateOccurrenceAsync(occurrence, cancellationToken);
            }
            catch (HttpRequestException e) when (IsForbidden(e))
            {
                failed.Add(new FailedOccurrenceItem(id, "Archive", "Forbidden (403)"));
            }
        }
        return failed;
    }

    /// <summary>
    /// Deletes each item. Items dRofus refuses with 403 Forbidden are skipped and returned;
    /// any other HTTP error aborts the run.
    /// </summary>
    public async Task<List<FailedOccurrenceItem>> MarkItemsForDeletion(List<int> idsToDelete, CancellationToken cancellationToken)
    {
        var failed = new List<FailedOccurrenceItem>();
        foreach (var id in idsToDelete)
        {
            try
            {
                await _client.DeleteOccurrenceAsync(id, cancellationToken);
            }
            catch (HttpRequestException e) when (IsForbidden(e))
            {
                failed.Add(new FailedOccurrenceItem(id, "Delete", "Forbidden (403)"));
            }
        }
        return failed;
    }

    /// <summary>
    /// Sets <paramref name="status"/> on items that could not be deleted, so they can be found in dRofus.
    /// Returns the items with the outcome recorded; a failure to set the status is recorded, not thrown.
    /// </summary>
    public async Task<List<FailedOccurrenceItem>> MarkFailedDeletions(List<FailedOccurrenceItem> failedDeletions, string status, CancellationToken cancellationToken)
    {
        var marked = new List<FailedOccurrenceItem>();
        foreach (var item in failedDeletions)
        {
            var occurrence = new dRofusOccurence
            {
                Id = item.dRofusOccurenceId,
                AdditionalProperties = { { _statusField, status } }
            };

            try
            {
                await _client.UpdateOccurrenceAsync(occurrence, cancellationToken);
                marked.Add(item with { StatusSet = status });
            }
            catch (HttpRequestException e)
            {
                var reason = IsForbidden(e) ? "Forbidden (403)" : $"{e.StatusCode} - {e.Message}";
                marked.Add(item with { StatusError = $"could not set status {status}: {reason}" });
            }
        }
        return marked;
    }

    static bool IsForbidden(HttpRequestException e) =>
        e.StatusCode == System.Net.HttpStatusCode.Forbidden || e.Message.Contains("403");
}