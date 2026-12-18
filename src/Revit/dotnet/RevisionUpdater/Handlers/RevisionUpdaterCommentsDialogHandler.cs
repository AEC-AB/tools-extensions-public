using Autodesk.Revit.UI.Events;
using RevisionUpdater.ElementDetails;
using RevisionUpdater.Headless;
using RevisionUpdater.Logging;
using RevisionUpdater.Services;
using RevisionUpdater.Snooze;
using RevisionUpdater.Updates;
using RevisionUpdater.ViewModels;
using RevisionUpdater.Views;
using System.Windows;
using System.Windows.Interop;

namespace RevisionUpdater.Handlers;

public class RevisionUpdaterCommentsDialogHandler : IDisposable
{
    private readonly RevisionUpdaterContext _context;
    private readonly RevisionUpdaterUpdateCreator _updateCeator;
    private readonly RevisionUpdaterUpdateComparer _updateComparer;
    private readonly HeadlessDataStorage _headlessDataStorage;
    private readonly HeadlessDialogHandler _modelessDialogHandler;
    private readonly RevisionUpdaterSnoozeHandler _snoozeElementUpdataterHandler;
    private readonly ElementDetailsHandler _elementDetailsHandler;
    private readonly ExternalEvent _snoozeEventHandler;

    private string _recentComment = string.Empty;
    private bool _isSnoozing;
    private bool _isDisposed;

    public RevisionUpdaterCommentsDialogHandler(
        RevisionUpdaterContext context,
        RevisionUpdaterUpdateCreator creator,
        RevisionUpdaterUpdateComparer comparer,
        HeadlessDataStorage headlessDataStorage,
        HeadlessDialogHandler modelessDialogHandler,
        RevisionUpdaterSnoozeHandler snoozeElementUpdataterHandler,
        ElementDetailsHandler elementDetailsHandler
    )
    {
        _context = context;
        _updateCeator = creator;
        _updateComparer = comparer;
        _headlessDataStorage = headlessDataStorage;
        _modelessDialogHandler = modelessDialogHandler;
        _snoozeElementUpdataterHandler = snoozeElementUpdataterHandler;
        _elementDetailsHandler = elementDetailsHandler;
        var handler = new SnoozeEventHandler(this, _context.Document);
        _snoozeEventHandler = ExternalEvent.Create(handler);
    }

    /// <summary>
    /// Show dialog with elements that has been changed
    /// </summary>
    public void ShowDialog()
    {
        LogTrace($"CommentsDialog.ShowDialog entry. document='{_context.Document.Title}', isModifiable={_context.Document.IsModifiable}");

        if (_context.Document.IsModifiable)
            ShowDialog(_context.Document, [], [], true);
        else
            ShowDialogWithTransaction();
    }

    private void ShowDialogWithTransaction()
    {
        LogTrace("CommentsDialog.ShowDialogWithTransaction start");
        using var transaction = new Transaction(_context.Document, "Commit changes");
        transaction.Start();
        ShowDialog(_context.Document, [], [], true);
        transaction.Commit();
        LogTrace("CommentsDialog.ShowDialogWithTransaction complete");
    }

    public bool ShowDialog(Document document, List<ElementId> modifiedElementIds, List<ElementId> deletedElementIds, bool bypassSnooze)
    {
        LogTrace($"CommentsDialog.ShowDialog(start) document='{document.Title}', modified={modifiedElementIds.Count}, deleted={deletedElementIds.Count}, bypassSnooze={bypassSnooze}, isSnoozing={_isSnoozing}");

        var comparePreviews = GenerateComparisonResults(document, modifiedElementIds);

        if (comparePreviews is null)
        {
            LogTrace("CommentsDialog.ShowDialog no compare previews. Clearing snooze and element details");
            _snoozeElementUpdataterHandler.ClearSnoozeElements();
            _elementDetailsHandler.RemoveElements();
            return false;
        }

        if (_modelessDialogHandler.IsModless())
        {
            LogTrace($"CommentsDialog.ShowDialog modeless mode detected. comparePreviews={comparePreviews.Count}");
            HandleElementsModeless(document, comparePreviews);
            return false;
        }

        UpdateElementDetails(comparePreviews);

        if (_isSnoozing && !bypassSnooze)
        {
            LogTrace($"CommentsDialog.ShowDialog snoozing active. comparePreviews={comparePreviews.Count}");
            _snoozeElementUpdataterHandler.AddElements(comparePreviews.Select(x => x.ElementUniqueId));
            return true;
        }

        LogTrace($"CommentsDialog.ShowDialog opening modal dialog. comparePreviews={comparePreviews.Count}");
        return ShowDialog(document, comparePreviews);
    }

    private List<RevisionUpdaterUpdateComparerResults>? GenerateComparisonResults(Document document, List<ElementId> modifiedElementIds)
    {
        if (_snoozeElementUpdataterHandler.GetSnoozeElements() is { } snoozeElements)
        {
            LogTrace($"CommentsDialog.GenerateComparisonResults snooze elements loaded. count={snoozeElements.Count()}");
            foreach (var snoozeElement in snoozeElements)
            {
                using var element = document.GetElement(snoozeElement);

                if (element is null)
                    continue;

                if (modifiedElementIds.Contains(element.Id))
                    continue;

                modifiedElementIds.Add(element.Id);
            }
        }

        if (!modifiedElementIds.Any())
        {
            LogTrace("CommentsDialog.GenerateComparisonResults no modified elements");
            return null;
        }

        var comparePreviews = new List<RevisionUpdaterUpdateComparerResults>();
        foreach (var elementId in modifiedElementIds)
        {
            using var element = document.GetElement(elementId);

            if (element is null)
                continue;

            var statusValue = _context.RegisterRevisionUpdaterArgs.GetStatusValue(element);

            var revisionUpdaterUpdateArgs = new RevisionUpdaterUpdateArgs(_context.RegisterRevisionUpdaterArgs, statusValue)
            {
                Comments = string.Empty,
            };

            var compare = _updateComparer.Preview(element, revisionUpdaterUpdateArgs);

            if (compare.HasChanges)
                comparePreviews.Add(compare);
        }

        if (!comparePreviews.Any())
        {
            LogTrace("CommentsDialog.GenerateComparisonResults no comparable changes found");
            return null;
        }

        LogTrace($"CommentsDialog.GenerateComparisonResults complete. comparePreviews={comparePreviews.Count}");

        return comparePreviews;
    }

    private void UpdateElementDetails(List<RevisionUpdaterUpdateComparerResults> comparePreviews)
    {
        _elementDetailsHandler.Update(comparePreviews);
    }

    private void HandleElementsModeless(Document document, List<RevisionUpdaterUpdateComparerResults> comparePreviews)
    {
        var optionalItems = comparePreviews.Where(x => x.IsRequired == false).ToList();

        if (optionalItems.Any())
        {
            var revisionUpdateResult = new RevisionUpdaterCommentsViewResult
            {
                AutoClosed = true,
                Comment = "Elements was changed without user interaction",
                IsSnoozeRequested = false
            };

            UpdateElementsWithResult(document, optionalItems, revisionUpdateResult);
        }

        var requiredItems = comparePreviews.Where(x => x.IsRequired == true).ToList();

        if (!requiredItems.Any())
            return;

        StoreElements(document, requiredItems);
    }

    private void StoreElements(Document document, List<RevisionUpdaterUpdateComparerResults> requiredItems)
    {
        _headlessDataStorage.Store(requiredItems.Select(x => new ElementReference(x.ElementId, x.ElementUniqueId)));
    }

    private bool ShowDialog(Document document, List<RevisionUpdaterUpdateComparerResults> comparePreviews)
    {
        var uiApplication = new UIApplication(document.Application);
        var revitMainVindow = HwndSource.FromHwnd(uiApplication.MainWindowHandle)?.RootVisual as Window;

        LogTrace($"CommentsDialog.ShowDialog(modal) ownerResolved={revitMainVindow is not null}, comparePreviews={comparePreviews.Count}");

        var args = new RevisionUpdaterCommentsViewArgs
        {
            Message = _context.RegisterRevisionUpdaterArgs.CommentsValue,
            Comment = _recentComment,
            AutoCloseTimeSpan = TimeSpan.FromMinutes(0),
            ComparePreviews = comparePreviews,
            HelpUrl = _context.RegisterRevisionUpdaterArgs.HelpUrl,
            ShowElementsDetails = _elementDetailsHandler.ShowElementDetails
        };

        var mainWindow = new RevisionUpdaterCommentsView
        {
            Owner = revitMainVindow
        };

        var result = mainWindow.ShowDialog(args.CreateViewModel());

        LogTrace($"CommentsDialog.ShowDialog(modal) closed. resultNull={result is null}, snoozeRequested={result?.IsSnoozeRequested == true}, autoClosed={result?.AutoClosed == true}");

        if (result is null || result.IsSnoozeRequested)
        {
            SnoozeElements(comparePreviews);
            return true;
        }

        if (result.Comment is not null && string.IsNullOrWhiteSpace(result.Comment))
            _recentComment = result.Comment;

        UpdateElementsWithResult(document, comparePreviews, result);
        _elementDetailsHandler.RemoveElements();
        _snoozeElementUpdataterHandler.ClearSnoozeElements();
        return false;
    }

    private void SnoozeElements(List<RevisionUpdaterUpdateComparerResults> comparePreviews)
    {
        LogTrace($"CommentsDialog.SnoozeElements start. count={comparePreviews.Count}");
        _snoozeElementUpdataterHandler.Snooze(comparePreviews.Select(x => x.ElementUniqueId), OnSnoozeElapsed);
        _isSnoozing = true;
    }

    private void OnSnoozeElapsed()
    {
        if (_isDisposed)
        {
            LogTrace("CommentsDialog.OnSnoozeElapsed ignored because handler is disposed");
            return;
        }

        try
        {
            LogTrace("CommentsDialog.OnSnoozeElapsed raising external event");
            _snoozeEventHandler.Raise();
        }
        finally
        {
            _isSnoozing = false;
            LogTrace("CommentsDialog.OnSnoozeElapsed complete. snoozing reset");
        }
    }

    private void IdlingHandler(object sender, IdlingEventArgs e)
    {
        LogTrace("CommentsDialog.IdlingHandler fired");
        _context.UIApplication.Idling -= IdlingHandler;
        ShowDialog();
    }

    private void UpdateElementsWithResult(Document document, List<RevisionUpdaterUpdateComparerResults> comparePreviews, RevisionUpdaterCommentsViewResult? result)
    {
        LogTrace($"CommentsDialog.UpdateElementsWithResult start. elements={comparePreviews.Count}, resultNull={result is null}");

        foreach (var comparePreview in comparePreviews)
        {
            using var element = document.GetElement(comparePreview.ElementId.ToElementId());

            if (element is null)
                continue;

            var update = CreateUpdate(element, result, comparePreview);
            UpdateParametersOnElementsWithResult(element, update);
        }

        LogTrace("CommentsDialog.UpdateElementsWithResult complete");
    }

    private RevisionUpdaterUpdate CreateUpdate(Element element, RevisionUpdaterCommentsViewResult? result, RevisionUpdaterUpdateComparerResults comparePreview)
    {
        var statusValue = _context.RegisterRevisionUpdaterArgs.GetStatusValue(element);
        var comment = GetComment(result);

        return _updateCeator.CreateUpdate(element, new RevisionUpdaterUpdateArgs(_context.RegisterRevisionUpdaterArgs, statusValue)
        {
            Comments = comment
        });
    }

    private static string GetComment(RevisionUpdaterCommentsViewResult? result)
    {
        if (result is null)
            return "Change was aborted";

        if (result.AutoClosed)
            return "Poppup was auto closed";

        return result.Comment ?? string.Empty;
    }

    private void UpdateParametersOnElementsWithResult(Element element, RevisionUpdaterUpdate update)
    {
        using var changedDateParameter = element.get_Parameter(_context.RegisterRevisionUpdaterArgs.ChangedDateParameterDefinition);
        changedDateParameter?.Set(update.Date.ToString("yyyy-MM-dd"));

        if (_context.RegisterRevisionUpdaterArgs.ChangedWeekParameterDefinition is not null)
        {
            using var changedWeekParameter = element.get_Parameter(_context.RegisterRevisionUpdaterArgs.ChangedWeekParameterDefinition);

            if (changedWeekParameter is not null)
            {
                var week = update.Date.ToWeekOfYear();
                switch (changedWeekParameter.StorageType)
                {
                    case StorageType.Integer:
                        changedWeekParameter.Set(week);
                        break;
                    case StorageType.String:
                        changedWeekParameter.Set(week.ToString());
                        break;
                }
            }
        }

        if (!string.IsNullOrEmpty(update.Comments))
        {
            using var commentsParameter = element.get_Parameter(_context.RegisterRevisionUpdaterArgs.CommentsParameterDefinition);

            if (commentsParameter is null)
                return;

            var value = commentsParameter.AsString();

            value ??= string.Empty;

            var comment = $"{update.Date:yyyy-MM-dd}-{update.User}: {update.Comments}";

            if (value.Contains(comment))
                return;

            value = comment + Environment.NewLine + value;

            commentsParameter.Set(value);
        }
    }

    public void Dispose()
    {
        if (_isDisposed)
            return;

        _context.UIApplication.Idling -= IdlingHandler;
        _snoozeEventHandler.Dispose();
        _isDisposed = true;
        LogTrace("CommentsDialog.Dispose complete");
    }

    private static void LogTrace(string message)
    {
        try
        {
            RevisionUpdaterServices.GetService<ILog>().Trace(message);
        }
        catch
        {
            // Avoid throwing from dialog flow in Revit callback context.
        }
    }
}