namespace PdfCombiner;

/// <summary>
/// Represents the inputs to an Assistant extension.
/// This class is used for defining the inputs required by the extension.
/// The properties in this class are parsed into UI elements in the Extension Task configuration in Assistant.
/// </summary>
public class PdfCombinerArgs
{
    [Description("PDFs"), ControlData(ToolTip = "Browse to select a folder or specify a pattern like 'C:\\Temp\\*.pdf' or 'C:\\Temp\\Report*.pdf'")]
    [ControlType(ControlType.Browse)]
    [ControlSettings("SelectFolder", "true")]
    public string FolderPattern { get; set; } = string.Empty;

    [Description("Output"), ControlData(ToolTip = "Choose where to save the merged PDF file")]
    [ControlType(ControlType.Save)]
    [FileExtension("pdf")]
    public string OutputFilePath { get; set; } = string.Empty;
}