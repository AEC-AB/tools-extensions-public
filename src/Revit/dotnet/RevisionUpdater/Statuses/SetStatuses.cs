namespace RevisionUpdater.Statuses;

public record SetStatuses(InternalDefinition ParameterDefinition)
{
    private readonly Dictionary<string, SetStatus> _statuses = [];

    public void AddStatus(string buttonId, SetStatus status)
    {
        _statuses.Add(buttonId, status);
    }

    public SetStatus GetStatus(string buttonId)
    {
        return _statuses[buttonId];
    }

    internal IEnumerable<string> GetAllKeys()
    {
        return _statuses.Keys;
    }
}