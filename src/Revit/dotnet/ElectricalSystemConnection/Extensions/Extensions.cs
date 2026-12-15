namespace ElectricalSystemConnection.Extensions;

public static class ElementSetExtensions
{
    public static IEnumerable<Element> ToList(this ElementSet elementSet)
    {
        var list = new List<Element>();

        foreach (Element element in elementSet)
        {
            list.Add(element);
        }

        return list;
    }

    public static IEnumerable<Connector> ToList(this ConnectorSet connectorSet)
    {
        var list = new List<Connector>();

        foreach (Connector element in connectorSet)
        {
            list.Add(element);
        }

        return list;
    }

    public static IEnumerable<Element> ToList(this IList<Reference> references, Document document)
    {
        var list = new List<Element>();

        foreach (var reference in references)
        {
            if (!(document.GetElement(reference.ElementId) is { } element)) continue;

            list.Add(element);
        }

        return list;
    }

    public static IEnumerable<Connector> GetConnectors(this FamilyInstance element, ElectricalSystemType electricalSystemType,
        string? connectorDescription, ReconnectOptions reconnectOptions)
    {
        return element.MEPModel?.ConnectorManager?.Connectors is not { } connectorSet ?
            new List<Connector>() :
            connectorSet.OfType<Connector>()
                .Where(connector => connector.ConnectorPasses(electricalSystemType, connectorDescription, reconnectOptions));
    }

    public static List<ConnectorDefinition> ToConnectorDefinitions(this IEnumerable<Connector> connectors)
    {
        return connectors.Select(x => new ConnectorDefinition(x)).ToList();
    }

    static bool ConnectorPasses(this Connector connector, ElectricalSystemType electricalSystemType, string? connectorDescription, ReconnectOptions reconnectOptions)
    {
        if (connectorDescription is {} _ && !connector.Description.ToLower().Contains(connectorDescription.ToLower()))
            return false;

        if (!(connector.Domain == Domain.DomainElectrical && connector.ElectricalSystemType == electricalSystemType))
            return false;

        return reconnectOptions != ReconnectOptions.IgnoreElementsWithSystems || connector.AllRefs.IsEmpty;
    }

    public static SpatialElement GetSpatial(this Document document, XYZ point, Phase phase)
    {
        var space = document.GetSpaceAtPoint(point, phase);

        if (space is null)
            return document.GetRoomAtPoint(point, phase);

        return space;
    }

    public static XYZ GetPoint(this Element element)
    {
        switch (element.Location)
        {
            case LocationPoint locationPoint:
                return locationPoint.Point;
            case LocationCurve locationCurve:
                return locationCurve.Curve.GetEndPoint(0);
        }

        var boundingBox = element.get_BoundingBox(null);
        return boundingBox.Min + (boundingBox.Max - boundingBox.Min) / 2;
    }

    public static ConnectorSet ToConnectorSet(this Connector connector)
    {
        var connectorSet = new ConnectorSet();

        connectorSet.Insert(connector);

        return connectorSet;
    }
}