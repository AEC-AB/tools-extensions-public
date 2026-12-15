namespace RevisionUpdater.Extensions;

public static class DocumentExtensions
{
    public static List<InternalDefinition> GetParameters2(this Document document, List<string> parameterNames)
    {
        var result = new List<InternalDefinition>();

        try
        {
            var parametersToMonitor = new List<ElementId>();

            foreach (var parameterName in parameterNames)
            {
                var elementId = document.GetParameterIdByNameOrId(parameterName);

                if (elementId is null) continue;
                if (elementId == ElementId.InvalidElementId) continue;

                parametersToMonitor.Add(elementId);
            }

            foreach (var parametersToClearId in parametersToMonitor)
            {
                if (document.GetElement(parametersToClearId) is not ParameterElement parameterElement)
                    continue;

                result.Add(parameterElement.GetDefinition());
            }
        }
        catch (Exception e)
        {
            throw new Exception("Could not get parameters to clear", e);
        }

        return result;
    }

    public static InternalDefinition GetInternalDefinition2(this Document document, string parameterName)
    {
        var elementId = document.GetParameterIdByNameOrId(parameterName);

        return document.GetElement(elementId) is not ParameterElement parameterElement ?
            throw new InvalidOperationException($"Parameter {parameterName} was not found in model") :
            parameterElement.GetDefinition();
    }
}