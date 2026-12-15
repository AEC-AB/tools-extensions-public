namespace ElectricalSystemConnection.Managers;

internal class ConnectionManager(ElectricalSystemConnectionArgs args, UIDocument uiDocument, Phase phase)
{
    readonly ElementCollector _elementCollector = new ElementCollector();
    readonly GetParameterService _getParameterService = new GetParameterService();

    internal ConnectionsResult ConnectElements(IEnumerable<FamilyInstance> elements)
    {
        var connectionsResult = new ConnectionsResult();
        var connectorByElements = elements.GetConnectorsByElements(phase, args);
        var panelStatus = string.Empty;

        while (connectorByElements.HasUnconnectedConnectors())
        {
            var connectors = connectorByElements.GetConnectors().ToList();
            var panel = _elementCollector.GetPanel(args, uiDocument, GetRemainingConnectorsOrBatchSize(connectors.Count, args.BatchOfConnectors, panelStatus));

            connectorByElements.RemovePanelIfPresent(panel);

            var panelName = panel?.Name ?? "No panel";

            var panelConnectionResult = connectionsResult.Panels.FirstOrDefault(x => x.PanelName == panelName);

            if (panelConnectionResult is null)
            {
                panelConnectionResult = new PanelConnectionResult(panelName);
                connectionsResult.Panels.Add(panelConnectionResult);
            }

            connectorByElements.CalculateDistances(panel?.GetPoint() ?? XYZ.Zero);

            var numberOfConnectorsToConnect = panel?.GetRemainingNumberOfConnectors(args.BatchOfConnectors, connectors) ?? connectors.Count;

            if (numberOfConnectorsToConnect < 1)
            {
                panelStatus = $"Recent picked panel had {numberOfConnectorsToConnect} of empty systems! ";
                continue;
            }

            panelStatus = string.Empty;

            var connectorsToConnect = connectorByElements.PullConnectorsToConnect(numberOfConnectorsToConnect, args.ReconnectConnectors != ReconnectOptions.IgnoreElementsWithSystems);

            if (!connectorsToConnect.Any())
                break;

            ConnectAllToPanel(panelConnectionResult, connectorsToConnect, panel);
        }

        return connectionsResult;
    }

    string GetRemainingConnectorsOrBatchSize(int count, int batchOfConnectors, string panelStatus)
    {
        if (batchOfConnectors < 1)
            return $"Select panel to connect {count} connectors";

        var remaining = count < batchOfConnectors ? $"{count} of {count}" : $"{batchOfConnectors} of {count}";
        return $"{panelStatus}Select panel to connect {remaining} remaining connectors";
    }

    void ConnectAllToPanel(PanelConnectionResult panelConnectionResult, List<ConnectorDefinition> connectorDefinitions, FamilyInstance? panel)
    {
        var electricalSystems = new List<ElectricalSystem>();
        var count = connectorDefinitions.Count * 3;
        var allConnectorsToConnect = connectorDefinitions.ToList();
        var loops = 0;

        using var transaction = new Transaction(uiDocument.Document);
        transaction.Start("Connect");

        while (connectorDefinitions.Any())
        {
            if (loops > count)
                break;

            try
            {
                var electricalSystem = args.ReconnectConnectors != ReconnectOptions.CreateNewSystem ?
                    connectorDefinitions.Select(x => x.Connector).GetExistingSystem() : null;

                var pulledConnectorDefinitions = connectorDefinitions.PullGroupedConnectors(args.NumberOfElementsPerCircuit, electricalSystem).ToList();

                var connectorSet = new ConnectorSet();

                foreach (var connectorDefinition in pulledConnectorDefinitions)
                {
                    var connectionResult = new ConnectionResult(connectorDefinition);
                    panelConnectionResult.Connections.Add(connectionResult);

                    if (args.ReconnectConnectors == ReconnectOptions.CreateNewSystem && new List<Connector> { connectorDefinition.Connector }.GetExistingSystems() is { } existingSystemsToRemove)
                    {
                        foreach (var existingSystem in existingSystemsToRemove)
                        {
                            existingSystem.Remove(connectorDefinition.Connector.ToConnectorSet());

                            connectionResult.RemovedSystemName = existingSystem.CircuitNumber + " - " + existingSystem.LoadName;

                            if (existingSystem.IsEmpty)
                            {
                                existingSystem.Document.Delete(existingSystem.Id);
                                connectionResult.DeletedRemovedSystem = true;
                            }
                        }
                    }

                    if (electricalSystem is null)
                    {
                        electricalSystem = ElectricalSystem.Create(connectorDefinition.Connector, args.ElectricalSystemType.ToElectricalSystemType());
                        electricalSystems.Add(electricalSystem);
                        connectionResult.NewElectricalSystem = true;
                    }
                    else if (new List<Connector> { connectorDefinition.Connector }.GetExistingSystems() is { } systems)
                    {
                        var existingSystems = systems.ToList();

                        foreach (var existingSystem in existingSystems)
                        {
                            if (existingSystem.UniqueId.Equals(electricalSystem.UniqueId))
                                continue;

                            existingSystem.Remove(connectorDefinition.Connector.ToConnectorSet());
                        }

                        if (!existingSystems.Any(x => x.UniqueId.Equals(electricalSystem.UniqueId)))
                            connectorSet.Insert(connectorDefinition.Connector);
                    }
                    else
                        connectorSet.Insert(connectorDefinition.Connector);
                }

                if (electricalSystem is not null)
                {
                    electricalSystem.Add(connectorSet);

                    if (electricalSystem.BaseEquipment is null && args.PanelOption == PanelOption.KeepExsisting)
                    {
                        panel = _elementCollector.SelectPanel(uiDocument, $"Existing circuit was not connected to any circuit, select panel to connect the circuit {electricalSystem.LoadName}.", args.ElectricalSystemType.ToElectricalSystemType());
                        electricalSystem.SelectPanel(panel);
                        panelConnectionResult.PanelName = panel.Name;
                    }
                    else
                    {
                        if (!electricalSystems.Contains(electricalSystem))
                            electricalSystems.Add(electricalSystem);
                    }
                }
            }
            finally
            {
                loops++;
            }
        }

        transaction.Commit();

        if (panel is null || args.PanelOption == PanelOption.NoPanel) return;

        foreach (var electricalSystem in electricalSystems)
        {
            using var setPanelTransaction = new Transaction(panel.Document);
            setPanelTransaction.Start("Set panel");
            electricalSystem.SelectPanel(panel);
            setPanelTransaction.Commit();

            switch (args.AddIndexType)
            {
                case AddIndexType.DoNotAddIndex:
                    break;
                case AddIndexType.AddIndexToElement:
                    {
                        using var addIndexTransaction = new Transaction(panel.Document);
                        addIndexTransaction.Start("Add index");
                        AddIndexToCircuitElements(electricalSystem, panelConnectionResult, allConnectorsToConnect);
                        addIndexTransaction.Commit();
                        break;
                    }
                case AddIndexType.CombineCircuitNumbers:
                    {
                        using var addIndexTransaction = new Transaction(panel.Document);
                        addIndexTransaction.Start("Add index");
                        CombineCircuitNumbersAsIndex(panelConnectionResult, allConnectorsToConnect);
                        addIndexTransaction.Commit();
                        break;
                    }
                default:
                    throw new ArgumentOutOfRangeException();
            }

            UpdateSystemName(allConnectorsToConnect, panel);
        }
    }

    void UpdateSystemName(IEnumerable<ConnectorDefinition> allConnectorDefinitions, Element panel)
    {
        var systemCodeParameter = _getParameterService.GetParameter(panel, "MC System Code");
        var systemCode = systemCodeParameter?.GetParameterValueOrNull();

        if (string.IsNullOrEmpty(systemCode))
            return;

        var systemNameParameter = _getParameterService.GetParameter(panel, "MC System Name");
        var systemName = systemNameParameter?.GetParameterValueOrNull();

        using var transaction = new Transaction(panel.Document);
        transaction.Start("Update system name");

        foreach (var element in allConnectorDefinitions.GetDistinctListOfElements())
        {
            element.SetParameterIfEmpty(systemCodeParameter?.Definition, systemCode);
            element.SetParameterIfEmpty(systemNameParameter?.Definition, systemName);
        }

        transaction.Commit();
    }

    void CombineCircuitNumbersAsIndex(PanelConnectionResult panelConnectionResult, IEnumerable<ConnectorDefinition> allConnectorsToConnect)
    {
        var elementsToUpdate = allConnectorsToConnect.GetDistinctListOfElements();

        foreach (var element in elementsToUpdate)
        {
            var parameter = _getParameterService.GetParameter(element, args.IndexParameterName) ??
                throw new InvalidOperationException($"Parameter {args.IndexParameterName} not found on element {element.Id}");

#if R2020_OR_LESS
            var assignedElectricalSystems = element.MEPModel.ElectricalSystems.OfType<ElectricalSystem>();
#else
            var assignedElectricalSystems = element.MEPModel.GetElectricalSystems();
#endif

            var circuitNumbers = assignedElectricalSystems
                .Where(x => !string.IsNullOrWhiteSpace(x.CircuitNumber))
                .Select(assignedElectricalSystem => AddLeadingPrefix(assignedElectricalSystem.CircuitNumber)).OrderBy(x => x).ToList();

            var index = string.Join(args.IndexSeparator, circuitNumbers);
            parameter.SetValue(index, out var setParameterResult);

            panelConnectionResult.IndexesAdded.Add(new IndexAddedResult(element.Id, index, setParameterResult));
        }
    }

    string AddLeadingPrefix(string circuitNumber)
    {
        return int.TryParse(circuitNumber, out var number) ? number.ToString(args.IndexFormat) : circuitNumber;
    }

    void AddIndexToCircuitElements(MEPSystem electricalSystem, PanelConnectionResult panelConnectionResult, IEnumerable<ConnectorDefinition> allConnectorsToConnect)
    {
        var elementIndexMap = MapElementIndexes(electricalSystem.Elements);

        if (elementIndexMap.AnyDuplicates())
        {
            AskAndReplaceDuplicateIndexes(elementIndexMap, electricalSystem.Document, panelConnectionResult);
        }

        var elementsToMap = allConnectorsToConnect.GetDistinctListOfElements();

        foreach (var element in elementsToMap)
        {
            SetIndex(panelConnectionResult, element, elementIndexMap);
        }
    }

    void SetIndex(PanelConnectionResult panelConnectionResult, Element element, ElementIndexMap elementIndexMap)
    {
        var parameter = _getParameterService.GetParameter(element, args.IndexParameterName);
        if (parameter is null)
            throw new InvalidOperationException($"Parameter {args.IndexParameterName} not found on element {element.Id}");

        var value = parameter.GetParameterValueOrNull();

        if (int.TryParse(value, out var existingNumber) && existingNumber > 0)
            return;

        var nextIndex = elementIndexMap.GetNextIndex(args.FillIndexGaps);

        if (parameter.SetValue(nextIndex, out var setParameterResult))
            elementIndexMap.Add(element.Id, int.Parse(nextIndex));

        panelConnectionResult.IndexesAdded.Add(new IndexAddedResult(element.Id, nextIndex, setParameterResult));
    }

    void AskAndReplaceDuplicateIndexes(ElementIndexMap elementIndexMap, Document document, PanelConnectionResult panelConnectionResult)
    {
        var dialog = new TaskDialog("Adding indexes")
        {
            TitleAutoPrefix = false,
            MainInstruction = "Duplicate indexes found",
            MainContent = "Duplicate indexes found, do you want to replace them?"
        };
        dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Yes, renumber duplicates");
        dialog.AddCommandLink(TaskDialogCommandLinkId.CommandLink2, "No, but show me the details");
        dialog.CommonButtons = TaskDialogCommonButtons.Close;

        var result = dialog.Show();

        switch (result)
        {
            case TaskDialogResult.CommandLink2:
                {
                    var duplicate = elementIndexMap.GetDuplicateIndexes().ToList();

                    var messages = new List<string> { "Elements with duplicate indexes", "Index\tElementId" };

                    foreach (var group in duplicate)
                    {
                        var index = group.Key;
                        var allElementIds = group.Select(x => x.Key.GetValue()).ToList();

                        messages.AddRange(allElementIds.Select(elementId => $"{index}\t{elementId}"));
                    }

                    throw new OperationCanceledException(string.Join(Environment.NewLine, messages));
                }
            case TaskDialogResult.CommandLink1:
                elementIndexMap.GetDuplicateIndexes().ForEach(x =>
                {
                    var allElementIds = x.Select(y => y.Key).ToList();
                    var restOfElements = allElementIds.Skip(1).ToList();

                    foreach (var elementId in restOfElements)
                        if (!elementIndexMap.Remove(elementId))
                            throw new InvalidOperationException($"Could not remove element {elementId} from index map");

                    foreach (var elementId in restOfElements)
                    {
                        var element = document.GetElement(elementId);
                        var parameter = _getParameterService.GetParameter(element, args.IndexParameterName);
                        if (!parameter.SetValue(null))
                            throw new InvalidOperationException($"Could not set parameter value to null on element {elementId}");
                        SetIndex(panelConnectionResult, element, elementIndexMap);
                    }
                });

                break;
        }
    }

    ElementIndexMap MapElementIndexes(ElementSet electricalSystemElements)
    {
        var elementIndexMap = new ElementIndexMap(args.IndexFormat);

        foreach (var electricalSystemElement in electricalSystemElements)
        {
            if (electricalSystemElement is not Element element)
                continue;

            if (elementIndexMap.ContainsKey(element.Id))
                continue;

            var parameter = _getParameterService.GetParameter(element, args.IndexParameterName);
            if (parameter is null)
                continue;

            var value = parameter.GetParameterValueOrNull();

            if (!int.TryParse(value, out var index))
                continue;

            elementIndexMap.Add(element.Id, index);
        }

        return elementIndexMap;
    }
}