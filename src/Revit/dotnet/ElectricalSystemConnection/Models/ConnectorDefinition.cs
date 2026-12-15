namespace ElectricalSystemConnection.Models;

public class ConnectorDefinition(Connector connector) : IEquatable<Connector>
{
    public Connector Connector { get; } = connector;

    public bool ExistInSystem { get; set; }

    public bool Equals(Connector other)
    {
        if (other is null)
            return false;

        if (Connector.Owner?.Id != other.Owner.Id)
            return false;

        if (Connector.Id != other.Id)
            return false;

        return true;
    }

    public int GetConnectorId()
    {
        return Connector.Id;
    }

    internal bool IsConnected()
    {
        return !Connector.AllRefs.IsEmpty;
    }
}

public class ConnectorsByElement(FamilyInstance element)
{
    public XYZ Origin { get; set; } = element.GetPoint();
    public ElementId ElementId { get; } = element.Id;

    public List<ConnectorDefinition> Connectors { get; } = new List<ConnectorDefinition>();
    double? DistanceToSpatial { get; set; }

    public void CalculateSpatialDistance(XYZ spatialOrigin)
    {
        if (spatialOrigin is null)
        {
            DistanceToSpatial = null;
            return;
        }

        DistanceToSpatial = Origin.DistanceTo(spatialOrigin);
    }

    public double GetSpatialDistance()
    {
        return DistanceToSpatial ?? double.MaxValue;
    }

    public void AddConnectors(IEnumerable<ConnectorDefinition> connectors)
    {
        Connectors.AddRange(connectors);
    }

    public bool IsConnected()
    {
        return Connectors.All(x => x.IsConnected());
    }
}