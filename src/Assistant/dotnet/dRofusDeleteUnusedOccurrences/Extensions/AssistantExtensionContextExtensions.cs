using dRofusDeleteUnusedOccurrences.Exceptions;

namespace dRofusDeleteUnusedOccurrences.Extensions;

public static class AssistantExtensionContextExtensions
{
    public static string GetModelName(this IAssistantExtensionContext context)
    {
        var modelName = context.GetVariableValue("modelName");

        if (string.IsNullOrEmpty(modelName))
            throw new FailedException("Model name was not set in variables, please run dRofusGetOccurenceIds extension in Revit first!");

        return modelName;
    }

    public static List<int> GetElementIds(this IAssistantExtensionContext context)
    {
        var elementIds = context.GetVariableValue("elementIds");

        if (string.IsNullOrEmpty(elementIds))
            throw new FailedException("Element ids were not set in variables, please run dRofusGetOccurenceIds extension in Revit first!");

        return elementIds.TrimStart('[').TrimEnd(']').Split(',').Select(int.Parse).ToList();
    }
}