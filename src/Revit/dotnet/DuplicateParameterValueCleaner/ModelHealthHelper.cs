using Macro.Revit;

namespace DuplicateParameterValueCleaner;

internal class ModelHealthHelper
{
    internal DuplicateValueResult CheckForDuplicateValues(DuplicateValueOptions options, bool failOnWarnings)
    {
        var result = new DuplicateValueResult(options, failOnWarnings)
        {
            ValueMap = MapDuplicateValues(options.Document, options.Elements, options.ParameterDefinition, options.CaseSensitive)
        };

        return result;
    }

    private Dictionary<string, ICollection<ElementReference>> MapDuplicateValues(Document document, IEnumerable<ElementId> elements, InternalDefinition parameterDefinition, bool caseSensitive)
    {
        var result = new Dictionary<string, ICollection<ElementReference>>();

        foreach (var elementId in elements)
        {
            using var element = document.GetElement(elementId);

            if (element is null || NotSupportedCategory(element.Category)) continue;

            var value = GetParameterValueOrDefault(element, parameterDefinition);
            if (value == null) continue;

            value = caseSensitive ? value : value.ToUpper();

            if (result.ContainsKey(value))
                result[value].Add(new ElementReference(element.Id.GetValue()));
            else
                result.Add(value, [new(element.Id.GetValue())]);
        }

        return result;
    }

    internal void ResetDuplicates(DuplicateValueResult result, ResetDuplicatesOptions options)
    {
        foreach (var item in result.ValueMap.Where(x => x.Value.Count > 1))
        {
            ResetItems(item.Value, options);
        }
    }

    private void ResetItems(ICollection<ElementReference> items, ResetDuplicatesOptions options)
    {
        foreach (var item in items)
        {
            using var element = options.Document.GetElement(item.Id.ToElementId());
            item.Ignore = CheckIfElementShouldBeIgnored(options, element);
            item.SortOrder = CheckSortOrder(options, element);
        }

        var itemsToReset = items.Where(x => !x.Ignore).OrderBy(x => x.SortOrder).ToList();

        if (items.Any(x => !x.Ignore))
            itemsToReset = [.. itemsToReset.Skip(1)];

        foreach (var item in itemsToReset)
        {
            ResetValue(item, options);
        }
    }

    private void ResetValue(ElementReference item, ResetDuplicatesOptions options)
    {
        using var element = options.Document.GetElement(item.Id.ToElementId());
        item.ToBeReset = true;
        item.Resetted = Reset(element, options.ParameterDefinition, options.ResetToValue);
    }

    private bool Reset(Element element, InternalDefinition parameterDefinition, string resetToValue)
    {
        try
        {
            var parameter = GetParameter(element, parameterDefinition);
            if (parameter == null) return false;

            return parameter.SetValue(resetToValue);
        }
        catch
        {
            return false;
        }
    }

    private long CheckSortOrder(ResetDuplicatesOptions options, Element element)
    {
        if (options.PrioritySortingType == PrioritySortingType.ByElementId)
            return element.Id.GetValue();

        var max = int.MaxValue;

        if (string.IsNullOrEmpty(options.PriorityParameter))
            return max;

        var value = GetParameterValueOrDefault(element, options.PriorityParameter);
        if (value == null) return max;

        if (!options.PrioritySorting.Contains(value))
            return max;

        return options.PrioritySorting.IndexOf(value);
    }

    private bool CheckIfElementShouldBeIgnored(ResetDuplicatesOptions options, Element element)
    {
        if (string.IsNullOrEmpty(options.PreventResetParameter))
            return false;

        var value = GetParameterValueOrDefault(element, options.PreventResetParameter);
        if (value == null) return false;

        return options.PreventResetValues.Contains(value);
    }

    private bool NotSupportedCategory(Category category)
    {
        if (category.AllowsBoundParameters)
            return false;

        return true;
    }

    // Helper methods to avoid code duplication

    /// <summary>
    /// Gets a parameter from an element by definition
    /// </summary>
    private Parameter GetParameter(Element element, InternalDefinition parameterDefinition)
    {
        return element.get_Parameter(parameterDefinition);
    }

    /// <summary>
    /// Gets a parameter from an element by name or ID
    /// </summary>
    private Parameter GetParameter(Element element, string parameterNameOrId)
    {
        return element.GetParameterByNameOrId(parameterNameOrId);
    }

    /// <summary>
    /// Gets a parameter value or null if parameter doesn't exist or has no value
    /// </summary>
    private string? GetParameterValueOrDefault(Element element, InternalDefinition parameterDefinition)
    {
        var parameter = GetParameter(element, parameterDefinition);
        if (parameter == null) return null;

        return parameter.GetParameterValueOrNull();
    }

    /// <summary>
    /// Gets a parameter value or null if parameter doesn't exist or has no value
    /// </summary>
    private string? GetParameterValueOrDefault(Element element, string parameterNameOrId)
    {
        var parameter = GetParameter(element, parameterNameOrId);
        if (parameter == null) return null;

        return parameter.GetParameterValueOrNull();
    }
}
