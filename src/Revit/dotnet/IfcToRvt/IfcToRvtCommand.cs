namespace IfcToRvt;

public class IfcToRvtCommand : IRevitExtension<IfcToRvtArgs>
{
    public IExtensionResult Run(IRevitExtensionContext context, IfcToRvtArgs args, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(args.IfcFilePath))
            return Result.Text.Failed("IFC file path is required.");

        if (string.IsNullOrEmpty(args.RvtFilePath))
            return Result.Text.Failed("Revit file path is required.");

        if (!File.Exists(args.IfcFilePath))
            return Result.Text.Failed("IFC file does not exist at path " + args.IfcFilePath);

        var options = new IFCImportOptions
        {
            ForceImport = args.ForceImport,
            AutoJoin = args.AutoJoin,
            AutocorrectOffAxisLines = args.AutocorrectOffAxisLines,
            Intent = args.MakeEditable ? IFCImportIntent.Parametric : IFCImportIntent.Reference
        };

        Document document;
        try
        {
            document = context.UIApplication.Application.OpenIFCDocument(args.IfcFilePath, options);
        }
        catch (Exception exception)
        {
            var message = "Revit failed to read the IFC file.\n\nError message:\n" + exception.Message + "\n" + exception.StackTrace;
            return Result.Text.Failed(message);
        }

        try
        {
            document.SaveAs(ModelPathUtils.ConvertUserVisiblePathToModelPath(args.RvtFilePath), new SaveAsOptions { Compact = true, MaximumBackups = 1, OverwriteExistingFile = true });
        }
        catch (System.Exception e)
        {
            return Result.Text.Failed("Revit failed to save the RVT file.\n\nError message:\n" + e.Message + "\n" + e.StackTrace);
        }

        return Result.Text.Succeeded("IFC file imported successfully.\nPath: " + args.RvtFilePath);
    }
}