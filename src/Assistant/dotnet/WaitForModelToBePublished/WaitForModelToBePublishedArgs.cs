using CW.Assistant.Extensions;

namespace WaitForModelToBePublished;

/// <summary>
/// Represents the inputs to an Assistant extension.
/// This class is used for defining the inputs required by the extension.
/// The properties in this class are parsed into UI elements in the Extension Task configuration in Assistant.
/// </summary>
public class WaitForModelToBePublishedArgs
{
    [Description("ProjectId"), ControlData(ToolTip = "ID of the project with the files to wait for")]
    public string? ProjectId { get; set; }

    [Description("Model ids"), ControlData(ToolTip = "Ids of the models to wait for")]
    public List<string>? ModelIds { get; set; }

    [Authorization(Login.Autodesk)]
    public IExtensionHttpClient HttpClient { get; set; } = null!;
}