namespace FamilyInstanceHeightExtender
{
    public class FamilyInstanceHeightExtenderCommand : IRevitExtension<FamilyInstanceHeightExtenderArgs>
    {
        public IExtensionResult Run(IRevitExtensionContext context, FamilyInstanceHeightExtenderArgs args, CancellationToken cancellationToken)
        {
            // Validate args
            var validationErrors = args.Validate().ToList();
            if (validationErrors.Any())
            {
                return Result.Text.Failed(string.Join(Environment.NewLine, validationErrors));
            }

            var document = context.UIApplication.ActiveUIDocument?.Document;

            if (document == null)
            {
                return Result.Text.Failed("This extension requires an open model.");
            }

            if (context.UIApplication.ActiveUIDocument!.ActiveView is not View3D view3D)
            {
                return Result.Text.Failed("This extension requires the current view to be a 3D view.");
            }

            using var transaction = new Transaction(document, "Extend Family Instance Heights");
            transaction.Start();

            var processor = new FamilyInstanceHeightProcessor(
                document,
                view3D,
                args.FamilyName!,
                args.HeighParameter!,
                args.HeightToFloor!,
                args.MaxHeight);

            processor.Process();

            transaction.Commit();

            return Result.Text.Succeeded("Family instance heights updated successfully");
        }


    }
}
