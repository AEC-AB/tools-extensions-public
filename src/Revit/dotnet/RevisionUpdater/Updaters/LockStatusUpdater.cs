
using RevisionUpdater.Updates;

namespace RevisionUpdater.Updaters;

public class LockStatusUpdater(
    ILog log,
    SyncState syncState,
    RevisionUpdaterContext context,
    RevisionUpdaterUpdateCreator revisionUpdaterUpdateCreator
    ) : IUpdater, IDisposable
{
    private readonly ILog _log = log;
    private readonly SyncState _syncState = syncState;
    private readonly RevisionUpdaterContext _context = context;
    private readonly RevisionUpdaterUpdateCreator _revisionUpdaterUpdateCreator = revisionUpdaterUpdateCreator;

    public void Register()
    {
        var args = _context.RegisterRevisionUpdaterArgs;
        var updaterId = GetUpdaterId();
        _log.Trace($"LockStatusUpdater.Register start. document='{_context.Document.Title}', updaterId='{updaterId}', isRegistered={UpdaterRegistry.IsUpdaterRegistered(updaterId, _context.Document)}");

        try
        {
            UpdaterRegistry.RegisterUpdater(this, _context.Document, true);
            _log.Trace($"LockStatusUpdater.Register registered updater. updaterId='{updaterId}', isRegistered={UpdaterRegistry.IsUpdaterRegistered(updaterId, _context.Document)}");
            this.AddParameterTrigger(args.StatusParameterDefinition, args.ElementFilter, _context.Document);
            _log.Trace("LockStatusUpdater.Register complete");
        }
        catch (Exception e)
        {
            _log.Error(e, $"LockStatusUpdater.Register failed. document='{_context.Document.Title}', updaterId='{updaterId}', isRegistered={UpdaterRegistry.IsUpdaterRegistered(updaterId, _context.Document)}");
            throw;
        }
    }

    public void Execute(UpdaterData data)
    {
        try
        {
            _log.Trace($"LockStatusUpdater.Execute start. updaterId='{GetUpdaterId()}', disableExecution={_syncState.DisableExecution}");

            if (_syncState.DisableExecution)
            {
                _log.Trace("LockStatusUpdater.Execute skipped because sync state disabled execution");
                return;
            }

            var modifiedElementIds = data.GetModifiedElementIds();

            if (!modifiedElementIds.Any())
            {
                _log.Trace("LockStatusUpdater.Execute skipped because no modified elements");
                return;
            }

            var document = data.GetDocument();

            if (document is null)
            {
                _log.Trace("LockStatusUpdater.Execute skipped because document is null");
                return;
            }

            _log.Trace($"LockStatusUpdater.Execute processing {modifiedElementIds.Count()} elements in document '{document.Title}'");

            var date = DateTime.Now;
            var dateStamp = date.ToString("yyyy-MM-dd");

            foreach (var elementId in modifiedElementIds)
            {
                using var element = document.GetElement(elementId);

                if (element is null)
                    continue;

                try
                {
                    var statusValue = _context.RegisterRevisionUpdaterArgs.GetStatusValue(element);

                    var updateArgs = new RevisionUpdaterUpdateArgs(_context.RegisterRevisionUpdaterArgs, statusValue)
                    {
                        Comments = $"Element was set to {statusValue}"
                    };

                    _revisionUpdaterUpdateCreator.CreateUpdate(element, updateArgs);

                    if (!string.IsNullOrEmpty(dateStamp))
                        SetDateIfNotSet(dateStamp, element.get_Parameter(_context.RegisterRevisionUpdaterArgs.DateParameterDefinition));

                    if (updateArgs.IsRequired == false)
                        continue;

                    if (_context.RegisterRevisionUpdaterArgs.Pin && !element.Pinned && element.GroupId == ElementId.InvalidElementId)
                        element.Pinned = true;
                }
                catch (Exception e)
                {
                    _log.Error(e, $"Failed to update element {elementId}");
                }
            }

            _log.Trace("LockStatusUpdater.Execute complete");
        }
        catch (Exception e)
        {
            _log.Error(e, "LockStatusUpdater execution failed");
        }
    }

    private void SetDateIfNotSet(string? dateStamp, Parameter? parameter)
    {
        if (parameter is null)
            return;

        var value = parameter.AsString();

        if (!string.IsNullOrEmpty(value))
            return;

        parameter.Set(dateStamp);
    }

    public UpdaterId GetUpdaterId()
    {
        return new UpdaterId(new AddInId(_context.AddinId), _context.UpdaterSessionGuids.LockStatusUpdaterGuid);
    }

    public ChangePriority GetChangePriority()
    {
        return ChangePriority.MEPFixtures;
    }

    public string GetUpdaterName()
    {
        return "SetLockedStatusUpdater";
    }

    public string GetAdditionalInformation()
    {
        return "Set Locked Status Updater";
    }

    public void Dispose()
    {
        // When the document has been closed Revit has already dropped its updaters, and
        // touching the closed document throws, which would abort disposing the whole scope.
        if (!_context.HasValidDocument)
            return;

        var lockStatusUpdater = GetUpdaterId();

        if (UpdaterRegistry.IsUpdaterRegistered(lockStatusUpdater, _context.Document))
            UpdaterRegistry.UnregisterUpdater(lockStatusUpdater, _context.Document);

        _log.Trace($"LockStatusUpdater.Dispose complete. updaterId='{lockStatusUpdater}'");
    }
}