
namespace RevisionUpdater.Statuses;

public record SetStatus(string Value, string ToolTip)
{
    public static List<SetStatus> ToList(Dictionary<string, string> statusValuesMap)
    {
        var statuses = new List<SetStatus>();
        foreach (var status in statusValuesMap)
        {
            var setStatus = new SetStatus(status.Key, status.Value);
            statuses.Add(setStatus);
        }
        return statuses;
    }
}
