namespace ElectricalSystemConnection.Models;

public class ConnectionsResult
{
    public List<PanelConnectionResult> Panels { get; set; } = new();

    public string GetMessage()
    {
        var messages = new List<string>();

        foreach (var panel in Panels)
        {
            messages.Add($"Panel {panel.PanelName}");

            var updateCount = panel.Connections.Count();
            messages.Add($"\tUpdated {updateCount} connections");

            var newSystem = panel.Connections.Where(x => x.NewElectricalSystem).ToList();
            if (newSystem.Any())
                messages.Add($"\tCreated {newSystem.Count} {GetSystemTypes(newSystem)} systems");

            var removedSystems = panel.Connections.Where(x => x.RemovedSystem).ToList();
            if (removedSystems.Any())
                messages.Add($"\tRemoved {removedSystems.Count} {GetSystemTypes(removedSystems)} systems"
                    + $"{Environment.NewLine}\t\t" + string.Join($"{Environment.NewLine}\t\t", removedSystems.Select(x => x.RemovedSystemName)));
        }

        return string.Join(Environment.NewLine, messages);
    }

    static string GetSystemTypes(IEnumerable<ConnectionResult> connectionResults)
    {
        var systemTypes = connectionResults.Select(x => x.ElectricalSystemType).Distinct();
        return string.Join(", ", systemTypes);
    }

    public string? GetDetails()
    {
        var messages = new List<string>();

        foreach (var panel in Panels)
        {
            var setParameterResults = panel.IndexesAdded
                .Where(x => x.SetParameterResult is not (SetParameterResult.OK or SetParameterResult.Unchanged))
                .GroupBy(x => x.SetParameterResult).ToList();

            if (!setParameterResults.Any())
                continue;

            messages.Add($"Index number for panel {panel.PanelName}");
            foreach (var parameterResult in setParameterResults)
            {
                messages.Add($"{parameterResult.Count()} indexes got the following result {parameterResult.Key}");
            }
        }

        if (!messages.Any())
            return null;

        return string.Join(Environment.NewLine, messages);
    }
}

public class PanelConnectionResult(string panelName)
{
    public string PanelName { get; set; } = panelName;

    public List<ConnectionResult> Connections { get; set; } = new();
    public List<IndexAddedResult> IndexesAdded { get; set; } = new();
}

public class ConnectionResult(ConnectorDefinition connectorDefinition)
{
    public int ConnectorId { get; } = connectorDefinition.Connector.Id;
    public ElectricalSystemType ElectricalSystemType { get; } = connectorDefinition.Connector.ElectricalSystemType;

    public bool NewElectricalSystem { get; set; }
    public string? RemovedSystemName { get; set; }
    public bool DeletedRemovedSystem { get; set; }
    public bool RemovedSystem => !string.IsNullOrEmpty(RemovedSystemName);
}