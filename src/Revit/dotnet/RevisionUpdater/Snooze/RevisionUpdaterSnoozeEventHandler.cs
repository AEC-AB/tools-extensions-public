using Autodesk.Revit.DB.Events;
using RevisionUpdater.Headless;

namespace RevisionUpdater.Snooze;

public class RevisionUpdaterSnoozeEventHandler(
    ILog log,
    RevisionUpdaterContext context,
    HeadlessDataStorage headlessDataStorage,
    RevisionUpdaterSnoozeHandler snoozeHandler,
    RevisionUpdaterCommentsDialogHandler commentsDialogHandler
        ) : IDisposable
{
    private readonly ILog _log = log;
    private readonly RevisionUpdaterContext _context = context;
    private readonly HeadlessDataStorage _headlessDataStorage = headlessDataStorage;
    private readonly RevisionUpdaterSnoozeHandler _snoozeHandler = snoozeHandler;
    private readonly RevisionUpdaterCommentsDialogHandler _commentsDialogHandler = commentsDialogHandler;

    private bool _isInitialized;
    private bool _isWorkshared;
    private StoreSnoozeElementsEventHandler? _storeSnoozeElementsEventHandler;
    private ExternalEvent? _storeSnoozeElementsEvent;

    public void Initialize()
    {
        // Register can run again for a document whose handler is still alive
        // (the extension runs from a model-open shortcut). Don't subscribe twice.
        if (_isInitialized)
            return;

        _isInitialized = true;
        _isWorkshared = _context.Document.IsWorkshared;

        _context.UIApplication.Application.DocumentClosing += DocumentClosing;

        if (_isWorkshared)
            _context.UIApplication.Application.DocumentSynchronizingWithCentral += DocumentSynchronizingWithCentral;
        else
            _context.UIApplication.Application.DocumentSaving += DocumentSaving;
    }

    private void DocumentClosing(object sender, DocumentClosingEventArgs e)
    {
        _storeSnoozeElementsEvent?.Dispose();
        _storeSnoozeElementsEvent = null;
        _storeSnoozeElementsEventHandler = null;

        if (_snoozeHandler.GetSnoozeElements() is not { Count: > 0 } items)
            return;

        var taskDialog = new TaskDialog("Snoozed changes")
        {
            TitleAutoPrefix = false,
            Title = "Snoozed changes",
            MainInstruction = "Snoozed elements are not handled, do you want to save them for later?",
            CommonButtons = TaskDialogCommonButtons.Yes | TaskDialogCommonButtons.No | TaskDialogCommonButtons.Cancel,
        };

        var result = taskDialog.Show();

        if (result == TaskDialogResult.Cancel)
            e.Cancel();

        if (result == TaskDialogResult.Yes)
        {
            _storeSnoozeElementsEventHandler = new StoreSnoozeElementsEventHandler(_log, _headlessDataStorage, _snoozeHandler);
            _storeSnoozeElementsEvent = ExternalEvent.Create(_storeSnoozeElementsEventHandler);
            e.Cancel();
            _storeSnoozeElementsEvent.Raise();
        }

        if (result == TaskDialogResult.No)
        {
            _snoozeHandler.ClearSnoozeElements();
        }
    }

    private void DocumentSaving(object sender, DocumentSavingEventArgs e)
    {
        if (!_snoozeHandler.HasSnoozeElements())
            return;

        _commentsDialogHandler.ShowDialog();
    }

    private void DocumentSynchronizingWithCentral(object sender, DocumentSynchronizingWithCentralEventArgs e)
    {
        if (!_snoozeHandler.HasSnoozeElements())
            return;

        _commentsDialogHandler.ShowDialog();
    }

    public void Dispose()
    {
        // Also disposed by RevisionUpdaterCommentsDialogHandler, so this can run twice.
        if (!_isInitialized)
            return;

        _storeSnoozeElementsEvent?.Dispose();
        _storeSnoozeElementsEvent = null;
        _storeSnoozeElementsEventHandler = null;

        _context.UIApplication.Application.DocumentClosing -= DocumentClosing;

        if (_isWorkshared)
            _context.UIApplication.Application.DocumentSynchronizingWithCentral -= DocumentSynchronizingWithCentral;
        else
            _context.UIApplication.Application.DocumentSaving -= DocumentSaving;

        _isInitialized = false;
    }
}