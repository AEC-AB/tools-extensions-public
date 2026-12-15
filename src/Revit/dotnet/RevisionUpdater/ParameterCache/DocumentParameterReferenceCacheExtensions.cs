namespace RevisionUpdater.ParameterCache;

public static class InternalDefinitionExtensions
{
#if R2022_OR_GREATER
    public static bool IsOfDataType(this InternalDefinition internalDefinition, ForgeTypeId parameterType)
    {
        return internalDefinition.GetDataType().Equals(parameterType);
    }
#else
    public static bool IsOfDataType(this InternalDefinition internalDefinition, ParameterType parameterType)
    {
        return internalDefinition.ParameterType.Equals(parameterType);
    }
#endif
}


public static class ParameterReferenceExtensions
{
#if R2022_OR_GREATER
    public static IEnumerable<ParameterReference> OfParameterType(this IEnumerable<ParameterReference> parameterReferences, params ForgeTypeId[] parameterTypes)
    {
        return parameterReferences.Where(param => parameterTypes.Any(type => param.InternalDefinition.IsOfDataType(type)));
    }
#else
    public static IEnumerable<ParameterReference> OfParameterType(this IEnumerable<ParameterReference> parameterReferences, params ParameterType[] parameterTypes)
    {
        return parameterReferences.Where(param => parameterTypes.Any(type => param.InternalDefinition.IsOfDataType(type)));
    }
#endif

    public static IEnumerable<ParameterReference> WhereCategoryIsModelCategory(this IEnumerable<ParameterReference> parameterReferences)
    {
        var modelCategories = ParameterReferenceCache.GetModelCategories();
        return parameterReferences.Where(param => param.CategoryNames.Any(category => modelCategories.Contains(category)));
    }
}

public static class DocumentParameterReferenceCacheExtensions
{
    public static IEnumerable<ParameterReference> GetParameterReferences(this Document document, bool collectNotBound = false)
    {
        return ParameterReferenceCache.Get(document, collectNotBound).GetParameterReferences();
    }

    public static DocumentParameterReferenceCache GetParameterReferenceCache(this Document document, bool collectNotBound = false)
    {
        return ParameterReferenceCache.Get(document, collectNotBound);
    }

    public static List<InternalDefinition>? GetInternalDefinitionsByName(this Document document, string parameterName)
    {
        var parameterDefinitionCache = document.GetParameterReferenceCache();

        if (parameterName.Contains('*'))
            return parameterDefinitionCache.GetByWildcardPattern(parameterName);

        return parameterDefinitionCache.GetInternalDefinitionsByName(parameterName);
    }

    public static InternalDefinition? GetInternalDefinitionById(this Document document, string parameterId)
    {
        return document.GetParameterReferenceCache().GetInternalDefinitionById(parameterId);
    }

    public static InternalDefinition? GetInternalDefinitionByIdOrName(this Document document, string parameterIdOrName)
    {
        var parts = parameterIdOrName.Split(';');
        var count = parts.Length;

        if (count > 1)
            return document.GetInternalDefinitionByIdOrName(parts[0], parts[1]);

        return document.GetInternalDefinitionByIdOrName(parameterIdOrName, parameterIdOrName);
    }

    public static InternalDefinition? GetInternalDefinitionByIdOrName(this Document document, string id, string name)
    {
        var cache = document.GetParameterReferenceCache();

        var internalDefinition = cache.GetInternalDefinitionById(id);

        if (internalDefinition is not null)
            return internalDefinition;

        var internalDefinitions = cache.GetInternalDefinitionsByName(name);
        return internalDefinitions?.FirstOrDefault();
    }

    public static InternalDefinition? GetInternalDefinitionByNameOrId(this Document document, string parameterIdOrName)
    {
        var parts = parameterIdOrName.Split(';');
        var count = parts.Length;

        if (count > 1)
            return document.GetInternalDefinitionByNameOrId(parts[0], parts[1]);

        return document.GetInternalDefinitionByNameOrId(parameterIdOrName, parameterIdOrName);
    }

    public static InternalDefinition? GetInternalDefinitionByNameOrId(this Document document, string id, string name)
    {
        var cache = document.GetParameterReferenceCache();

        var internalDefinitions = cache.GetInternalDefinitionsByName(id);

        if (internalDefinitions?.FirstOrDefault() is { } internalDefinition)
            return internalDefinition;

        return cache.GetInternalDefinitionById(name);
    }

    public static List<InternalDefinition>? GetInternalDefinitionsByIds(this Document document, List<string> parameterIds)
    {
        var allParameters = document.GetParameterReferenceCache();

        var result = new List<InternalDefinition>();

        foreach (var parameterId in parameterIds)
        {
            var parameter = GetInternalDefinitionById(allParameters, parameterId);
            if (parameter is not null)
                result.Add(parameter);
        }

        if (result.Count == 0)
            return null;

        return result;
    }

    public static InternalDefinition? GetInternalDefinitionByGuid(this Document document, Guid parameterGuid)
    {
        var allParameters = GetParameterReferenceCache(document);
        return GetBySharedParameterGuid(allParameters, parameterGuid);
    }

    public static InternalDefinition? GetInternalDefinitionByBuiltInParameter(this Document document, BuiltInParameter builtInParameter)
    {
        var allParameters = GetParameterReferenceCache(document);
        return GetByBuiltInParameter(allParameters, builtInParameter);
    }

    public static List<InternalDefinition>? GetInternalDefinitionsByName(this DocumentParameterReferenceCache documentParameterCache, string parameterName)
    {
        if (!documentParameterCache.ParameterMap.TryGetValue(parameterName, out var parameterReferences))
            return documentParameterCache.GetInternalDefinitionById(parameterName).ToListOrNull();

        return parameterReferences.Select(x => x.InternalDefinition).ToList();
    }

    public static InternalDefinition? GetInternalDefinitionById(this DocumentParameterReferenceCache documentParameterCache, string parameterReferenceId)
    {
        if (Guid.TryParse(parameterReferenceId, out var guid))
            return documentParameterCache.GetBySharedParameterGuid(guid);

        if (!long.TryParse(parameterReferenceId, out var id))
            return null;

        if (id < 0)
            return documentParameterCache.GetByBuiltInParameter((BuiltInParameter)id);

        return documentParameterCache.GetByParamerId(id);
    }

    public static InternalDefinition? GetByBuiltInParameter(this DocumentParameterReferenceCache documentParameterCache, BuiltInParameter builtInParameterId)
    {
        var item = documentParameterCache.GetParameterReferences()
            .FirstOrDefault(x => x.BuiltInParameterId == (int)builtInParameterId);
        return item?.InternalDefinition;
    }

    public static InternalDefinition? GetByParamerId(this DocumentParameterReferenceCache documentParameterCache, long id)
    {
        var item = documentParameterCache.GetParameterReferences()
            .FirstOrDefault(x => x.Id == id);
        return item?.InternalDefinition;

    }

    public static InternalDefinition? GetBySharedParameterGuid(this DocumentParameterReferenceCache documentParameterCache, Guid guid)
    {
        var item = documentParameterCache.GetParameterReferences()
            .FirstOrDefault(x => x.Guid == guid);
        return item?.InternalDefinition;
    }

    private static List<InternalDefinition>? GetByWildcardPattern(this DocumentParameterReferenceCache documentParameterCache, string parameterSearchPattern)
    {
        var parts = new List<string>();

        foreach (var part in parameterSearchPattern.Split('*'))
        {
            if (string.IsNullOrWhiteSpace(part))
                continue;
            parts.Add(part);
        }

        var startsWith = parts.First();

        var result = documentParameterCache.GetInternalDefinitionsStartsWith(startsWith).ToList();

        if (parts.Count == 1)
            return result;

        var endsWith = parts.Last();

        foreach (var part in documentParameterCache.GetInternalDefinitionsEndsWith(endsWith))
            AddIfNotAdded(result, part);

        if (parts.Count == 2)
            return result;

        parts.RemoveAt(0);
        parts.RemoveAt(parts.Count - 1);

        foreach (var part in parts)
        {
            foreach (var partInMiddle in documentParameterCache.GetInternalDefinitionsContains(part))
                AddIfNotAdded(result, partInMiddle);
        }

        if (result.Count == 0)
            return null;

        return result;
    }

    public static IEnumerable<InternalDefinition> GetInternalDefinitionsContains(this DocumentParameterReferenceCache documentParameterCache, string contains)
    {
        return documentParameterCache.ParameterMap
            .Where(x => x.Key.Contains(contains))
            .SelectMany(x => x.Value)
            .Select(x => x.InternalDefinition);
    }

    public static IEnumerable<InternalDefinition> GetInternalDefinitionsStartsWith(this DocumentParameterReferenceCache documentParameterCache, string startWith)
    {
        return documentParameterCache.ParameterMap
            .Where(x => x.Key.StartsWith(startWith))
            .SelectMany(x => x.Value)
            .Select(x => x.InternalDefinition);
    }

    public static IEnumerable<InternalDefinition> GetInternalDefinitionsEndsWith(this DocumentParameterReferenceCache document, string endWith)
    {
        return document.ParameterMap
            .Where(x => x.Key.EndsWith(endWith))
            .SelectMany(x => x.Value)
            .Select(x => x.InternalDefinition);
    }

    private static void AddIfNotAdded(List<InternalDefinition> result, InternalDefinition part)
    {
        if (result.Any(x => x.Id == part.Id))
            return;

        result.Add(part);
    }

    private static List<InternalDefinition>? ToListOrNull(this InternalDefinition? internalDefinition)
    {
        if (internalDefinition is null)
            return null;

        return [internalDefinition];
    }
}