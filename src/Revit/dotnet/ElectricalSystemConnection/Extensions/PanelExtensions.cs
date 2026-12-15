namespace ElectricalSystemConnection.Extensions;

public static class PanelExtensions
{
    public static int GetRemainingNumberOfConnectors(this FamilyInstance panel, int batchOfConnectors,  IReadOnlyCollection<ConnectorDefinition> connectorDefinitions)
    {
        if (batchOfConnectors < 1)
            return connectorDefinitions.Count;

#if R2020_OR_LESS
            if ((panel.MEPModel?.ElectricalSystems?.OfType<ElectricalSystem>().ToList() is not { } electricalSystemSet))

#else
        if (panel.MEPModel?.GetElectricalSystems() is not { } electricalSystemSet)
#endif
            return batchOfConnectors;

        var numberToSubtract = electricalSystemSet.Count - ReplacementSystems(electricalSystemSet, connectorDefinitions);

        return batchOfConnectors - numberToSubtract;
    }

    static int ReplacementSystems(IEnumerable<ElectricalSystem> electricalSystemSet, IReadOnlyCollection<ConnectorDefinition> connectorDefinitions)
    {
        var count = 0;

        foreach (var electricalSystem in electricalSystemSet)
        {
            foreach (Connector connector in electricalSystem.ConnectorManager.Connectors)
            {
                if (connectorDefinitions.Any(x => x.Equals(connector)))
                    count++;
            }
        }

        return count;
    }
}