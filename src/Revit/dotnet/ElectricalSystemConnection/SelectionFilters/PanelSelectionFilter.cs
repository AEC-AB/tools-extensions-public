namespace ElectricalSystemConnection.SelectionFilters;

internal class PanelSelectionFilter(ElectricalSystemType electricalSystemType) : ISelectionFilter
{
    public bool AllowElement(Element elem)
    {
        if (!(elem is FamilyInstance familyInstance && familyInstance.MEPModel is ElectricalEquipment electricalEquipment)) return false;

        return true;
    }

    public bool AllowReference(Reference reference, XYZ position)
    {
        throw new System.NotImplementedException();
    }
}