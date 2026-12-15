using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using CW.Assistant.Extensions.Revit;
using CW.Assistant.Extensions.Revit.Attributes;
using CW.Assistant.Extensions.Revit.Collectors;
using LinesBetweenEquipment;

namespace LinesBetweenEquipment;

public class LinesBetweenEquipmentArgs
{
    [Description("Delete existing lines")]
    public bool DeleteExistingLines { get; set; } = true;

    [Description("Use active view")]
    public bool UseActiveView { get; set; } = true;

    [Description("Use view")]
    [ControlType(ControlType.ComboBox)]
    [RevitAutoFill(RevitAutoFillSource.ByCustomFilter, RevitType = typeof(ViewPlan), RevitBuiltInCategory = "OST_Views", WhereElementIsType = false)]
    public string? View { get; set; }

    [Description("Source elements")]
    [ControlSettings("UseActiveDocument", "True")]
    [ControlSettings("AllowMultipleDocuments", "False")]
    public FilteredElementCollector SourceCollector { get; set; } = null!;

    [Description("Destination elements")]
    [ControlSettings("UseActiveDocument", "True")]
    [ControlSettings("AllowMultipleDocuments", "False")]
    public FilteredElementCollector DestinationCollector { get; set; } = null!;

    [Description("Line type")]
    [CustomRevitAutoFill(typeof(LineStyleAutoFillCollector))]
    [ControlType(ControlType.ComboBox)]
    public string? LineStyle { get; set; }

    [Description("Source element key parameter")]
    [ControlType(ControlType.ComboBox)]
    [CustomRevitAutoFill(typeof(SourceParametersAutoFillCollector))]
    public string SourceParameterName { get; set; } = null!;

    [Description("Source regex")]
    [ControlData(ToolTip = "Optional: Value in source parameter will be applied this regex before matching with destination parameter value")]
    public string SourceParameterRegex { get; set; } = null!;

    [Description("Destination element key parameter")]
    [ControlType(ControlType.ComboBox)]
    [CustomRevitAutoFill(typeof(SourceParametersAutoFillCollector))]
    public string DestinationParameterName { get; set; } = null!;

    [Description("Destination regex")]
    [ControlData(ToolTip = "Optional: Value in destination parameter will be applied this regex before matching with source parameter value")]
    public string DestinationParameterRegex { get; set; } = null!;
}


internal class LineStyleAutoFillCollector : IRevitAutoFillCollector<LinesBetweenEquipmentArgs>
{
    public Dictionary<string, string> Get(UIApplication uiApplication, LinesBetweenEquipmentArgs args)
    {
        var result = new Dictionary<string, string>();
        try
        {
            var document = uiApplication.ActiveUIDocument?.Document;
            if (document is null) return result;
            return new FilteredElementCollector(document)
            .OfClass(typeof(GraphicsStyle))
            .ToElements()
            .ToDictionary(x => x.UniqueId, x => x.Name);
        }
        catch { }
        return result;
    }
}

internal class SourceParametersAutoFillCollector : IRevitAutoFillCollector<LinesBetweenEquipmentArgs>
{
    public Dictionary<string, string> Get(UIApplication uiApplication, LinesBetweenEquipmentArgs args)
    {
        var result = new Dictionary<string, string>();
        try
        {
            var document = uiApplication.ActiveUIDocument?.Document;
            if (document is null) return result;

            return AllParameters(document);
        }
        catch { }
        return result;
    }

    private Dictionary<string, string> AllParameters(Document document)
    {
        var parameters = new Dictionary<string, string>();
        var sharedParameterElements = new FilteredElementCollector(document).OfClass(typeof(SharedParameterElement)).ToElements().OfType<SharedParameterElement>();
        foreach (var elem in sharedParameterElements)
        {
            parameters.Add(elem.GuidValue.ToString(), elem.GetDefinition().Name);
        }

        var iter = document.ParameterBindings.ForwardIterator();
        while (iter.MoveNext())
        {
            if (iter.Key is not InternalDefinition intDef || parameters.Values.Contains(intDef.Name))
                continue;

            parameters.Add(intDef.Id.ToString(), intDef.Name);
        }
        return parameters;
    }
}