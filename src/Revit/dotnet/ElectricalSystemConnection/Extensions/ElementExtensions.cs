namespace ElectricalSystemConnection.Extensions;

public static class ElementExtensions
{
    public static void SetParameterIfEmpty(this Element element, Definition? definition, string? value)
    {
        if (definition is null || value is null)
            return;

        var parameter = element.get_Parameter(definition);
        var parameterValue = parameter?.GetParameterValueOrNull();
        if (!string.IsNullOrEmpty(parameterValue))
            return;

        parameter?.SetValue(value);
    }
}