using Autodesk.Revit.DB;

namespace RevisionUpdater.Extensions;

public static class ElementIdExtensions
{
    public static long ToLong(this ElementId elementId)
    {
#if R2024_OR_GREATER
        return elementId.Value;
#else
        return elementId.IntegerValue;
#endif
    }

    public static ElementId ToElementId(this long elementId)
    {
#if R2024_OR_GREATER
        return new ElementId(elementId);
#else
        return new ElementId((int)elementId);
#endif
    }

    public static ElementFilter CreateElementFilters(this ElementId parameterId, List<string> requiredValues, List<string> optinalValues)
    {
        var elementFilters = new List<ElementFilter>();

        var values = requiredValues.Concat(optinalValues ?? []).ToList();

        foreach (var value in values)
        {
            var parameterFilter = CreateParameterFilter(parameterId, value);
            var elementFilter = new ElementParameterFilter(parameterFilter);
            elementFilters.Add(elementFilter);
        }

        if (!elementFilters.Any())
            throw new ConfigurationException("No status parameter values was defined");

        return new LogicalOrFilter(elementFilters);
    }

    public static FilterRule CreateParameterFilter(this ElementId parameterId, string value)
    {
        if (value.Contains("*"))
            return CreateParameterFilterWithWildcard(parameterId, value);

        return parameterId.CreateEqualsRule(value);
    }

    public static FilterRule CreateParameterFilterWithWildcard(this ElementId parameterId, string value)
    {
        if (value.StartsWith("*") && value.EndsWith("*"))
            return parameterId.CreateContainsRule(value.Trim('*'));

        if (value.StartsWith("*"))
            return parameterId.CreateEndsWithRule(value.Trim('*'));
        if (value.EndsWith("*"))
            return parameterId.CreateBeginsWithRule(value.Trim('*'));

        throw new ConfigurationException("Wildcard is not valid, please use * at the beginning or end of the value");
    }
}