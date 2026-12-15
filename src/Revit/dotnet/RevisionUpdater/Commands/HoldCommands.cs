using Autodesk.Revit.Attributes;
using RevisionUpdater.SelectionFilters;
using RevisionUpdater.Services;

namespace RevisionUpdater.Commands;

[Transaction(TransactionMode.Manual)]
public class AddHoldCommand : DocumentExternalCommand<AddHoldCommand>
{
    public static PushButtonData GetButtonData(string buttonId)
    {
        var buttonData = new PushButtonData(buttonId, "Add HOLD", AssemblyName, ClassName)
        {
            ToolTip = """
                Use this button to add the HOLD status to selected elements.
                """
        };
        AddAvailability(buttonData);
        return buttonData;
    }
    public override Autodesk.Revit.UI.Result Execute(Document document, ref string message, ElementSet elements)
    {
        using var transaction = new Transaction(document, "Add HOLD to elements");
        transaction.Start();

        RevisionUpdaterServices.GetService<HoldHandler>(document)
            .AddHold();

        transaction.Commit();

        return Autodesk.Revit.UI.Result.Succeeded;
    }
}

[Transaction(TransactionMode.Manual)]
public class RemoveHoldCommand : DocumentExternalCommand<RemoveHoldCommand>
{
    public static PushButtonData GetButtonData(string buttonId)
    {
        var buttonData = new PushButtonData(buttonId, "Remove HOLD", AssemblyName, ClassName)
        {
            ToolTip = """
                Use this button to remove the HOLD status from selected elements.
                """
        };
        AddAvailability(buttonData);
        return buttonData;
    }

    public override Autodesk.Revit.UI.Result Execute(Document document, ref string message, ElementSet elements)
    {
        using var transaction = new Transaction(document, "Remove HOLD on elements");
        transaction.Start();

        RevisionUpdaterServices.GetService<HoldHandler>(document)
            .RemoveHold();

        transaction.Commit();

        return Autodesk.Revit.UI.Result.Succeeded;
    }
}

public class HoldHandler(RevisionUpdaterContext context, RevisionUpdaterCommentsDialogHandler dialogHandler)
{
    private readonly RevisionUpdaterContext _context = context;
    private readonly UIDocument _uiDocument = new(context.Document);
    private readonly Definition _statusParameterDefinition = context.RegisterRevisionUpdaterArgs.StatusParameterDefinition;
    private readonly RevisionUpdaterCommentsDialogHandler _dialogHandler = dialogHandler;

    public void AddHold()
    {
        var selectedElements = ParameterSelectionFilter.GetSelection(_uiDocument, _statusParameterDefinition);

        foreach (var elementId in selectedElements)
        {
            using var element = _uiDocument.Document.GetElement(elementId);

            using var parameter = element.get_Parameter(_statusParameterDefinition);
            if (parameter is null)
                continue;

            if (parameter.IsReadOnly)
                continue;

            var currentValue = parameter.AsString();

            if (string.IsNullOrEmpty(currentValue))
                continue;

            if (currentValue.EndsWith("HOLD", StringComparison.OrdinalIgnoreCase))
                continue;

            parameter.Set(currentValue + "-HOLD");
        }
    }

    public void RemoveHold()
    {
        var selectedElements = ParameterSelectionFilter.GetSelection(_uiDocument, _statusParameterDefinition);

        foreach (var elementId in selectedElements)
        {
            using var element = _uiDocument.Document.GetElement(elementId);

            using var parameter = element.get_Parameter(_statusParameterDefinition);
            if (parameter is null)
                continue;

            if (parameter.IsReadOnly)
                continue;

            var currentValue = parameter.AsString();

            if (string.IsNullOrEmpty(currentValue))
                continue;

            if (currentValue.EndsWith("-HOLD", StringComparison.OrdinalIgnoreCase))
                parameter.Set(currentValue[..^5]);

            else if (currentValue.EndsWith("HOLD", StringComparison.OrdinalIgnoreCase))
                parameter.Set(currentValue[..^4]);
        }

        _dialogHandler.ShowDialog(_context.Document, [.. selectedElements], [], true);
    }
}
