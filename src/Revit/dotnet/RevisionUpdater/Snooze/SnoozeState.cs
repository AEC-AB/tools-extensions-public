namespace RevisionUpdater.Snooze;

public record SnoozeState()
{
    public List<string> ElementUniqueIds { get; } = [];

    public void AddRange(IEnumerable<string> elementUniqueIds)
    {
        foreach (var elementUniqueId in elementUniqueIds)
            if (!ElementUniqueIds.Contains(elementUniqueId))
                ElementUniqueIds.Add(elementUniqueId);
    }

    public IReadOnlyCollection<string> GetElementUniqueIds() => ElementUniqueIds;
}