namespace SetActiveSite
{
    public class SetActiveSiteCommand : IRevitExtension<SetActiveSiteArgs>
    {
        public IExtensionResult Run(IRevitExtensionContext context, SetActiveSiteArgs args, CancellationToken cancellationToken)
        {
            var document = context.UIApplication.ActiveUIDocument?.Document;

            using var transaction = new Transaction(document, "SetActiveSite Command");
            transaction.Start();

            var projectSite = new FilteredElementCollector(document).OfClass(typeof(ProjectLocation)).OfType<ProjectLocation>().FirstOrDefault(x => x.Name == args.ProjectSite);
            if (projectSite is null)
            {
                return Result.Text.Failed($"Could not find site '{args.ProjectSite}'");
            }

            document.ActiveProjectLocation = projectSite;

            transaction.Commit();

            return Result.Text.Succeeded($"Site set to '{args.ProjectSite}'");
        }
    }
}
