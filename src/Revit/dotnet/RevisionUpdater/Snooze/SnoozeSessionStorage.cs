using RevisionUpdater.Storage;

namespace RevisionUpdater.Snooze;

public class SnoozeSessionStorage(Document document) : RevitSessionStorageBase<SnoozeState>(document)
{
    protected override SnoozeState CreateDefaultInstance() => new();

    public void AddElements(IEnumerable<string> elementUniqueIds)
    {
        var snoozeState = GetOrCreate();

        foreach (var elementUniqueId in elementUniqueIds)
            if (!snoozeState.ElementUniqueIds.Contains(elementUniqueId))
                snoozeState.ElementUniqueIds.Add(elementUniqueId);

        Save(snoozeState);
    }

    public IReadOnlyCollection<string>? GetElements()
    {
        return Get()?.GetElementUniqueIds();
    }
}