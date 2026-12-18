using ElectricalSystemConnection.Helpers;
using ElectricalSystemConnection.Managers;
using ElectricalSystemConnection.SelectionFilters;
using System.Collections;
using Result = CW.Assistant.Extensions.Contracts.Result;

namespace ElectricalSystemConnection;

public class ElectricalSystemConnectionCommand : IRevitExtension<ElectricalSystemConnectionArgs>
{
    ConnectionManager? _connectionManager;

    public IExtensionResult Run(IRevitExtensionContext context, ElectricalSystemConnectionArgs args, CancellationToken cancellationToken)
    {
        var activeUiDocument = context.UIApplication.ActiveUIDocument ??
                               throw new InvalidOperationException("No active document");

        var document = activeUiDocument.Document;
        var phase = document.GetPhaseByNameOrLatest(args.PhaseName);
        _connectionManager = new ConnectionManager(args, activeUiDocument, phase);

        var selectedElements = GetElementsToConnect(activeUiDocument, args).ToList();

        using var transGroup = new TransactionGroup(document, "Electrical system connection");
        transGroup.Start();

        var connectionsResult = _connectionManager.ConnectElements(selectedElements);

        transGroup.Assimilate();

        activeUiDocument.Selection.SetElementIds(selectedElements.Select(x => x.Id).ToList());

        if (!connectionsResult.Panels.Any() || !connectionsResult.Panels.SelectMany(x => x.Connections).Any())
        {
            return Result.Text.Failed("No connections were made");
        }

        var details = connectionsResult.GetDetails();
        var message = connectionsResult.GetMessage();

        if (!string.IsNullOrEmpty(details))
        {
            message += Environment.NewLine + details;
        }

        return Result.Text.Succeeded(message);
    }

    private IEnumerable<FamilyInstance> GetElementsToConnect(UIDocument uIDocument, ElectricalSystemConnectionArgs args)
    {
        try
        {
            var selectionFilter = new SelectionFilter(args);
            var preSelectedElements = uIDocument.Selection.GetElementIds()
                .Select(id => uIDocument.Document.GetElement(id))
                .OfType<FamilyInstance>()
                .Where(x => selectionFilter.AllowElement(x))
                .ToList();

            if (preSelectedElements.Any())
            {
                var numberOfSelectedElements = preSelectedElements.Count;
                var ending = numberOfSelectedElements > 1 ? "s" : string.Empty;
                var dialog = new TaskDialog("Create electrical circuit")
                {
                    TitleAutoPrefix = false,
                    MainInstruction = $"Do you want to create circuit for the {numberOfSelectedElements} preselected element{ending}?",
                    MainContent = "Preselected elements will be used if you click Yes, if not you will be asked to select elements",
                    ExpandedContent = $"The preselected elements will be filtered by connectors of {args.ElectricalSystemType.ToString()} systems and other filters defined in the configuration of this macro",
                    AllowCancellation = true,
                    CommonButtons = TaskDialogCommonButtons.Yes | TaskDialogCommonButtons.No
                };

                var result = dialog.Show();

                if (result == TaskDialogResult.Yes)
                {
                    return preSelectedElements;
                }
            }

            var references = uIDocument.Selection.PickObjects(ObjectType.Element, selectionFilter, "Select elements to connect");
            return references.Select(r => uIDocument.Document.GetElement(r.ElementId)).OfType<FamilyInstance>();
        }
        catch (Autodesk.Revit.Exceptions.OperationCanceledException)
        {
            throw new OperationCanceledException("Select elements was aborted by user");
        }
    }

    static List<FamilyInstance>? GetGroupElements(IEnumerable elements)
    {
        var groups = elements.OfType<Group>().ToList();

        if (!groups.Any()) return
            null;

        var result = new List<FamilyInstance>();

        foreach (var group in groups)
        {
            var ids = group.GetMemberIds();
            var document = group.Document;

            foreach (var id in ids)
            {
                if (document.GetElement(id) is not FamilyInstance familyInstance)
                    continue;

                result.Add(familyInstance);
            }
        }

        return result;
    }
}