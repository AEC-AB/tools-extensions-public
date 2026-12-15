//-----------------------------------------------------------------------------
// SetParametersArgs.cs
//
// This file defines the input parameters for the SetParameters.
// The properties defined here become UI controls in the Assistant application
// when configuring and running this extension.
//
// DEVELOPER GUIDE:
// 1. Add properties with appropriate attributes to create UI controls
// 2. Use attribute decorations to customize the appearance and behavior
// 3. Set default values where appropriate
//-----------------------------------------------------------------------------

namespace SetParameters;

/// <summary>
/// Represents the inputs to the SetParameters.
/// This class defines all parameters that can be configured by users through the UI.
/// Each property will be transformed into a corresponding UI control in the Assistant application.
/// </summary>
/// <remarks>
/// To add new inputs:
/// 1. Define a public property with getter and setter
/// 2. Add appropriate attributes like [Description], [Required], etc.
/// 3. Set a sensible default value if appropriate
///
/// Common attributes include:
/// - [Description("Label")] - Sets the visible label in the UI
/// - [ControlData(ToolTip = "Help text")] - Adds tooltip help text
/// - [ControlType(ControlType.ComboBox)] - Sets a specific control type
/// - [RevitAutoFill(RevitAutoFillSource.Categories)] - Adds Revit data auto-fill
/// - [ValueCopyCollector(typeof(ValueCopyRevitCollector))] - Enables value copy functionality
/// </remarks>
public partial class SetParametersArgs
{
    [Description("Use current selection")]
    [ControlData(ToolTip = "Sets the parameter value on the selected elements instead of using the filter")]
    public bool UseCurrentSelection { get; set; }

    [Description("Filter")]
    [ControlData(ToolTip = "Elements to set parameter value to")]
    [ControlSettings("UseActiveDocument", "True")]
    [ControlSettings("AllowMultipleDocuments", "False")]
    public FilteredElementCollector Filter { get; set; } = null!;


    [Description("Parameter")]
    [CustomRevitAutoFill(typeof(ParameterAutoFillCollector))]
    public string? Parameter { get; set; }

    [Description("Value")]
    [ControlData(ToolTip = "Value to write")]
    public string? Value { get; set; }
}