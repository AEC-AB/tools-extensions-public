using CW.Assistant.Extensions;

namespace GetAccFileAttribute;

/// <summary>
/// Represents the inputs to an Assistant extension.
/// This class is used for defining the inputs required by the extension.
/// The properties in this class are parsed into UI elements in the Extension Task configuration in Assistant.
/// </summary>
public class GetAccFileAttributeArgs
{
    [Authorization(Login.Autodesk)]
    [Description("Autodesk API Client")]
    [ControlData(ToolTip = "Authenticated HTTP client for Autodesk API calls. Required for accessing BIM 360/ACC data.")]
    public IExtensionHttpClient HttpClient { get; set; } = null!;

    [Description("Project ID")]
    [ControlData(ToolTip = "The unique identifier of the Autodesk Construction Cloud (ACC) project. Recommended: Use the ProjectId variable provided by the Loop task in Assistant (e.g., when iterating over items in ACC).")]
    public string? ProjectId { get; set; }

    [Description("Item ID")]
    [ControlData(ToolTip = "The unique identifier of the file or item in ACC Docs whose attribute you want to retrieve. Recommended: Use the ItemId variable provided by the Loop task in Assistant (e.g., when iterating over files or items in ACC).")]
    public string? ItemId { get; set; }

    [Description("Attribute Name")]
    [ControlData(ToolTip = "The name of the custom attribute to retrieve from the specified file or item.")]
    public string? AttributeName { get; set; }

    [Description("Variable Name")]
    [ControlData(ToolTip = "The variable name to store the retrieved attribute value for use in subsequent tasks.")]
    public string? VariableName { get; set; }

}