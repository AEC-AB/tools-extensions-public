using System.Collections.Generic;
using Autodesk.Revit.DB;
using CW.Assistant.Extensions.Contracts;
using CW.Assistant.Extensions.Revit.Attributes;

namespace dRofusSystemsOnComponent;

public class dRofusSystemsOnComponentArgs
{
    [Description("Elements to update")]
    [ControlData(ToolTip = """
    Select the Revit elements to update with dRofus system information.

    Use the filter to select elements by category, type, parameters, or other criteria.
    Only elements with a valid dRofus occurrence ID will be processed.
    """)]
    [ControlSettings("UseActiveDocument", "True")]
    [ControlSettings("AllowMultipleDocuments", "False")]
    public FilteredElementCollector? Elements { get; set; }

    [Description("System to property mapping")]
    [ControlData(ToolTip = """
    Map dRofus system numbers to Revit parameters using regex patterns.

    Key: Regular expression pattern to match system numbers
    Value: Name of the Revit parameter to write matched systems to

    Examples:
    • "=43\\d+\\.\\d+:\\d+" → Matches electrical systems like =4330.005:01
    • "=56\\d+\\.\\d+:\\d+" → Matches automation systems like =5640.003:05
    • "=43.*" → Matches all systems starting with =43

    Multiple matching systems will be joined with the separator defined below.
    Systems from sub-items will be included if "Include sub-items" is enabled.
    """)]
    [RevitAutoFill(RevitAutoFillSource.ProjectParameters, SortOrder = SortOrder.SortByAscending)]
    [RevitAutoFill(RevitAutoFillSource.SharedParameters, SortOrder = SortOrder.SortByAscending)]
    public Dictionary<string, string> SystemToPropertyMappings { get; set; }

    // Settings

    [Description("Include sub-items")]
    [ControlData(ToolTip = """
    Include systems from sub-items when fetching system information.

    When enabled, systems from both the occurrence and all its sub-items will be retrieved.
    For example, if an HVAC damper has actuator or control sub-items, their systems will also be included.

    This is typically enabled to get the complete system picture for an occurrence.
    """)]
    public bool IncludeSubs { get; set; } = true;

    [Description("dRofus occurrence parameter")]
    [ControlData(ToolTip = """
    The Revit parameter that contains the dRofus occurrence ID.

    This parameter is used to link Revit elements to dRofus occurrences.
    The parameter can be a project parameter, shared parameter, or built-in parameter.
    It should contain an integer or string representation of the dRofus occurrence ID.
    """)]
    public string OccurrenceParameter { get; set; } = "drofus_occurrence_id";

    [Description("List separator")]
    [ControlData(ToolTip = """
    Character(s) used to separate multiple system numbers when writing to a parameter.

    For example, if a separator of ";" is used and systems =4330.005:01 and =4331.002:03 match,
    the parameter will be set to "=4330.005:01;=4331.002:03".

    Common separators: ";" (semicolon), ", " (comma-space), " | " (pipe)
    """)]
    public string ListSeperation { get; set; } = ";";
}