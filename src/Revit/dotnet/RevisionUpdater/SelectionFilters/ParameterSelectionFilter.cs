using Autodesk.Revit.UI.Selection;

namespace RevisionUpdater.SelectionFilters;

public class ParameterSelectionFilter(Definition definition) : ISelectionFilter
{
    private readonly Definition _definition = definition;

    public bool AllowElement(Element elem)
    {
        return elem.get_Parameter(_definition) is not null;
    }

    public bool AllowReference(Reference reference, XYZ position)
    {
        return false;
    }

    public static ICollection<ElementId> GetSelection(UIDocument _document, Definition definition)
    {
        var filter = new ParameterSelectionFilter(definition);
        var selected = _document.Selection.GetElementIds();

        foreach (var elementId in selected.ToList())
        {
            using var element = _document.Document.GetElement(elementId);

            if (filter.AllowElement(element))
                continue;

            selected.Remove(elementId);
        }

        if (selected.Count == 0)
        {
            try
            {
            selected = _document.Selection.PickObjects(ObjectType.Element, filter)
                .Select(x => x.ElementId)
                .ToList();
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                return selected;
            }
        }

        return selected;
    }
}