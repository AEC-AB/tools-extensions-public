using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ExportScheduleToExcel;

/// <summary>
/// Normalizes schedule values received from the Assistant ListBox control.
/// </summary>
internal static class ScheduleSelection
{
    /// <summary>
    /// Gets the Revit element ID from either the legacy raw ID value or the
    /// current ListBox value (for example, {"Key":"33538884","DisplayText":"Level Schedule"}).
    /// </summary>
    internal static string? GetId(string? selection)
    {
        if (string.IsNullOrWhiteSpace(selection))
            return null;

        var trimmedSelection = selection.Trim();
        if (!trimmedSelection.StartsWith("{", StringComparison.Ordinal))
            return trimmedSelection;

        try
        {
            return JObject.Parse(trimmedSelection)["Key"]?.Value<string>()?.Trim();
        }
        catch (JsonReaderException)
        {
            return null;
        }
    }
}
