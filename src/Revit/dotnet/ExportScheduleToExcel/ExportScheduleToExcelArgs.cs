namespace ExportScheduleToExcel;

/// <summary>
/// Represents the inputs to an Assistant extension.
/// This class is used for defining the inputs required by the extension.
/// The properties in this class are parsed into UI elements in the Extension Task configuration in Assistant.
/// </summary>
public class ExportScheduleToExcelArgs
{
    [ControlType(ControlType.ListBox)]
    [Description("Select Schedules"), ControlData(ToolTip = "Select schedules to export")]
    [ControlSettings("MaxHeight", "250")]
    [RevitAutoFill(RevitAutoFillSource.ByCustomFilter, RevitType = typeof(ViewSchedule), RevitBuiltInCategory = "OST_Schedules", WhereElementIsType = false, ParameterName = "View Name")]
    public List<string> Schedules { get; set; } = [];

    [ControlType(ControlType.Browse)]
    [Description("Destination Directory"), ControlData(ToolTip = "Choose the folder where Excel files will be saved")]
    [ControlSettings("SelectFolder", "true")]
    public string DestinationDirectory { get; set; } = string.Empty;

    [Description("Export Title"), ControlData(ToolTip = "Export Title")]
    public bool ExportTitle { get; set; } = true;


}
