namespace ElectricalSystemConnection.Models;

public class ConnectorsByRoomContainer
{
    Dictionary<ElementId, SpatialContainer> SpatialContainers { get; } = new();

    public void Add(SpatialElement? spatialElement, ConnectorsByElement connectorsByElement)
    {
        var spatialElementId = spatialElement?.Id ?? ElementId.InvalidElementId;

        if (SpatialContainers.TryGetValue(spatialElementId, out var roomContainer))
            roomContainer.AddElement(connectorsByElement);
        else
        {
            var origin = spatialElement?.GetPoint() ?? XYZ.Zero;
            var spatialContainer = new SpatialContainer(spatialElementId, origin);
            spatialContainer.AddElement(connectorsByElement);
            SpatialContainers.Add(spatialElementId, spatialContainer);
        }
    }

    public bool HasUnconnectedConnectors()
    {
        var unConnectedConnectors = SpatialContainers.Values.SelectMany(x => x.GetConnectors()).Where(x => !x.IsConnected());
        return unConnectedConnectors.Any();
    }

    public IEnumerable<ConnectorDefinition> GetConnectors()
    {
        return SpatialContainers.SelectMany(x => x.Value.GetConnectors());
    }

    public void CalculateDistances(XYZ point)
    {
        foreach (var roomContainersValue in SpatialContainers.Values)
        {
            roomContainersValue.CalculateDistance(point);
        }
    }

    public List<ConnectorDefinition> PullConnectorsToConnect(int numberOfConnectorsToConnect, bool includeConnected)
    {
        var result = new List<ConnectorDefinition>();
        var spatialContainers = SpatialContainers.Select(x => x.Value).OrderBy(x => x.Distance);

        foreach (var spatialContainer in spatialContainers)
        {
            var sortedElements = spatialContainer.GetSortedElements().ToList();

            var unConnectedConnectors = sortedElements.SelectMany(x => x.Connectors).Where(x => !x.IsConnected() || includeConnected);

            foreach (var connectorDefinition in unConnectedConnectors)
            {
                if (result.Count() >= numberOfConnectorsToConnect)
                    return result;

                result.Add(connectorDefinition);
            }
        }

        return result;
    }

    public void RemovePanelIfPresent(FamilyInstance? panel)
    {
        if (panel is null)
            return;

        foreach (var spatialContainer in SpatialContainers.Values)
        {
            spatialContainer.RemovePanelIfPresent(panel);
        }
    }
}