using RevisionUpdater.Buttons;
using RevisionUpdater.Headless;
using RevisionUpdater.Logging;
using RevisionUpdater.Snooze;

namespace RevisionUpdater;

public class RevitExtensionCommandRunner(
    ILog log,
    SyncHandler syncHandler,
    RevisionUpdaterContext context,
    MonitorUpdater monitorUpdater,
    LockStatusUpdater lockStatusUpdater,
    ExistingLockedElementsHandler existingLockedElementsHandler,
    ClearValuesUpdater clearValuesUpdater,
    RevisionButtonHandler buttonHandler,
    HeadlessDialogHandler modelessDialogHandler,
    PreviouseHeadlessElementsHandler previouseHeadlessElementsHandler,
    RevisionUpdaterSnoozeEventHandler snoozeElementUpdataterEventHandler
    )
{
    private readonly ILog _log = log;
    private readonly SyncHandler _syncHandler = syncHandler;
    private readonly RevisionUpdaterContext _context = context;
    private readonly MonitorUpdater _monitorUpdater = monitorUpdater;
    private readonly LockStatusUpdater _lockStatusUpdater = lockStatusUpdater;
    private readonly ExistingLockedElementsHandler _existingLockedElementsHandler = existingLockedElementsHandler;
    private readonly ClearValuesUpdater _clearValuesUpdater = clearValuesUpdater;
    private readonly RevisionButtonHandler _revisionButtonHandler = buttonHandler;
    private readonly HeadlessDialogHandler _modelessDialogHandler = modelessDialogHandler;
    private readonly PreviouseHeadlessElementsHandler _previouseHeadlessElementsHandler = previouseHeadlessElementsHandler;
    private readonly RevisionUpdaterSnoozeEventHandler _snoozeElementUpdataterEventHandler = snoozeElementUpdataterEventHandler;

    public void Register(RevisionUpdaterArgs args)
    {
        _log.Trace("Registering Revision Updater");
        var document = _context.Document;
        _log.Trace($"Register pipeline start. document='{document.Title}', path='{document.PathName}'");
        _modelessDialogHandler.RemoveModless();
        _context.CreateRevisionUpdaterArgs(args);

        Register();
        _log.Trace("Register pipeline complete");
    }

    private void Register()
    {
        RunRegisterStep("sync handler initialize", () => _syncHandler.Initialize());
        RunRegisterStep("handle previous headless elements", () => _previouseHeadlessElementsHandler.HandlePreviouseHeadlessElements());
        // Runs before the updaters are registered so its own edits do not trigger them.
        RunRegisterStep("lock existing elements", () => _existingLockedElementsHandler.LockExistingElements());
        RunRegisterStep("clear values updater register", () => _clearValuesUpdater.Register());
        RunRegisterStep("lock status updater register", () => _lockStatusUpdater.Register());
        RunRegisterStep("monitor updater register", () => _monitorUpdater.Register());
        RunRegisterStep("snooze handler initialize", () => _snoozeElementUpdataterEventHandler.Initialize());
        RunRegisterStep("add ribbon buttons", () => _revisionButtonHandler.AddButtons());
    }

    private void RunRegisterStep(string stepName, Action action)
    {
        _log.Trace($"Register pipeline step: {stepName}");

        try
        {
            action();
        }
        catch (Exception e)
        {
            _log.Error(e, $"Register pipeline step failed: {stepName}. document='{_context.Document.Title}', path='{_context.Document.PathName}'");
            throw;
        }
    }
}