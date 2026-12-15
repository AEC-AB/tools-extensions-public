using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.ExtensibleStorage;
using Autodesk.Revit.DB.Plumbing;
using Autodesk.Revit.UI;
using CW.Assistant.Extensions.Revit;
using CW.Assistant.Extensions.Contracts;
using LinesBetweenEquipment.Models;

namespace LinesBetweenEquipment;
public class LinesBetweenEquipmentCommand : IRevitExtension<LinesBetweenEquipmentArgs>
{
    private int _linesDrawn = 0;
    private InternalDefinition? _destParameterDefinition;
    private InternalDefinition? _sourceParameterDefinition;
    private ICollection<ElementId>? _destItemIds;
    private Guid _schemaId = Guid.Parse("3c3610cc-f112-45eb-87f6-b49fd1b0bcf1");

    public IExtensionResult Run(IRevitExtensionContext context, LinesBetweenEquipmentArgs args, CancellationToken cancellationToken)
    {
        var document = context.UIApplication.ActiveUIDocument?.Document;

        if (document is null)
            return Result.Text.Failed("Document not found");

        var view = GetView(context.UIApplication, args);
        if (view is null)
            return Result.Text.Failed("View not found");

        _destParameterDefinition = GetParameter(document, args.DestinationParameterName);
        if (_destParameterDefinition is null)
            return Result.Text.Failed("Destination parameter not found");

        _sourceParameterDefinition = GetParameter(document, args.SourceParameterName);
        if (_sourceParameterDefinition is null)
            return Result.Text.Failed("Source parameter not found");

        GraphicsStyle? lineStyle = null;
        if (!string.IsNullOrEmpty(args.LineStyle))
            lineStyle = document.GetElement(args.LineStyle) as GraphicsStyle;

        var message = $"Using line style {(lineStyle?.Name ?? "Default")}\n";

        using var trans = new Transaction(document, "Draw lines between elements in view");
        trans.Start();

        if (args.DeleteExistingLines)
            DeleteLinesInView(view);

        var elementsInView = new FilteredElementCollector(document, view.Id).ToElementIds();

        var destinationParameterRule = CreateGreaterParameterFilterRule(_destParameterDefinition.Id, "");
        _destItemIds = args.DestinationCollector.WhereElementIsNotElementType().WherePasses(new ElementParameterFilter(destinationParameterRule)).ToElementIds().Intersect(elementsInView).ToList();
        if (_destItemIds?.Any() != true)
            return Result.Text.PartiallySucceeded("No destination elements found");

        message += $"Found {_destItemIds.Count} destination elements\n";

        var sourceParameterRule = CreateGreaterParameterFilterRule(_sourceParameterDefinition.Id, "");
        var sourceIds = args.SourceCollector.WhereElementIsNotElementType().WherePasses(new ElementParameterFilter(sourceParameterRule)).ToElementIds().Intersect(elementsInView).ToList();

        if (sourceIds?.Any() != true)
            return Result.Text.PartiallySucceeded("No source elements found");

        message += $"Found {sourceIds.Count} source elements\n";

        foreach (var sourceId in sourceIds)
        {
            using var element = document.GetElement(sourceId);
            DrawFromEquipmentToSubs(element, view, lineStyle, args);
        }

        trans.Commit();

        message += $"\n{_linesDrawn} lines created";

        return _linesDrawn > 0 ? Result.Text.Succeeded(message) : Result.Text.PartiallySucceeded(message);
    }

    private FilterRule CreateGreaterParameterFilterRule(ElementId parameterId, string value)
    {
#if R2023_OR_GREATER
        return ParameterFilterRuleFactory.CreateGreaterRule(parameterId, value);
#else
        return ParameterFilterRuleFactory.CreateGreaterRule(parameterId, value, true);
#endif
    }

    private InternalDefinition? GetParameter(Document document, string parameterName)
    {
        var bindingIterator = document.ParameterBindings.ForwardIterator();
        while (bindingIterator.MoveNext())
        {
            var binding = bindingIterator.Current;

            if (bindingIterator.Current is not InstanceBinding || bindingIterator.Key is not InternalDefinition definition)
                continue;

#if R2024_OR_GREATER
            if (definition.Name == parameterName || definition.Id.Value.ToString() == parameterName)
#else
            if (definition.Name == parameterName || definition.Id.IntegerValue.ToString() == parameterName)
#endif
                return definition;
        }

        var sharedParameterElements = new FilteredElementCollector(document).OfClass(typeof(SharedParameterElement)).ToElements().OfType<SharedParameterElement>();
#if R2024_OR_GREATER
        return sharedParameterElements.FirstOrDefault(x => x.Name == parameterName || x.GetDefinition().Id.Value.ToString() == parameterName || x.GuidValue.ToString() == parameterName)?.GetDefinition();
#else
        return sharedParameterElements.FirstOrDefault(x => x.Name == parameterName || x.GetDefinition().Id.IntegerValue.ToString() == parameterName || x.GuidValue.ToString() == parameterName)?.GetDefinition();
#endif
    }

    private void DeleteLinesInView(View view)
    {
        if (Schema.Lookup(_schemaId) is null)
            return;

        var extensibleStorageFilter = new ExtensibleStorageFilter(_schemaId);
        var lineIds = new FilteredElementCollector(view.Document, view.Id).WherePasses(extensibleStorageFilter).OfCategory(BuiltInCategory.OST_Lines).ToElementIds();
        view.Document.Delete(lineIds);
    }

    private View? GetView(UIApplication uiApplication, LinesBetweenEquipmentArgs args)
    {
        if (args.UseActiveView)
            return uiApplication.ActiveUIDocument?.ActiveView;

        return uiApplication.ActiveUIDocument?.Document.GetElement(args.View) as View;
    }

    private void DrawFromEquipmentToSubs(Element element, View view, GraphicsStyle? lineStyle, LinesBetweenEquipmentArgs args)
    {
        var subElements = GetSubElements(element, args);
        var subInfo = new SubInfo();
        if (!subElements.Any())
            return;

        foreach (var subElement in subElements)
        {
            DrawLineBetweenElements(element, subElement, view, lineStyle);
            subElement.Dispose();
        }
    }

    private IList<Element> GetSubElements(Element element, LinesBetweenEquipmentArgs args)
    {
        var key = GetParameterValue(element, args.SourceParameterName, args.SourceParameterRegex);
        if (string.IsNullOrWhiteSpace(key))
            return new List<Element>();

        using var collector = new FilteredElementCollector(element.Document, _destItemIds)
        .WhereElementIsNotElementType()
        .Excluding(new List<ElementId> { element.Id });
        var iterator = collector.GetElementIterator();
        var result = new List<Element>();
        while (iterator.MoveNext())
        {
            var subElement = iterator.Current;
            var value = GetParameterValue(subElement, args.DestinationParameterName, args.DestinationParameterRegex);
            if (string.Equals(key, value, StringComparison.InvariantCulture))
                result.Add(subElement);
        }
        return result;
    }

    private string? GetParameterValue(Element element, string parameter, string? regex)
    {
        Parameter? keyParam = null;

        // Try to get parameter by name first
        try
        {
            keyParam = element.LookupParameter(parameter);
        }
        catch { }

        if (keyParam is null)
            return null;

        var key = keyParam.AsString();
        if (string.IsNullOrWhiteSpace(key))
            return null;

        if (!string.IsNullOrEmpty(regex))
        {
            key = Regex.Match(key, regex).Value;
            if (string.IsNullOrWhiteSpace(key))
                return null;
        }
        return key;
    }

    private void DrawLineBetweenElements(Element element1, Element element2, View view, GraphicsStyle? lineStyle)
    {
        var p1 = GetLocation(element1);
        if (p1 is null)
            return;

        p1 = new XYZ(p1.X, p1.Y, 0);
        var p2 = GetLocation(element2);
        if (p2 is null)
            return;

        p2 = new XYZ(p2.X, p2.Y, 0);
        if (p1 is null || p2 is null)
            return;

        if (p1.DistanceTo(p2) <= 0.02)
            return;

        var line = Line.CreateBound(p1, p2);

        var detailLine = element1.Document.Create.NewDetailCurve(view, line);
        if (lineStyle != null)
            detailLine.LineStyle = lineStyle;

        TagLineWithExtensibleStorage(detailLine);
        _linesDrawn++;
    }

    private void TagLineWithExtensibleStorage(DetailCurve detailLine)
    {
        var schema = Schema.Lookup(_schemaId) ?? CreateSchema(_schemaId);
        var entity = new Entity(schema);
        detailLine.SetEntity(entity);
    }

    private Schema CreateSchema(Guid schemaId)
    {
        var builder = new SchemaBuilder(schemaId)
            .SetSchemaName("LinesBetweenEquipment")
            .SetDocumentation("Used to locate lines created by the LinesBetweenEquipment macro")
             .SetReadAccessLevel(AccessLevel.Public)
            .SetWriteAccessLevel(AccessLevel.Public);

        builder.AddSimpleField("Content", typeof(string)).SetDocumentation("Metadata (JSON)");
        return builder.Finish();
    }

    private XYZ? GetLocation(Element element)
    {
        if (element.Location is LocationPoint lp)
            return lp.Point;

        var geometryElement = element.get_Geometry(new Options { ComputeReferences = true, DetailLevel = ViewDetailLevel.Medium });
        var solid = geometryElement?.OfType<Solid>().FirstOrDefault();
        return solid?.ComputeCentroid();
    }
}
