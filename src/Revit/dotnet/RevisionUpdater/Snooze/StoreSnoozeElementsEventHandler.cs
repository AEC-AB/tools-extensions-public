using RevisionUpdater.Headless;

namespace RevisionUpdater.Snooze;

public class StoreSnoozeElementsEventHandler(
    ILog log,
    HeadlessDataStorage headlessDataStorage,
    RevisionUpdaterSnoozeHandler snoozeHandler
        ) : IExternalEventHandler
{
    private readonly ILog _log = log;
    private readonly HeadlessDataStorage _headlessDataStorage = headlessDataStorage;
    private readonly RevisionUpdaterSnoozeHandler _snoozeHandler = snoozeHandler;

    public void Execute(UIApplication app)
    {
        var document = app.ActiveUIDocument?.Document;

        if (_snoozeHandler.GetSnoozeElements() is not { Count: > 0 } items)
            return;
        try
        {
            using var transaction = new Transaction(document, "Storing snooze elements");
            transaction.Start();
            _headlessDataStorage.Store(items);
            _snoozeHandler.ClearSnoozeElements();
            transaction.Commit();
        }
        catch (Exception ex)
        {
            _log.Error(ex, "Failed to store snooze elements");
        }
    }
    public string GetName()
    {
        return nameof(StoreSnoozeElementsEventHandler);
    }
}