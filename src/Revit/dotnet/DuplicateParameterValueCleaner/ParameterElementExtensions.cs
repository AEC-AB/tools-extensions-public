namespace DuplicateParameterValueCleaner;

public static class ParameterElementExtensions
{
    public static ParameterElement GetParameterDefinition(this Document document, string parameterName)
    {
        using var parameterCollector = document.GetParameterDefinitionsCollector();
        using var iterator = parameterCollector.GetElementIterator();

        while (iterator.MoveNext())
        {
            if (iterator.Current is not ParameterElement parameter)
                continue;

            if (parameter.Name == parameterName)
                return parameter;
        }

        throw new InvalidOperationException($"Parameter {parameterName} not found");
    }

    public static FilteredElementCollector GetParameterDefinitionsCollector(this Document document)
    {
        return new FilteredElementCollector(document).OfClass(typeof(ParameterElement));
    }
}