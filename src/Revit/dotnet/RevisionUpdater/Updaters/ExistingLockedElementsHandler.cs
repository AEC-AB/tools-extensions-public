using RevisionUpdater.Handlers;
using RevisionUpdater.Updates;

namespace RevisionUpdater.Updaters;

/// <summary>
/// Starts monitoring elements that already have a locked status.
/// Monitoring needs a stored baseline and a lock date on the element. Normally the
/// <see cref="LockStatusUpdater"/> adds those when the status parameter changes, so elements that
/// were locked before the updater ran (or in a model where it never ran) were not monitored until
/// someone set the status again.
/// It runs when the updater is registered, after Synchronize with Central and Reload Latest (which
/// can bring in elements other people locked, or release elements that were owned by others), and
/// from the <see cref="MonitorUpdater"/> for a locked element that changes before it has a baseline.
/// </summary>
public class ExistingLockedElementsHandler(
    ILog log,
    RevisionUpdaterContext context,
    SyncState syncState,
    RevisionUpdaterUpdatesManager updatesManager,
    RevisionUpdaterUpdateCreator updateCreator
    )
{
    private readonly ILog _log = log;
    private readonly RevisionUpdaterContext _context = context;
    private readonly SyncState _syncState = syncState;
    private readonly RevisionUpdaterUpdatesManager _updatesManager = updatesManager;
    private readonly RevisionUpdaterUpdateCreator _updateCreator = updateCreator;

    /// <summary>
    /// Adds a baseline to every locked element in the document that has none.
    /// Opens its own transaction when the document is not already modifiable.
    /// </summary>
    public void LockExistingElements(string source = "register")
    {
        var document = _context.Document;

        if (document.IsReadOnly || document.IsLinked || document.IsFamilyDocument)
        {
            _log.Trace($"ExistingLockedElements skipped. source={source}, readOnly={document.IsReadOnly}, linked={document.IsLinked}, family={document.IsFamilyDocument}");
            return;
        }

        var candidates = GetElementsWithoutBaseline(document, out var skipped);

        if (candidates.Count == 0)
        {
            _log.Trace($"ExistingLockedElements found nothing to lock. source={source}, skippedNotEditable={skipped}");
            return;
        }

        // The updaters are registered when this runs after a sync or reload, and pinning an
        // element counts as a geometry change. Keep them from reacting to these edits.
        var disableExecution = _syncState.DisableExecution;
        _syncState.DisableExecution = true;

        try
        {
            if (document.IsModifiable)
            {
                var lockedInPlace = Lock(candidates, StartedMonitoringComment);
                _log.Trace($"ExistingLockedElements complete. source={source}, locked={lockedInPlace}, candidates={candidates.Count}, skippedNotEditable={skipped}, transaction=<existing>");
                return;
            }

            using var transaction = new Transaction(document, "Revision Updater: start monitoring locked elements");
            var failureOptions = transaction.GetFailureHandlingOptions();
            failureOptions.SetFailuresPreprocessor(new DismissWarningsPreprocessor());
            transaction.SetFailureHandlingOptions(failureOptions);

            transaction.Start();
            var locked = Lock(candidates, StartedMonitoringComment);
            var status = transaction.Commit();

            _log.Trace($"ExistingLockedElements complete. source={source}, locked={locked}, candidates={candidates.Count}, skippedNotEditable={skipped}, transaction={status}");
        }
        finally
        {
            _syncState.DisableExecution = disableExecution;
        }
    }

    /// <summary>
    /// Adds a baseline to the given locked elements that have none, inside the running transaction.
    /// Used by the monitor when such an element changes: the state before the change is unknown,
    /// so the baseline is the state after it and later changes are compared with that.
    /// </summary>
    /// <returns>The ids of the elements that got a baseline.</returns>
    public HashSet<ElementId> LockChangedElements(Document document, IEnumerable<ElementId> elementIds)
    {
        var candidates = new List<Element>();

        foreach (var elementId in elementIds)
        {
            var element = document.GetElement(elementId);

            if (element is null || _updatesManager.Get(element) is not null)
                continue;

            candidates.Add(element);
        }

        if (candidates.Count == 0)
            return [];

        var locked = new HashSet<ElementId>();
        Lock(candidates, ChangedBeforeMonitoringComment, locked);

        _log.Trace($"ExistingLockedElements locked changed elements without a baseline. locked={locked.Count}, candidates={candidates.Count}, ids=[{string.Join(",", locked.Select(id => id.ToLong()))}]");

        return locked;
    }

    private static string StartedMonitoringComment(string? statusValue) =>
        $"Element was {statusValue} when the revision updater started monitoring it";

    private static string ChangedBeforeMonitoringComment(string? statusValue) =>
        $"Element was {statusValue} without an earlier revision. Monitoring started after a change, so that change is not compared";

    private List<Element> GetElementsWithoutBaseline(Document document, out int skippedNotEditable)
    {
        var args = _context.RegisterRevisionUpdaterArgs;
        var result = new List<Element>();
        skippedNotEditable = 0;

        using var collector = new FilteredElementCollector(document)
            .WhereElementIsNotElementType()
            .WherePasses(args.ElementFilter);

        foreach (var element in collector)
        {
            // An element only counts as monitored when it holds its own history. A copy carries the
            // history of the element it was copied from, which Get ignores because the owner differs.
            if (_updatesManager.Get(element) is not null)
                continue;

            if (!IsEditable(document, element.Id))
            {
                skippedNotEditable++;
                continue;
            }

            result.Add(element);
        }

        return result;
    }

    private static bool IsEditable(Document document, ElementId elementId)
    {
        if (!document.IsWorkshared)
            return true;

        if (WorksharingUtils.GetCheckoutStatus(document, elementId) == CheckoutStatus.OwnedByOtherUser)
            return false;

        var updatesStatus = WorksharingUtils.GetModelUpdatesStatus(document, elementId);

        return updatesStatus is not ModelUpdatesStatus.UpdatedInCentral and not ModelUpdatesStatus.DeletedInCentral;
    }

    private int Lock(List<Element> elements, Func<string?, string> comment, ISet<ElementId>? locked = null)
    {
        var args = _context.RegisterRevisionUpdaterArgs;
        var dateStamp = DateTime.Now.ToString("yyyy-MM-dd");
        var count = 0;

        foreach (var element in elements)
        {
            try
            {
                var statusValue = args.GetStatusValue(element);

                var updateArgs = new RevisionUpdaterUpdateArgs(args, statusValue)
                {
                    Comments = comment(statusValue)
                };

                _updateCreator.CreateUpdate(element, updateArgs);

                var isPartOfGroup = element.GroupId != ElementId.InvalidElementId;

                SetDateIfNotSet(element, args.DateParameterDefinition, dateStamp, isPartOfGroup);

                if (updateArgs.IsRequired && args.Pin && !element.Pinned && !isPartOfGroup)
                    element.Pinned = true;

                locked?.Add(element.Id);
                count++;
            }
            catch (Exception e)
            {
                _log.Error(e, $"ExistingLockedElements failed to lock element {element.Id}");
            }
        }

        return count;
    }

    private static void SetDateIfNotSet(Element element, InternalDefinition definition, string dateStamp, bool isPartOfGroup)
    {
        if (isPartOfGroup && !definition.VariesAcrossGroups)
            return;

        using var parameter = element.get_Parameter(definition);

        if (parameter is null || parameter.IsReadOnly)
            return;

        if (!string.IsNullOrEmpty(parameter.AsString()))
            return;

        parameter.Set(dateStamp);
    }

    private sealed class DismissWarningsPreprocessor : IFailuresPreprocessor
    {
        public FailureProcessingResult PreprocessFailures(FailuresAccessor failuresAccessor)
        {
            foreach (var failure in failuresAccessor.GetFailureMessages())
            {
                if (failure.GetSeverity() == FailureSeverity.Warning)
                    failuresAccessor.DeleteWarning(failure);
            }

            return FailureProcessingResult.Continue;
        }
    }
}
