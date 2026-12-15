namespace ElectricalSystemConnection.Extensions;

public static class ConnectorDefinitionExtensions
{
    public static IEnumerable<FamilyInstance> GetDistinctListOfElements(this IEnumerable<ConnectorDefinition> connectors)
    {
        var result = new Dictionary<ElementId, FamilyInstance>();

        foreach (var element in connectors.Select(x => x.Connector.Owner))
        {
            if (element is not FamilyInstance familyInstance)
                continue;

            if (result.ContainsKey(familyInstance.Id))
                continue;

            result.Add(familyInstance.Id, familyInstance);
        }

        return result.Values;
    }

    public static IEnumerable<ConnectorDefinition> PullGroupedConnectors(this List<ConnectorDefinition> connectors, int numberOfConnectorsToPull, ElectricalSystem? existingElectricalSystem)
    {
        if (existingElectricalSystem != null)
        {
            var connectorsInExistingSystem = existingElectricalSystem.ConnectorManager.Connectors.OfType<Connector>().ToList();

            foreach (var connector in connectors)
                connector.ExistInSystem = connectorsInExistingSystem.Any(x => connector.Equals(x));

            var numberOfConnectors = connectorsInExistingSystem.Count();

            if (existingElectricalSystem.BaseEquipment != null)
                --numberOfConnectors;

            foreach (var item in connectors.Where(connector => connector.ExistInSystem))
                connectors.Remove(item);

            numberOfConnectorsToPull -= numberOfConnectors;

            if (numberOfConnectorsToPull < 1)
                return new List<ConnectorDefinition>();
        }
        else
        {
            connectors.ForEach(connector => connector.ExistInSystem = false);
        }

        return GetUnConnectedConnectors(connectors, numberOfConnectorsToPull);
    }

    static IEnumerable<ConnectorDefinition> GetUnConnectedConnectors(List<ConnectorDefinition> connectors, int numberOfConnectorsToPull)
    {
        var collection = new List<ConnectorDefinition>();

        foreach (var item in connectors)
        {
            if (collection.Count >= numberOfConnectorsToPull)
                break;

            collection.Add(item);
        }

        foreach (var connectorDefinition in collection)
        {
            connectors.Remove(connectorDefinition);
        }

        return collection;
    }
}