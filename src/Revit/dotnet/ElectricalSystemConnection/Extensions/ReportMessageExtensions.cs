using Result = Autodesk.Revit.UI.Result;

namespace ElectricalSystemConnection.Extensions;

public static class ReportMessageExtensions
{
    public static Result ReportMessage(this Exception exception, Result result, string? details = default)
    {
        return result.ReportMessage(exception.Message, details);
    }

    public static Result ReportMessage(this Result result, string message, string? details = default)
    {
        var dialog = new TaskDialog("Electrical system connection")
        {
            TitleAutoPrefix = false,
            MainInstruction = GetMainInstructions(result),
            MainContent = message,
            MainIcon = GetMainIcon(result),
            AllowCancellation = false,
            CommonButtons = TaskDialogCommonButtons.Ok
        };

        if (!string.IsNullOrEmpty(details))
            dialog.ExpandedContent = details;

        dialog.Show();

        return Result.Succeeded;
    }

    static TaskDialogIcon GetMainIcon(Result result)
    {
        return result switch
        {
            Result.Succeeded => TaskDialogIcon.TaskDialogIconNone,
            Result.Failed => TaskDialogIcon.TaskDialogIconError,
            Result.Cancelled => TaskDialogIcon.TaskDialogIconWarning,
            _ => throw new ArgumentOutOfRangeException(nameof(result), result, null)
        };
    }

    public static string GetMainInstructions(this Result result)
    {
        return result switch
        {
            Result.Succeeded => "Electrical system connection completed",
            Result.Failed => "Electrical system connection failed",
            Result.Cancelled => "Electrical system connection aborted",
            _ => throw new ArgumentOutOfRangeException(nameof(result), result, null)
        };
    }
}