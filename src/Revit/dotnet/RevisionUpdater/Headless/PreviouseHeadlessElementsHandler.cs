namespace RevisionUpdater.Headless;

public class PreviouseHeadlessElementsHandler(
    RevisionUpdaterContext context,
    HeadlessDataStorage headlessDataStorage,
    RevisionUpdaterCommentsDialogHandler commentsDialogHandler
    )
{
    private readonly RevisionUpdaterContext _context = context;
    private readonly HeadlessDataStorage _headlessDataStorage = headlessDataStorage;
    private readonly RevisionUpdaterCommentsDialogHandler _commentsDialogHandler = commentsDialogHandler;

    public void HandlePreviouseHeadlessElements()
    {
        var items = _headlessDataStorage.GetAllAvailable();

        if (items.Count == 0)
            return;

        HandlePreviouseHeadlessElements(_context.Document, items);
    }
    private void HandlePreviouseHeadlessElements(Document document, Dictionary<ElementId, IReadOnlyCollection<ElementReference>> items)
    {
        var numberOfItems = items.Values.Count;

        var taskDialog = new TaskDialog("Warning")
        {
            TitleAutoPrefix = false,
            Title = "Revision Updater",
            MainIcon = TaskDialogIcon.TaskDialogIconWarning,
            MainInstruction = "There are elements that are changed while the model was updated by automation tasks",
            MainContent = "Do you want to review the changes now or postpone it?",
            CommonButtons = TaskDialogCommonButtons.None
        };

        taskDialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Review changes");
        taskDialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "Postpone review");

        var result = taskDialog.Show();

        if (result == TaskDialogResult.CommandLink1)
        {
            using var transaction = new Transaction(document, "Review changes");
            transaction.Start();
            ReviewChanges(document, items);
            transaction.Commit();
            return;
        }
    }

    private void ReviewChanges(Document document, Dictionary<ElementId, IReadOnlyCollection<ElementReference>> items)
    {
        var availableElementIds = new List<ElementId>();
        var deletedElementIds = new List<ElementId>();
        var notAvailableElementIds = new List<ElementReference>();
        var keys = new List<ElementId>();

        foreach (var item in items)
        {
            keys.Add(item.Key);
            var dataStorageId = item.Key;

            foreach (var elementReference in item.Value)
            {
                var elementUniqueId = elementReference.UniqueId;

                using var element = document.GetElement(elementUniqueId);

                if (element is null)
                {
                    deletedElementIds.Add(elementReference.ToElementId());
                    continue;
                }

                var available = _headlessDataStorage.IsAvailable(element);

                if (available)
                {
                    availableElementIds.Add(element.Id);
                }
                else
                {
                    notAvailableElementIds.Add(elementReference);
                }
            }
        }

        if (availableElementIds.Count > 0)
        {
            bool snooze = _commentsDialogHandler.ShowDialog(document, availableElementIds, deletedElementIds, true);

            if (snooze)
                return;
        }

        _headlessDataStorage.DeleteAll(keys);

        if (notAvailableElementIds.Count > 0)
            _headlessDataStorage.Store(notAvailableElementIds);
    }
}
