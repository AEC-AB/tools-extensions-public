namespace PreventDelete
{
    public class PreventDeleteCommand : IRevitExtension<PreventDeleteArgs>
    {
        static List<ElementId> _protectedIds
            = new List<ElementId>();

        static public bool IsProtected(ElementId id)
        {
            return _protectedIds.Contains(id);
        }

        public IExtensionResult Run(IRevitExtensionContext context, PreventDeleteArgs args, CancellationToken cancellationToken)
        {
            var uiDocument = context.UIApplication.ActiveUIDocument;
            var document = uiDocument?.Document;

            if (document == null)
            {
                return Result.Text.Failed("No active document found");
            }

            var addinId = new AddInId(context.UIApplication.ActiveAddInId.GetGUID());
            var updaterId = new UpdaterId(addinId, Guid.Parse("eeff7fa0-e0bc-4522-9ec4-d2c9903067b8"));

            var updaterExists = UpdaterRegistry.IsUpdaterRegistered(updaterId, document);

            if (args.Unregister && updaterExists)
            {
                UpdaterRegistry.UnregisterUpdater(updaterId, document);
                return Result.Text.Succeeded("Un-registered");
            }

            if (!args.Unregister && updaterExists)
            {
                return Result.Text.Failed("Updater already registered for this document!");
            }

            if (args.Unregister && !updaterExists)
            {
                return Result.Text.Failed("No updater found to un-register");
            }

            if (!args.Unregister && !updaterExists)
            {
                Register(updaterId, document, args);
            }

            return Result.Text.Succeeded("Success");

        }

        private void Register(UpdaterId updaterId, Document document, PreventDeleteArgs args)
        {
            if (string.IsNullOrEmpty(args.parameter))
                throw new Exception("Parameter must be specified");

            var td = CreateTaskDialogWindow(args);

            var param = GetParameterByName(document, args.parameter!);

            var paramFilter1 = ParameterFilterFactory.CreateParameterFilter(param, args.value1, args.filterRule1);
            var parameterFilterList = new List<ElementFilter> { paramFilter1 };

            if (!string.IsNullOrEmpty(args.value2))
            {
                var paramFilter2 = ParameterFilterFactory.CreateParameterFilter(param, args.value2, args.filterRule2);
                parameterFilterList.Add(paramFilter2);
            }

            ElementFilter finalFilt;

            if (args.logicalValue == LogicalEnum.And)
            {
                finalFilt = new LogicalAndFilter(parameterFilterList);
            }
            else
            {
                finalFilt = new LogicalOrFilter(parameterFilterList);
            }

            var deletionUpdater = new DeletionUpdater(updaterId, td);

            UpdaterRegistry.RegisterUpdater(deletionUpdater, document);
            UpdaterRegistry.AddTrigger(deletionUpdater.GetUpdaterId(), finalFilt, Element.GetChangeTypeElementDeletion());

        }

        private SharedParameterElement GetParameterByName(Document document, string parameterName)
        {
            var parameters = new List<ElementId>();
            using var collector = new FilteredElementCollector(document).OfClass(typeof(SharedParameterElement));

            using var elementIterator = collector.GetElementIterator();
            while (elementIterator.MoveNext())
            {
                using var element = elementIterator.Current;

                if (element.Name == parameterName)
                    parameters.Add(element.Id);
            }

            if (!parameters.Any())
                throw new Exception($"Did not find any parameter with name {parameterName}");

            if (parameters.Count > 1)
                throw new Exception($"Found more than one parameter with name {parameterName}");

            if (!(document.GetElement(parameters.First()) is SharedParameterElement sharedParameterElement))
                throw new Exception($"Element was not SharedParameterElement");

            return sharedParameterElement;
        }

        private TaskDialog CreateTaskDialogWindow(PreventDeleteArgs args)
        {
            var td = new TaskDialog("Prevent Delete Dialog");
            td.MainContent = args.message;
            td.CommonButtons = TaskDialogCommonButtons.Ok;
            //td.DefaultButton = TaskDialogResult.Yes;
            td.VerificationText = "Check this box to delete the element";

            return td;
        }
    }
}
