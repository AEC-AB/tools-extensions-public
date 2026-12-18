using RevisionUpdater.Services;
using RevisionUpdater.Updates;

namespace RevisionUpdater.Updaters;

public class MonitorUpdater(
    SyncState syncState,
    RevisionUpdaterContext context,
    RevisionUpdaterCommentsDialogHandler dialogHandler,
    RevisionUpdaterElementDataStorage revisionUpdaterElementDataStorage,
    ExistingLockedElementsHandler existingLockedElementsHandler
    ) : IUpdater, IDisposable
{
    private readonly SyncState _syncState = syncState;
    private readonly RevisionUpdaterContext _context = context;
    private readonly RevisionUpdaterCommentsDialogHandler _dialogHandler = dialogHandler;
    private readonly RevisionUpdaterElementDataStorage _revisionUpdaterElementDataStorage = revisionUpdaterElementDataStorage;
    private readonly ExistingLockedElementsHandler _existingLockedElementsHandler = existingLockedElementsHandler;

    public void Register()
    {
        var updaterId = GetUpdaterId();
        LogTrace($"MonitorUpdater.Register start. document='{_context.Document.Title}', updaterId='{updaterId}', isRegistered={UpdaterRegistry.IsUpdaterRegistered(updaterId, _context.Document)}");

        var args = _context.RegisterRevisionUpdaterArgs;

        try
        {
            UpdaterRegistry.RegisterUpdater(this, _context.Document, true);
            LogTrace($"MonitorUpdater.Register registered updater. updaterId='{updaterId}', isRegistered={UpdaterRegistry.IsUpdaterRegistered(updaterId, _context.Document)}");
            var hasDataStorageElementFilter = _revisionUpdaterElementDataStorage.GetElementFilter();

            ElementFilter? finalElementFilter;

            var dateIsEmptyFilter = new ElementParameterFilter(ParameterFilterRuleFactory.CreateHasValueParameterRule(args.DateParameterDefinition.Id));
            var dateIsStringEmptyFilter = new ElementParameterFilter(args.DateParameterDefinition.Id.CreateNotEqualsRule(string.Empty));

            var andFilter = new LogicalAndFilter(dateIsEmptyFilter, dateIsStringEmptyFilter);
            var orFilter = new LogicalOrFilter(hasDataStorageElementFilter, andFilter);
            finalElementFilter = new LogicalAndFilter(args.ElementFilter, orFilter);

            UpdaterRegistry.AddTrigger(updaterId, _context.Document, finalElementFilter, Element.GetChangeTypeGeometry());

            var parametersToMonitor = args.RequiredParametersToMonitor.Concat(args.OptionalParametersToMonitor).ToList();

            foreach (var internalDefinition in parametersToMonitor)
                this.AddParameterTrigger(internalDefinition, finalElementFilter, _context.Document);

            LogTrace($"MonitorUpdater.Register complete. parameterTriggers={parametersToMonitor.Count}");
        }
        catch (Exception e)
        {
            LogError(e, $"MonitorUpdater.Register failed. document='{_context.Document.Title}', updaterId='{updaterId}', isRegistered={UpdaterRegistry.IsUpdaterRegistered(updaterId, _context.Document)}'");
            throw;
        }
    }

    public void Execute(UpdaterData data)
    {
        try
        {
            LogTrace($"MonitorUpdater.Execute start. updaterId='{GetUpdaterId()}', disableExecution={_syncState.DisableExecution}");

            if (_syncState.DisableExecution)
            {
                LogTrace("MonitorUpdater.Execute skipped because sync state disabled execution");
                return;
            }

            var document = data.GetDocument();

            if (document is null)
            {
                LogTrace("MonitorUpdater.Execute skipped because UpdaterData document was null");
                return;
            }

            var deletedElementIds = data.GetDeletedElementIds().ToList();
            var modifiedElementIds = data.GetModifiedElementIds().ToList();

            LogTrace($"MonitorUpdater.Execute changes. modified={modifiedElementIds.Count}, deleted={deletedElementIds.Count}, document='{document.Title}'");

            // A locked element that has no baseline yet (locked by an older version, or skipped
            // because someone else owned it) cannot be compared. Start monitoring it from now on
            // instead of silently ignoring the change.
            var newlyLocked = _existingLockedElementsHandler.LockChangedElements(document, modifiedElementIds);

            if (newlyLocked.Count > 0)
                modifiedElementIds.RemoveAll(newlyLocked.Contains);

            var snoozed = _dialogHandler.ShowDialog(document, modifiedElementIds, deletedElementIds, false);
            LogTrace($"MonitorUpdater.Execute complete. dialogHandled=true, snoozed={snoozed}");
        }
        catch (Exception e)
        {
            LogError(e, "MonitorUpdater execution failed");
        }
    }

    public UpdaterId GetUpdaterId()
    {
        return new UpdaterId(new AddInId(_context.AddinId), _context.UpdaterSessionGuids.MonitorUpdaterGuid);
    }

    public ChangePriority GetChangePriority()
    {
        return ChangePriority.MEPFixtures;
    }

    public string GetUpdaterName()
    {
        return "RevisionOnLockedElements";
    }

    public string GetAdditionalInformation()
    {
        return "Revision of locked element";
    }

    public void Dispose()
    {
        // When the document has been closed Revit has already dropped its updaters, and
        // touching the closed document throws, which would abort disposing the whole scope.
        if (!_context.HasValidDocument)
            return;

        var monitorUpdater = GetUpdaterId();

        if (UpdaterRegistry.IsUpdaterRegistered(monitorUpdater, _context.Document))
            UpdaterRegistry.UnregisterUpdater(monitorUpdater, _context.Document);

        LogTrace($"MonitorUpdater.Dispose complete. updaterId='{monitorUpdater}'");
    }

    private static void LogTrace(string message)
    {
        try
        {
            RevisionUpdaterServices.GetService<ILog>().Trace(message);
        }
        catch
        {
            // Never throw from Revit updater callbacks.
        }
    }

    private static void LogError(Exception exception, string message)
    {
        try
        {
            RevisionUpdaterServices.GetService<ILog>().Error(exception, message);
        }
        catch
        {
            // Never throw from Revit updater callbacks.
        }
    }
}