using Autodesk.Revit.Attributes;
using RevisionUpdater.ElementDetails;
using RevisionUpdater.Services;
using RevisionUpdater.Snooze;

namespace RevisionUpdater.Commands;

public static class ChangesCommandButtons
{
    public static void AddButtons(RibbonPanel panel, string buttonId)
    {
        var buttonData = new PulldownButtonData(buttonId, "Changes")
        {
            ToolTip = """
                This button provides access handle changed elements.
                """,
            LargeImage = ImageProvider.GetImageFromPngStream("track_changes_32")

        };

        var button = panel.AddItem(buttonData) as PulldownButton ??
            throw new NullReferenceException("Failed to add SplitButton to RibbonPanel");

        button.AddPushButton(CommentChangesDialogCommand.GetButtonData(buttonId + "_CommentChanges"));
        button.AddPushButton(ShowElementDetailsCommand.GetButtonData(buttonId + "_ReviewChanges"));
    }
}

[Transaction(TransactionMode.Manual)]
public class CommentChangesDialogCommand : DocumentExternalCommand<CommentChangesDialogCommand>
{
    public static PushButtonData GetButtonData(string buttonId)
    {
        var buttonData = new PushButtonData(buttonId, "Comment", AssemblyName, ClassName)
        {
            ToolTip = """
                Use this button to bring up the Revision Updater dialog to comment and commit changes.

                This button is only available when there are changes to commit and the popup dialog is snoozed.
                """,
            Image = ImageProvider.GetImageFromPngStream("add_comment_16"),
            LargeImage = ImageProvider.GetImageFromPngStream("add_comment_32"),
        };

        AddAvailability<ShowElementDetailsAvailability>(buttonData);

        return buttonData;
    }

    public override Autodesk.Revit.UI.Result Execute(Document document, ref string message, ElementSet elements)
    {
        var dialogHandler = RevisionUpdaterServices.GetService<RevisionUpdaterCommentsDialogHandler>(document);

        dialogHandler.ShowDialog();

        return Autodesk.Revit.UI.Result.Succeeded;
    }
}

[Transaction(TransactionMode.ReadOnly)]
public class ShowElementDetailsCommand : DocumentExternalCommand<ShowElementDetailsCommand>
{
    public static PushButtonData GetButtonData(string buttonId)
    {
        var buttonData = new PushButtonData(buttonId, "Review", AssemblyName, ClassName)
        {
            ToolTip = """
                Use this button to open the Review Changed Elements window.

                Here you can see all the changes that have been made to the model,
                and filter them by change type, level or text search.
                """,
            Image = ImageProvider.GetImageFromPngStream("checklist_rtl_16"),
            LargeImage = ImageProvider.GetImageFromPngStream("checklist_rtl_32")
        };

        AddAvailability(buttonData);

        return buttonData;
    }

    public override Autodesk.Revit.UI.Result Execute(Document document, ref string message, ElementSet elements)
    {
        RevisionUpdaterServices.GetService<ElementDetailsHandler>(document)
            .ShowElementDetails();

        return Autodesk.Revit.UI.Result.Succeeded;
    }
}

public class ShowElementDetailsAvailability : IExternalCommandAvailability
{
    private static void LogTrace(string message)
    {
        try
        {
            NLog.LogManager.GetCurrentClassLogger().Trace(message);
        }
        catch
        {
            // Do not throw from availability checks.
        }
    }

    public bool IsCommandAvailable(UIApplication applicationData, CategorySet selectedCategories)
    {
        LogTrace($"ShowElementDetailsAvailability.IsCommandAvailable start. {RevisionUpdaterServices.DescribeAssemblyContext(typeof(ShowElementDetailsAvailability))}");

        if (CommandLoadContextBridge.TryRedirectAvailability(typeof(ShowElementDetailsAvailability), applicationData, selectedCategories, out var redirectedResult))
        {
            LogTrace($"ShowElementDetailsAvailability.IsCommandAvailable redirected. result={redirectedResult}. {RevisionUpdaterServices.DescribeAssemblyContext(typeof(ShowElementDetailsAvailability))}");
            return redirectedResult;
        }

        if (applicationData.ActiveUIDocument?.Document is not { } document)
            return false;

        if (!RevisionUpdaterServices.TryGetService<RevisionUpdaterContext>(document, out var context))
            return false;

        if (context is null)
            return false;

        if (!context.IsInitialized)
            return false;

        try
        {
            LogTrace($"ShowElementDetailsAvailability.IsCommandAvailable continuing in current context. document='{document.Title}', documentKey='{document.GetHashCode()}', contextInitialized={context.IsInitialized}. {RevisionUpdaterServices.DescribeAssemblyContext(typeof(ShowElementDetailsAvailability))}");
            var snoozeHandler = RevisionUpdaterServices.GetService<RevisionUpdaterSnoozeHandler>(document);
            return snoozeHandler.HasSnoozeElements();
        }
        catch (Exception e)
        {
            try
            {
                RevisionUpdaterServices.GetService<ILog>().Error(e, "Failed to get snooze handler");
            }
            catch
            {
                // Do not throw from availability checks.
            }

            return false;
        }
    }
}