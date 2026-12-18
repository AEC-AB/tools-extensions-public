using dRofusClient;
using dRofusDeleteUnusedOccurrences.AutoFills;
using System.Windows.Controls;

// ReSharper disable InconsistentNaming
namespace dRofusDeleteUnusedOccurrences;

/// <summary>
/// Represents the inputs to an Assistant extension.
/// This class is used for defining the inputs required by the extension.
/// The properties in this class are parsed into UI elements in the Extension Task configuration in Assistant.
/// </summary>
public class dRofusDeleteUnusedOccurrencesArgs
{
    [Description("dRofus Server")]
    [CustomAutoFill(typeof(dRofusServerAutoFill))]
    public string? DRofusServer { get; set; } = dRofusServers.GetDefaultServer();

    [Description("Database")]
    [ControlData(ToolTip = "dRofus database to connect to.")]
    [CustomAutoFill(typeof(DatabaseAutoFill))]
    public string? Database { get; set; }

    [Description("Project Id")]
    [ControlData(ToolTip = "dRofus project id to connect to. Defaults to 01")]
    [CustomAutoFill(typeof(ProjectAutoFill))]
    public string? ProjectId { get; set; } = "01";

    [Description("dRofus Status Field"), ControlType(ControlType.ComboBox)]
    [CustomAutoFill(typeof(dRofusStatusFieldAutoFill), SortOrder = SortOrder.None)]
    public string? StatusField { get; set; }

    [Description("dRofus Model Name Field"), ControlType(ControlType.ComboBox)]
    [CustomAutoFill(typeof(dRofusStatusFieldAutoFill), SortOrder = SortOrder.None)]
    public string? ModelNameField { get; set; }

    [Description("Locked statuses"), ControlData(ToolTip = "The statuses that are locked and should not be deleted.")]
    public List<string>? LockedStatuses { get; set; } = ["F3", "F4", "F5"];

    [Description("Wait status"), ControlData(ToolTip = "The status on elements that are not locked yet, but are waiting")]
    public string? WaitStatus { get; set; } = "F2";

    [Description("Archive status"), ControlData(ToolTip = "The status to be set on the elements that should be archived.")]
    public string? ArchiveStatus { get; set; } = "F6";

    [Description("Failed delete status"), ControlData(ToolTip = "Status to set on elements that dRofus refuses to delete (403 Forbidden), so they can be found and handled later. Leave empty to not change them.")]
    public string? FailedDeleteStatus { get; set; }

    [Description("Action to perform"), ControlData(ToolTip = "The action to perform on the elements.")]
    public ActionType ActionType { get; set; } = ActionType.DryRun;

    [FileExtension("csv")]
    [Description("Report Path"), ControlData(ToolTip = "Path to save the report of the unused occurrences. If not specified, no report will be generated.")]
    [ControlType(ControlType.Save)]
    public string? ReportPath { get; set; }
}

public enum ActionType
{
    [Description("Just check the status (don't delete or archive)")]
    DryRun,
    [Description("Delete and archive items in dRofus")]
    Run
}