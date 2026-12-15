namespace ElectricalSystemConnection.Enums;

public enum PanelOption
{
    [Description("Select panel to connect")]
    SelectPanel = 0,
    [Description("Dont connect to panel")]
    NoPanel = 1,
    [Description("Keep exsisting or select")]
    KeepExsisting = 2,
    [Description("Place panel")]
    PlacePanel = 3,
}