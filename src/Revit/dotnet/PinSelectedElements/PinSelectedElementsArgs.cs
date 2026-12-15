namespace PinSelectedElements;

/// <summary>
/// Represents the inputs to an Assistant extension.
/// This class is used for defining the inputs required by the extension.
/// The properties in this class are parsed into UI elements in the Extension Task configuration in Assistant.
/// </summary>
public class PinSelectedElementsArgs
{
    [Description("Pin Mode")]
    [ControlType(ControlType.RadioButton)]
    [ControlSettings("Orientation", "Vertical")] // or Horizontal
    [AutoFill(SortOrder = SortOrder.None)]
    public PinMode Mode { get; set; } = PinMode.Pin;

    public enum PinMode
    {
        Pin,
        Unpin,
        Invert
    }


    [Description("Use filter")]
    [ControlData(ToolTip = "If checked, elements from the filter will be used. If unchecked, the selected elements will be used.")]
    public bool UseSelectedElements { get; set; }

    [Description("Elements to Pin/unpin filter")]
    [ControlSettings("UseActiveDocument", "True")]
    [ControlSettings("AllowMultipleDocuments", "False")]
    public FilteredElementCollector ElementsToPinCollector { get; set; } = null!;
}