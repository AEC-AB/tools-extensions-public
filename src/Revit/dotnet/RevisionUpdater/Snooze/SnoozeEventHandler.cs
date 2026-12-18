namespace RevisionUpdater.Snooze;

public class SnoozeEventHandler(RevisionUpdaterCommentsDialogHandler dialogHandler, Document document) : IExternalEventHandler
{
    private readonly RevisionUpdaterCommentsDialogHandler _dialogHandler = dialogHandler;
    private readonly Document _document = document;

    public void Execute(UIApplication app)
    {
        _dialogHandler.ShowDialog();
    }
    public string GetName()
    {
        return nameof(SnoozeEventHandler);
    }
}