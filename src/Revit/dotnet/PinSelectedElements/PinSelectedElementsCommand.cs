using System.Text;
using static PinSelectedElements.PinSelectedElementsArgs;

namespace PinSelectedElements;

public class PinSelectedElementsCommand : IRevitExtension<PinSelectedElementsArgs>
{
    public IExtensionResult Run(IRevitExtensionContext context, PinSelectedElementsArgs args, CancellationToken cancellationToken)
    {
        var document = context.UIApplication.ActiveUIDocument?.Document;

        if (document is null)
            return Result.Text.Failed("Revit has no active model open");

        // Create a transaction to modify the model
        using var transaction = new Transaction(document, "PinSelectedElements");
        transaction.Start();

        if (args.UseSelectedElements == false)
        {
            var selectedElements = context.UIApplication.ActiveUIDocument!.Selection.GetElementIds();
            if (selectedElements.Count == 0)
            {
                return Result.Text.Failed("No elements selected");
            }
            args.ElementsToPinCollector = new FilteredElementCollector(document, selectedElements);
        }

        var elementIds = args.ElementsToPinCollector.ToElementIds();

        var output = new StringBuilder();
        output.AppendLine($"Mode: {args.Mode}");
        output.AppendLine($"Model: {document.Title}");
        output.AppendLine($"Element count: {elementIds.Count}");
        output.AppendLine("Id\tName\tFrom\tTo\tMessage");

        var updatedElements = 0;
        var failedElements = 0;
        var unchangedElements = 0;
        foreach (var elementId in elementIds)
        {
            using var element = document.GetElement(elementId);

            var result = TrySetPinned(element, args.Mode, output);
            if (result.Success)
            {
                if (result.WasChanged)
                    updatedElements++;
                else
                    unchangedElements++;
            }
            else
            {
                failedElements++;
            }
        }

        output.AppendLine();
        output.AppendLine();
        output.AppendLine($"Updated: {updatedElements}");
        output.AppendLine($"Failed: {failedElements}");
        output.AppendLine($"Unchanged: {unchangedElements}");

        var transactionResult = transaction.Commit();
        if (transactionResult != TransactionStatus.Committed)
        {
            output.AppendLine();
            output.AppendLine();
            output.AppendLine($"Transaction failed: {transactionResult}");
            return Result.Text.Failed(output.ToString());
        }

        // Return a result with the message
        return Result.Text.Succeeded(output.ToString());
    }

    public record PinResult(bool Success, bool WasChanged, string? Message);
    private static PinResult TrySetPinned(Element element, PinMode pinMode, StringBuilder output)
    {
        var from = false;
        var to = false;
        try
        {

            from = element.Pinned;
            to = GetNewState(element, pinMode, to);
            if (from == to)
                return new(true, false, null);

            element.Pinned = to;
            return new(true, true, null);
        }
        catch (Exception exception)
        {
            output.AppendFormat("{0}\t{1}\t{2}\t{3}\t{4}\n", element.Id, element.Name, element.Pinned, element.Pinned, exception.Message);
            return new(false, false, exception.Message);
        }
    }

    private static bool GetNewState(Element element, PinMode pinMode, bool to)
    {
        switch (pinMode)
        {
            case PinMode.Pin:
                to = true;
                break;
            case PinMode.Unpin:
                to = false;
                break;
            case PinMode.Invert:
                to = !element.Pinned;
                break;
        }

        return to;
    }
}