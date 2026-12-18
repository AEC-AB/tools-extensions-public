using Autodesk.Revit.DB.Events;
using RevisionUpdater.Updaters;
using RevitApplication = Autodesk.Revit.ApplicationServices.Application;

namespace RevisionUpdater.Handlers;

public class SyncHandler (
    ILog log,
    RevisionUpdaterContext context,
    SyncState syncState,
    ExistingLockedElementsHandler existingLockedElementsHandler
    ) : IDisposable
{
    private readonly ILog _log = log;
    private readonly RevisionUpdaterContext _context = context;
    private readonly SyncState _syncState = syncState;
    private readonly ExistingLockedElementsHandler _existingLockedElementsHandler = existingLockedElementsHandler;

    // The application the events were attached to. Kept so Dispose can detach them
    // even if the context has already been disposed.
    private RevitApplication? _application;

    internal void Initialize()
    {
        // The extension runs from a model-open shortcut, so Register can run again for a
        // document whose handler is still alive. Attaching twice would double-subscribe.
        if (_application is not null)
            return;

        var application = _context.UIApplication.Application;

        application.WorksharedOperationProgressChanged += Document_WorksharedOperationProgressChanged;
        application.DocumentSynchronizingWithCentral += DocumentSynchronizingWithCentral;
        application.DocumentSynchronizedWithCentral += DocumentSynchronizedWithCentral;
        application.DocumentReloadingLatest += DocumentReloadingLatest;
        application.DocumentReloadedLatest += DocumentReloadedLatest;

        _application = application;
    }

    private void Document_WorksharedOperationProgressChanged(object sender, WorksharedOperationProgressChangedEventArgs e)
    {
        if (e is DocumentReloadLatestProgressChangedEventArgs reloadLatest)
            _syncState.DisableExecution = !reloadLatest.ReloadLatestFinished;
    }
    private void DocumentSynchronizingWithCentral(object? sender, DocumentSynchronizingWithCentralEventArgs e)
    {
        _syncState.DisableExecution = true;
    }

    private void DocumentSynchronizedWithCentral(object? sender, DocumentSynchronizedWithCentralEventArgs e)
    {
        _syncState.DisableExecution = false;

        if (e.Status == RevitAPIEventStatus.Succeeded)
            LockExistingElements(e.Document, "sync");
    }
    private void DocumentReloadingLatest(object? sender, DocumentReloadingLatestEventArgs e)
    {
        _syncState.DisableExecution = true;
    }

    private void DocumentReloadedLatest(object? sender, DocumentReloadedLatestEventArgs e)
    {
        _syncState.DisableExecution = false;

        if (e.Status == RevitAPIEventStatus.Succeeded)
            LockExistingElements(e.Document, "reload latest");
    }

    // A sync or reload can bring in elements other people locked with an older version, and
    // release elements that were owned by others when the updater was registered.
    private void LockExistingElements(Document? document, string source)
    {
        try
        {
            // The events are raised for every open document.
            if (document is null || !_context.HasValidDocument || !document.Equals(_context.Document))
                return;

            _existingLockedElementsHandler.LockExistingElements(source);
        }
        catch (Exception exception)
        {
            _log.Error(exception, $"ExistingLockedElements failed after {source}");
        }
    }

    public void Dispose()
    {
        if (_application is not { } application)
            return;

        _application = null;

        application.WorksharedOperationProgressChanged -= Document_WorksharedOperationProgressChanged;
        application.DocumentSynchronizingWithCentral -= DocumentSynchronizingWithCentral;
        application.DocumentSynchronizedWithCentral -= DocumentSynchronizedWithCentral;
        application.DocumentReloadingLatest -= DocumentReloadingLatest;
        application.DocumentReloadedLatest -= DocumentReloadedLatest;
    }
}
