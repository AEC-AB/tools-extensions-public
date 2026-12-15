using CW.Assistant.Extensions;

namespace AutodeskCloudPdfExport;

/// <summary>
/// Represents the inputs to an Assistant extension.
/// This class is used for defining the inputs required by the extension.
/// The properties in this class are parsed into UI elements in the Extension Task configuration in Assistant.
/// </summary>
public class AutodeskCloudPdfExportArgs
{
    [Description("The ID of the project (Project ID)")]
    public string? ProjectId { get; set; }

    [Description("The ID of the file (Item ID)")]
    public string? FileId { get; set; }

    [Description("Save the file to this location")]
    [ControlType(ControlType.Save)]
    [FileExtension("zip")]
    public string? SavePath { get; set; }

    [Description("The HTTP client for authorization")]
    [Authorization(Login.Autodesk)]
    public IExtensionHttpClient HttpClient { get; set; } = null!;

    [Description("Include published standard markups")]
    public bool IncludePublishedStandardMarkups { get; set; }

    [Description("Include unpublished standard markups")]
    public bool IncludeUnpublishedStandardMarkups { get; set; }

    [Description("Include markup links")]
    public bool IncludeMarkupLinks { get; set; }

    [Description("Include published issue markups")]
    public bool IncludePublishedIssueMarkups { get; set; }

    [Description("Include unpublished issue markups")]
    public bool IncludeUnpublishedIssueMarkups { get; set; }

    [Description("Include published photo markups")]
    public bool IncludePublishedPhotoMarkups { get; set; }

    [Description("Include unpublished photo markups")]
    public bool IncludeUnpublishedPhotoMarkups { get; set; }
}