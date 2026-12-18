using CW.Assistant.Extensions;

namespace LinkAdder;

/// <summary>
/// Represents the inputs to an Assistant extension.
/// This class is used for defining the inputs required by the extension.
/// The properties in this class are parsed into UI elements in the Extension Task configuration in Assistant.
/// </summary>
public class LinkAdderArgs
{
    [Authorization(Login.Autodesk)]
    [BaseUrl("https://developer.api.autodesk.com/")]
    public IExtensionHttpClient AutodeskClient { get; set; } = null!;

    [Description("Placement")]
    public Placement Placement { get; set; } = Placement.InternalOrigin;

    [Description("Shared location name"), ControlData(ToolTip = "Select or enter the host project location to make current when placing by shared coordinates. Leave blank to use the current location. This does not select a site in the linked model.")]
    [CustomRevitAutoFill(typeof(SharedLocationAutoFillCollector))]
    public string? SharedLocationName { get; set; }

    [Description("Path"), ControlData(ToolTip = "Full path to the Revit model to link")]
    [ControlType(ControlType.Browse)]
    [FileExtension("rvt")]
    public string? Path { get; set; }

    [Description("Region")]
    public Region Region { get; set; }

    [Description("Project ID"), ControlData(ToolTip = "Project IF from BIM 360 / ACC")]
    public string? ProjectId { get; set; }

    [Description("Item ID"), ControlData(ToolTip = "Item ID from BIM 360 / ACC")]
    public string? ItemId { get; set; }
}

public enum Placement
{
    [Description("Center to Center")]
    Center = ImportPlacement.Centered,

    [Description("Internal Origin to Internal Origin")]
    InternalOrigin = ImportPlacement.Origin,

    [Description("By Shared Coordinates")]
    SharedCoordinates = ImportPlacement.Shared,

    [Description("Project Base Point to Project Base Point")]
    ProjectBasePoint = ImportPlacement.Site
}

public enum Region
{
    US,
    EMEA
}
