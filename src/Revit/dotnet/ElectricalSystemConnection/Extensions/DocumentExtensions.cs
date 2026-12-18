namespace ElectricalSystemConnection.Extensions;

public static class DocumentExtensions
{
    public static FamilySymbol CollectPanelType(this Document document, string panelToPlace)
    {
        var collector = new FilteredElementCollector(document).OfCategory(BuiltInCategory.OST_ElectricalEquipment).WherePasses(CreatePanelTypeElementFilter(panelToPlace));

        return (FamilySymbol)collector.FirstElement();
    }

    static ElementFilter CreatePanelTypeElementFilter(string panelToPlace)
    {
        var parameterId = new ElementId(BuiltInParameter.ALL_MODEL_TYPE_NAME);

#if R2022_OR_LESS
        var rule = ParameterFilterRuleFactory.CreateEqualsRule(parameterId, panelToPlace, false);
#else
        var rule = ParameterFilterRuleFactory.CreateEqualsRule(parameterId, panelToPlace);

#endif
        return new ElementParameterFilter(rule);
    }
}