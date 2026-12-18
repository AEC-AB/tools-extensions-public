namespace ElectricalSystemConnection.Models;

public class SpatialContainer(ElementId roomId, XYZ? roomOrigin)
{
    public ElementId Id { get; } = roomId;

    public XYZ? Origin { get; } = roomOrigin;

    List<ConnectorsByElement> ConnectorByElements { get; } = new();

    public void AddElement(ConnectorsByElement connectorsByElement)
    {
        ConnectorByElements.Add(connectorsByElement);
    }

    public IEnumerable<ConnectorDefinition> GetConnectors()
    {
        return ConnectorByElements.SelectMany(x => x.Connectors);
    }

    public double DistanceTo(XYZ point)
    {
        if (Origin is null)
            return double.MaxValue;

        return Origin.DistanceTo(point);
    }

    public void CalculateDistance(XYZ point)
    {
        Distance = DistanceTo(point);
        ConnectorByElements.ForEach(x => x.CalculateSpatialDistance(Origin ?? point));
    }

    public double Distance { get; set; }

    public IEnumerable<ConnectorsByElement> GetSortedElements()
    {
        return ConnectorByElements.OrderBy(x => x.GetSpatialDistance());
    }

    public void RemovePanelIfPresent(FamilyInstance panel)
    {
        var element = ConnectorByElements.FirstOrDefault(x => x.ElementId == panel.Id);
        if (element is not null)
            ConnectorByElements.Remove(element);
    }
}