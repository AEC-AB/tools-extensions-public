namespace IfcToRvt;

/// <summary>
/// Represents the inputs to an Assistant extension.
/// This class is used for defining the inputs required by the extension.
/// The properties in this class are parsed into UI elements in the Extension Task configuration in Assistant.
/// </summary>
public class IfcToRvtArgs
{
        [Description("IFC File Path")]
        [ControlType(ControlType.Browse)]
        [FileExtension("ifc")]
        public string? IfcFilePath { get; set; }

        [Description("RVT Save path")]
        [ControlType(ControlType.Save)]
        [FileExtension("rvt")]
        public string? RvtFilePath { get; set; }

        [Description("Force import")]
        [ControlData(ToolTip = "If this value is true (default), we will perform the import even if the existing corresponding Revit file is up-to-date.\nIf this value is false, then we will re-use an existing RVT file if it is up-to-date.\nThe intention is for ForceImport to be false during host file open while reloading links, and true during link reload via the Manage Links API.")]
        public bool ForceImport { get; set; } = true;

        [Description("Autocorrect off axis lines")]
        [ControlData(ToolTip = "Enabling correcting lines that are slightly off-axis will snap lines that are close to axes to the nearest axis.\nThis will reduce warnings in Revit, but may cause elements that are created from sketches to slightly change shape, and extrusions to slightly change directions.\nDisabling this option will leave the original geometry intact but may cause warnings in Revit. Default is true for Open IFC it is ignored (and false) for Link IFC.")]
        public bool AutocorrectOffAxisLines { get; set; }

        [Description("Auto join")]
        [ControlData(ToolTip = "Enabling auto-join will join appropriate elements (e.g., walls, columns), but will take extra time and may fail.\nDisabling auto-join will allow some imports that otherwise fail.\nDefault is true for Open IFC; it is ignored (and false) for Link IFC.")]
        public bool AutoJoin { get; set; }

        [Description("Make editable")]
        [ControlData(ToolTip = "Enable this is you want an editable Revit file. If the file is only used as a link, do not check this option.")]
        public bool MakeEditable { get; set; }
}