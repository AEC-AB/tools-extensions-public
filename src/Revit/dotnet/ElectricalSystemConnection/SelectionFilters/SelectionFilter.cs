namespace ElectricalSystemConnection.SelectionFilters;

internal class SelectionFilter(ElectricalSystemConnectionArgs args) : ISelectionFilter
{
    public bool AllowElement(Element element)
    {
        if (element is not FamilyInstance familyInstance)
            return false;

        if (familyInstance.MEPModel is not {} _)
            return false;

        if (args.NameContains is {} nameContains)
            if (!familyInstance.Name.ToLower().Contains(nameContains.ToLower()))
                return false;

        if (!ElementPassesParameterFilter(element, args.ParameterFilters))
            return false;

        var connectors = familyInstance.GetConnectors(args.ElectricalSystemType.ToElectricalSystemType(), args.ConnectorDescription, args.ReconnectConnectors);

        if (!connectors.Any())
            return false;

        if (args.ElectricalSystemType.Equals(ElectricalSystemType.PowerCircuit) && !ConnectorHasCorrectVoltageAndPhase(familyInstance))
            return false;

        return true;
    }

    bool ElementPassesParameterFilter(Element element, Dictionary<string, string> parameterFilters)
    {
        if (!parameterFilters.Any())
            return true;

        foreach (var parameterFilter in parameterFilters)
        {
            if (element.GetParameterByNameOrId(parameterFilter.Key) is not { } parameter)
                return false;

            var value = parameter.GetParameterValueOrNull();

            if (value is null)
                return false;

            if (!parameterFilter.Value.Equals(value))
                return false;
        }

        return true;
    }

    bool ConnectorHasCorrectVoltageAndPhase(Element familyInstance)
    {
        if (familyInstance.get_Parameter(BuiltInParameter.RBS_ELECTRICAL_DATA) is not { } electricalDataParameter)
            return false;

        var value = electricalDataParameter.AsString();

        if (args.Voltage is {} voltage)
            if (!value.Contains(voltage))
                return false;

        if (args.Phases > 0)
            if (!value.Contains($"/{args.Phases}"))
                return false;

        return true;
    }


    public bool AllowReference(Reference reference, XYZ position)
    {
        throw new System.NotImplementedException();
    }
}