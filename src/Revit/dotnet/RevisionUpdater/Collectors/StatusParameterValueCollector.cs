using RevisionUpdater.ParameterCache;

namespace RevisionUpdater.Collectors;

internal class StatusParameterValueCollector : IRevitAutoFillCollector<RevisionUpdaterArgs>
{
    public Dictionary<string, string> Get(UIApplication uiApplication, RevisionUpdaterArgs args)
    {
        var result = new Dictionary<string, string>();

        if (string.IsNullOrEmpty(args.StatusParameterId))
            return result;

        try
        {
            var document = uiApplication.ActiveUIDocument?.Document;

            if (document is null)
                return result;

            if (args.StatusParameterId is null || string.IsNullOrWhiteSpace(args.StatusParameterId))
                return result;

            var statusParameterDefinition = document.GetInternalDefinitionById(args.StatusParameterId);

            if (statusParameterDefinition is null)
                return result;

            var statusParameterId = statusParameterDefinition.Id;

            var hasValueFilterRule = ParameterFilterRuleFactory.CreateHasValueParameterRule(statusParameterId);

            using var valueCollector = new FilteredElementCollector(document).WhereElementIsNotElementType().WherePasses(new ElementParameterFilter([hasValueFilterRule]));

            using var valueIterator = valueCollector.GetElementIterator();
            while (valueIterator.MoveNext())
            {
                using var element = valueIterator.Current;
                using var parameterElement = element.get_Parameter(statusParameterDefinition);

                if (parameterElement is null)
                    continue;

                AddIfNotAdded(result, parameterElement);
            }
        }
        catch { }
        return result;
    }

    private void AddIfNotAdded(Dictionary<string, string> result, Parameter parameterElement)
    {
        var parameterValue = parameterElement.AsString();

        if (parameterValue is null)
            return;

        if (string.IsNullOrWhiteSpace(parameterValue))
            return;

        if (result.ContainsKey(parameterValue))
            return;

        result.Add(parameterValue, parameterValue);
    }
}