namespace ElectricalSystemConnection.Extensions;

public static class ElectricalSystemExtensions
{
    public static ElectricalSystem? GetExistingSystem(this IEnumerable<Connector> connectors)
    {
        var systems = connectors.GetExistingSystems();

        if (systems is null)
            return null;

        var electricalSystems = systems.ToList();
        return !electricalSystems.Any() ? null : electricalSystems.GroupBy(x => x.Elements.Size).OrderByDescending(x => x.Key).First().FirstOrDefault();
    }

    public static IEnumerable<ElectricalSystem>? GetExistingSystems(this IEnumerable<Connector> connectors)
    {
        var connectorSets = connectors.Where(x => !x.AllRefs.IsEmpty).Select(x => x.AllRefs);

        var systems = connectorSets.SelectMany(x => x.OfType<Connector>()).Select(x => x.Owner).OfType<ElectricalSystem>();

        var electricalSystems = systems.ToList();
        if (!electricalSystems.Any()) return null;

        var result = new List<ElectricalSystem>();

        foreach (var system in electricalSystems.Where(system => result.All(x => x.UniqueId != system.UniqueId)))
            result.Add(system);

        return result;
    }

    public static ConnectorsByRoomContainer GetConnectorsByElements(this IEnumerable<FamilyInstance> familyInstances, Phase phase, ElectricalSystemConnectionArgs args)
    {
        var document = phase.Document;

        var connectorsByRoom = new ConnectorsByRoomContainer();


        foreach (var familyInstance in familyInstances)
        {
            var connectors = familyInstance
                .GetConnectors(args.ElectricalSystemType.ToElectricalSystemType(), args.ConnectorDescription, args.ReconnectConnectors)
                .ToConnectorDefinitions();

            if (!connectors.Any())
                continue;

            var connectorByElement = new ConnectorsByElement(familyInstance);
            connectorByElement.AddConnectors(connectors);

            using var spatialElement = document.GetSpatial(connectorByElement.Origin, phase);
            connectorsByRoom.Add(spatialElement, connectorByElement);
        }

        return connectorsByRoom;
    }
}