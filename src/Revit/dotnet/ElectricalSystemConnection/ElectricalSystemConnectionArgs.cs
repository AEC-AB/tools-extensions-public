using CW.Assistant.Extensions.Revit.Attributes;
using ElectricalSystemConnection.AutoFillCollectors;

namespace ElectricalSystemConnection;

public class ElectricalSystemConnectionArgs
{
    [Description("Connectors per circuit")]
    [ControlData(ToolTip = "Specify the maximum number of connecters per circuit (0 means unlimited)")]
    public int NumberOfElementsPerCircuit { get; set; } = 0;

    [Description("Panel option")]
    [ControlData(ToolTip = "Ask for panel to connect the circuits to")]
    public PanelOption PanelOption { get; set; } = PanelOption.SelectPanel;

    [Description("Connectors per panel")]
    [ControlData(ToolTip = "Specify the maximum number of connecters per panel (0 means unlimited)")]
    public int BatchOfConnectors { get; set; } = 0;

    [Description("Electrical System Type")]
    public ElectricalSystemTypeWrapper ElectricalSystemType { get; set; }

    [Description("Connection option")]
    public ReconnectOptions ReconnectConnectors { get; set; } = ReconnectOptions.IncludeInExsistingSystem;

    [Description("Building phase with spaces")]
    [ControlData(ToolTip = "The phase to get spaces from")]
    [RevitAutoFill(RevitAutoFillSource.Phases)]
    public string? PhaseName { get; set; }

    [Description("Name contains")]
    [ControlData(ToolTip = "Only allow selection of elements with a specific name.")]
    public string? NameContains { get; set; }

    [Description("Voltage")]
    [ControlData(ToolTip = "Only allow selection of elements with a specific voltage. If the value is not specified, the voltage will not be used to filter")]
    [CustomRevitAutoFill(typeof(VoltageAutoFillCollector))]
    public string Voltage { get; set; } = "230 V";

    [Description("Electrical phases")]
    [ControlData(ToolTip = "Only allow selection of elements with a specific number of phases. If the value is not specified, the number of phases will not be used to filter")]
    [ControlSettings("MinimumValue", "0"), ControlSettings("MaximumValue", "3")]
    public int Phases { get; set; } = 0;

    [Description("Connector description")]
    [ControlData(ToolTip = "Only allow selection of elements containing the specified value on a connector.")]
    public string? ConnectorDescription { get; set; }

    [Description("Element parameter filters")]
    [ControlData(ToolTip = "Only allow selection of elements containing the specified value on a parameter. Set up a list of parameter and values where parameter name is specified as a key")]
    public Dictionary<string, string> ParameterFilters { get; set; } = new();

    [Description("Panel to place")]
    [ControlData(ToolTip = "Name of panel to place, specify if panel options is place panel")]
    [RevitAutoFill(RevitAutoFillSource.FamilySymbols, RevitType = typeof(ElectricalEquipment))]
    public string? PanelToPlace { get; set; }

    [Description("Default height")]
    [ControlData(ToolTip = "Default panel height for placed panel")]
    public double DefaultHeight { get; set; } = 0.0;

    [Description("Add index to elements")]
    [ControlData(ToolTip = "Select between adding index to elements by it's place in the circuit or combine all circuit numbers on the element as index")]
    public AddIndexType AddIndexType { get; set; }

    [Description("Index parameter name")]
    [ControlData(ToolTip = "Name of parameter to add index to")]
    [RevitAutoFill(RevitAutoFillSource.SharedParameters)]
    public string? IndexParameterName { get; set; } = "MC Running Index 1";

    [Description("Index format")]
    [ControlData(ToolTip = "Format of index")]
    [CustomRevitAutoFill(typeof(IndexFormatAutoFillCollector))]
    public string IndexFormat { get; set; } = "000";

    [Description("Index separator")]
    [ControlData(ToolTip = "Separator between multiple indexes")]
    public string IndexSeparator { get; set; } = "/";

    [Description("Fill index gaps")]
    [ControlData(ToolTip = "Is checked the first available index number is used, if not the highest index number is used and added by one")]
    public bool FillIndexGaps { get; set; }
}