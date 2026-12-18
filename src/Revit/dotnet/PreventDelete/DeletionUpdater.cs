using System;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace PreventDelete
{
    internal class DeletionUpdater(UpdaterId updaterId, TaskDialog td) : IUpdater
    {
        private FailureDefinitionId _failureId = new FailureDefinitionId(new Guid("3675978B-DBD9-4B83-8C6F-B86848556468"));

        public void Execute(UpdaterData data)
        {
            Document document = data.GetDocument();
            var a = data.GetDeletedElementIds();
            foreach (ElementId id in data.GetDeletedElementIds())
            {
                var tdResult = td.Show();

                if (!td.WasVerificationChecked())
                {
                    FailureMessage failureMessage = new FailureMessage(_failureId);
                    failureMessage.SetFailingElement(id);
                    document.PostFailure(failureMessage);
                }

            }
        }

        public string GetAdditionalInformation()
        {
            return "Prevent delete updater";
        }

        public ChangePriority GetChangePriority()
        {
            return ChangePriority.MEPSystems;
        }

        public UpdaterId GetUpdaterId()
        {
            return updaterId;
        }

        public string GetUpdaterName()
        {
            return "COWI Tools prevent delete macro";
        }
    }
}