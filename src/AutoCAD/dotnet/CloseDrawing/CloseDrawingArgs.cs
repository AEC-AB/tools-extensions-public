namespace CloseDrawing;

/// <summary>
/// Represents the inputs to an Assistant extension.
/// This class is used for defining the inputs required by the extension.
/// The properties in this class are parsed into UI elements in the Extension Task configuration in Assistant.
/// </summary>
public class CloseDrawingArgs
{
    [Description("Save file before closing")]
    [ControlData(ToolTip = "If checked, the file will be saved before closing.")]
    public bool Save { get; set; }
}