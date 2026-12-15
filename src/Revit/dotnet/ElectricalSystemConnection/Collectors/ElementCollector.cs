using ElectricalSystemConnection.Helpers;
using ElectricalSystemConnection.SelectionFilters;
using ElectricalSystemConnection.Updaters;

namespace ElectricalSystemConnection.Collectors;

public class ElementCollector
{
    readonly RevitUiHelper _revitUiHelper = new();

    public FamilyInstance? GetPanel(ElectricalSystemConnectionArgs args, UIDocument activeUiDocument, string statusPromt)
    {
        switch (args.PanelOption)
        {
            case PanelOption.SelectPanel:
                return SelectPanel(activeUiDocument, statusPromt, args.ElectricalSystemType.ToElectricalSystemType());
            case PanelOption.PlacePanel:

                if (args.PanelToPlace is null)
                    throw new InvalidOperationException("Place panel was selected, but no panel name was specified");

                return PlacePanel(activeUiDocument, activeUiDocument.Document.CollectPanelType(args.PanelToPlace), statusPromt, args.DefaultHeight);
            default:
                return null;
        }
    }

    public FamilyInstance SelectPanel(UIDocument uIDocument, string statusPromt, ElectricalSystemType electricalSystemType)
    {
        try
        {
            var reference = uIDocument.Selection.PickObject(ObjectType.Element, new PanelSelectionFilter(electricalSystemType), statusPromt);
            var familyInstance = uIDocument.Document.GetElement(reference.ElementId) as FamilyInstance;

            return familyInstance ??
                   throw new InvalidOperationException("Selected panel was not a family instance");
        }
        catch
        {
            throw new OperationCanceledException("Select panel was aborted by user");
        }
    }

    public FamilyInstance PlacePanel(UIDocument activeUiDocument, FamilySymbol familySymbol, string statusPromt, double height)
    {
        var updater = new PlacePanelUpdater(activeUiDocument.Application.ActiveAddInId);
        UpdaterRegistry.RegisterUpdater(updater, activeUiDocument.Document, false);

        UpdaterRegistry.AddTrigger(updater.GetUpdaterId(), new ElementCategoryFilter(BuiltInCategory.OST_ElectricalEquipment), Element.GetChangeTypeElementAddition());
        _revitUiHelper.SetStatusText(statusPromt.Replace("Select", "Place"));
        try
        {
            activeUiDocument.PromptForFamilyInstancePlacement(familySymbol);
        }
        catch
        {
            if (updater.Panels.Count() < 1)
                throw new OperationCanceledException("Place panel was aborted by user");

        }
        finally
        {
            UpdaterRegistry.RemoveAllTriggers(updater.GetUpdaterId());
            UpdaterRegistry.UnregisterUpdater(updater.GetUpdaterId(), activeUiDocument.Document);
        }

        var panel = updater.Panels.FirstOrDefault();

        if (panel.get_Parameter(BuiltInParameter.INSTANCE_FREE_HOST_OFFSET_PARAM) is Parameter offset)
        {
            using var transaction = new Transaction(panel.Document, "Set height");
            transaction.Start();

            offset.Set(height / 304.8);

            transaction.Commit();
        }

        return panel;
    }
}