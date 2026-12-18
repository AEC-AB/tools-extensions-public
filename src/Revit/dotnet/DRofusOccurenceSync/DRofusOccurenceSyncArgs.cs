using DRofusOccurenceSync.Collectors;

namespace DRofusOccurenceSync;

public class DRofusOccurenceSyncArgs
{
    [Description("Elements to update")]
    [ControlData(ToolTip = """
        Define a filter to select the Revit elements to update with dRofus data.
        """)]
    [ControlSettings("UseActiveDocument", "True")]
    [ControlSettings("AllowMultipleDocuments", "False")]
    public FilteredElementCollector? Elements { get; set; }

    [Description("dRofus occurence id parameter")]
    [RevitAutoFill(RevitAutoFillSource.ProjectParameters)]
    [RevitAutoFill(RevitAutoFillSource.SharedParameters)]
    [ControlData(ToolTip = """
        Select the Revit parameter that contains the dRofus Occurence Id.
        This parameter will be used to match Revit elements with dRofus Occurences.
        If no parameter is selected, the key in AttributeConfiguration will be used.
        """)]
    public string? OccurenceParameter { get; set; }

    [Description("dRofus attribute configuration")]
    [ControlData(ToolTip = """
        Select the attribute configuration to use. All properties that writes to the model
        in the configuration will be used to update the Revit elements.
        If no occurence parameter is selected, the key in AttributeConfiguration will be used.
        """)]
    [ControlType(ControlType.ComboBox)]
    [CustomRevitAutoFill(typeof(OccurenceAttributeConfigurationAutoFill))]
    public string? AttributeConfiguration { get; set; }

    [Description("Additional properties to update")]
    [ControlData(ToolTip = """
        Define the attributes from dRofus in the key field and the Revit parameter name in the value field.
        This will be used to update the Revit elements with the dRofus data.
        The key should match the dRofus attribute name, and the value should match the Revit parameter name.
        If the Revit parameter is not found, it will be ignored.
        """)]
    [RevitAutoFill(RevitAutoFillSource.ProjectParameters)]
    [RevitAutoFill(RevitAutoFillSource.SharedParameters)]
    public Dictionary<string, string>? Properties { get; set; }
}


public static class DRofusOccurencSyncArgsExtensions
{
    public static Dictionary<string, string> ToDictionary(this string message)
    {
        return new Dictionary<string, string> { { message, message } };
    }
}