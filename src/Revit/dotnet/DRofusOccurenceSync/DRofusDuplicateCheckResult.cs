using dRofusClient.Occurrences;

namespace DRofusOccurenceSync;

public record DRofusOccurencSyncResult(ElementId ElementId, int OccurenceId, Occurence? DRofusItem)
{
    public bool Failed { get; set; }
    public string? Message { get; set; }
    public bool Updated { get; set; }
    public Dictionary<string, string?> Properties { get; } = [];
}