using Autodesk.Revit.UI;

namespace GridCalculator.Collectors
{
    public class SelectedElementParameterCollector : IRevitAutoFillCollector<GridCalculatorArgs>
    {
        public Dictionary<string, string> Get(UIApplication uiApplication, GridCalculatorArgs args)
        {
            var result = new Dictionary<string, string>();
            var uiDoc = uiApplication.ActiveUIDocument;
            if (uiDoc == null)
            {
                return result;
            }

            var selection = uiDoc.Selection.GetElementIds();

            if (!selection.Any())
            {
                result.Add(string.Empty, "Select a element and click reload to show parametes");
                return result;
            }

            var categoriesProcessed = new HashSet<ElementId>();
            bool processedNullCategory = false;
            var parameterNames = new HashSet<string>();

            foreach (var elementId in selection)
            {
                var element = uiDoc.Document.GetElement(elementId);
                if (element == null) continue;

                var categoryId = element.Category?.Id ?? ElementId.InvalidElementId;

                if (categoryId == ElementId.InvalidElementId)
                {
                    if (processedNullCategory) continue;
                    processedNullCategory = true;
                }
                else
                {
                    if (categoriesProcessed.Contains(categoryId)) continue;
                    categoriesProcessed.Add(categoryId);
                }

                // Instance parameters
                foreach (Parameter param in element.Parameters)
                {
                    if (param.Definition != null && !string.IsNullOrWhiteSpace(param.Definition.Name))
                    {
                        parameterNames.Add(param.Definition.Name);
                    }
                }
            }

            foreach (var name in parameterNames.OrderBy(n => n))
            {
                result.Add(name, name);
            }

            return result;
        }
    }
}
