namespace RevisionUpdater.ParameterCache;

public record DocumentParameterReferenceCache
{
    public DateTime Created { get; } = DateTime.Now;
    public required int DocumentHash { get; init; }
    public required Dictionary<string, HashSet<ParameterReference>> ParameterMap { get; init; }
    public IEnumerable<ParameterReference> GetParameterReferences() => ParameterMap.SelectMany(x => x.Value);


    public ParameterReference? Get(ElementId internalDefinitionId)
    {
        return ParameterMap.Values
            .SelectMany(x => x)
            .FirstOrDefault(x => x.InternalDefinition.Id == internalDefinitionId);
    }

    internal IEnumerable<string> GetParameterNames()
    {
        return ParameterMap.Keys;
    }
}