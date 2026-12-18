using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using CW.Assistant.Extensions.Revit;
using CW.Assistant.Extensions.Contracts;

namespace SetWorkset
{
    public class SetWorksetCommand : IRevitExtension<SetWorksetArgs>
    {
        private readonly List<string> _warnings = new List<string>();

        public IExtensionResult Run(IRevitExtensionContext context, SetWorksetArgs args, CancellationToken cancellationToken)
        {
            var document = context.UIApplication.ActiveUIDocument?.Document;

            if (document == null)
            {
                return Result.Text.Failed("No active document found");
            }

            if (!document.IsWorkshared)
            {
                return Result.Text.Failed("Document is not workshared");
            }

            if (string.IsNullOrWhiteSpace(args.WorksetName))
            {
                return Result.Text.Failed("Workset name is not filled out");
            }

            try
            {
                using var transaction = new Transaction(document, "SetWorkset Command");
                transaction.Start();

                var workset = GetWorkset(document, args) ?? Workset.Create(document, args.WorksetName!);

                // Get elements from selection set
                var uiDocument = context.UIApplication.ActiveUIDocument!;
                var selectedIds = uiDocument.Selection.GetElementIds();

                foreach (var elementId in selectedIds)
                {
                    var element = document.GetElement(elementId);
                    if (element != null)
                    {
                        SetWorkset(workset.Id.IntegerValue, element);
                    }
                }

                transaction.Commit();

                var message = _warnings.Any()
                    ? $"Completed with warnings:\n{string.Join(Environment.NewLine, _warnings)}"
                    : "Workset set successfully";

                return Result.Text.Succeeded(message);
            }
            catch (Exception exception)
            {
                return Result.Text.Failed($"Error: {exception.Message}");
            }
        }

        private void SetWorkset(int worksetId, Element element)
        {
            if (ElementIsOwnedBySomoneElse(element, out var owner))
            {
                Warn($"Element {element.Id} was skipped, it's checked out to {owner}");
                return;
            }

            var parameter = element.get_Parameter(BuiltInParameter.ELEM_PARTITION_PARAM);
            var value = parameter.AsInteger();

            if (value.Equals(worksetId))
                return;

            if (parameter.IsReadOnly)
            {
                Warn($"Workset parameter is readonly for {element.Id}");
            }

            parameter.Set(worksetId);
        }

        private bool ElementIsOwnedBySomoneElse(Element element, out string owner)
        {
            var status = WorksharingUtils.GetCheckoutStatus(element.Document, element.Id, out owner);

            if (status != CheckoutStatus.OwnedByOtherUser)
                return false;

            return true;
        }

        private void Warn(string message)
        {
            _warnings.Add(message);
        }

        private Workset? GetWorkset(Document document, SetWorksetArgs args)
        {
            using var worksets = new FilteredWorksetCollector(document).OfKind(WorksetKind.UserWorkset);

            using var worksetEnumerator = worksets.GetEnumerator();
            while (worksetEnumerator.MoveNext())
            {
                var workset = worksetEnumerator.Current;

                if (workset.Name.Equals(args.WorksetName))
                    return workset;
            }

            return null;
        }
    }
}
