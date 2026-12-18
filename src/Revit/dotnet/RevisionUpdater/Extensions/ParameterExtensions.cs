namespace RevisionUpdater.Extensions;

public static class ParameterExtensions
{
    public static ElementId? GetParameterIdByNameOrId(this Document document, string nameOrId)
    {
        if (Guid.TryParse(nameOrId, out Guid parameterGuid))
            return GetInternalDefinitionByGuid(document, parameterGuid);

        if (long.TryParse(nameOrId, out long parameterId))
            return GetInternalDefinitionById(document, parameterId);

        return document.GetDefinitionByName(nameOrId);
    }

    public static ElementId? GetDefinitionByName(this Document document, string parameterName)
    {
        if (TryParseBuiltInParameter(parameterName, out var bip))
            return new ElementId(bip);

        var iterator = document.ParameterBindings.ForwardIterator();
        while (iterator.MoveNext())
        {
            if (iterator.Key.Name == parameterName)
                return ((InternalDefinition)iterator.Key).Id;
        }

        return null;
    }

    private static ElementId? GetInternalDefinitionByGuid(Document document, Guid parameterId)
    {
        return SharedParameterElement.Lookup(document, parameterId)?.GetDefinition().Id;
    }

    private static ElementId? GetInternalDefinitionById(Document document, long parameterId)
    {
        if (TryParseBuiltInParameter(parameterId.ToString(), out var bip))
        {
            return new ElementId(bip);
        }

        var iter = document.ParameterBindings.ForwardIterator();
        while (iter.MoveNext())
        {
            if (iter.Key is InternalDefinition internalDefinition)
            {
                if (internalDefinition.Id.ToLong() == parameterId)
                {
                    return internalDefinition.Id;
                }
            }
        }

        return null;
    }

    private static bool TryParseBuiltInParameter(string parameterId, out BuiltInParameter bip)
    {
        if (Enum.TryParse(parameterId, out BuiltInParameter parsedBip) &&
            Enum.IsDefined(typeof(BuiltInParameter), parsedBip))
        {
            bip = parsedBip;
            return true;
        }

        bip = BuiltInParameter.INVALID;
        return false;
    }
}