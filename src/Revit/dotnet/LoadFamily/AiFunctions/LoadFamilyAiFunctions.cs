using CW.Assistant.Extensions.Contracts.AiFunctions;

namespace LoadFamily;

/// <summary>
/// The AI functions of the LoadFamily extension. The Assistant calls them from a chat script as
/// <c>revit.extensions.loadfamily.*</c>; the form command does not use this class.
/// </summary>
public class LoadFamilyAiFunctions : IRevitAiFunctions
{
    [AiFunction(
        "Finds Revit family files (.rfa) in a folder on disk. Does not open them or look at the model. " +
        "Use it to get the paths to pass to loadFamilies.",
        ReadOnly = true,
        NoTransactionGroup = true)]
    public FamilyFile[] FindFamilyFiles(
        [Description("Absolute path of the folder to search, for example a company family library.")] string directory,
        [Description("Also search every folder below the given one.")] bool includeSubdirectories)
    {
        if (!Directory.Exists(directory))
            throw new DirectoryNotFoundException(
                $"The folder '{directory}' does not exist or cannot be reached. Check the path and that the drive or network share is available.");

        return FamilyLoader.FindFamilyFiles(directory, includeSubdirectories)
            .Select(path => new FamilyFile(path, Path.GetFileNameWithoutExtension(path)))
            .ToArray();
    }

    [AiFunction(
        "Lists the loadable families in the active Revit model with their category and type names. " +
        "Use it to check which families are already loaded before calling loadFamilies.",
        ReadOnly = true)]
    public LoadedFamily[] ListLoadedFamilies(
        IRevitExtensionContext context,
        [Description("Only return families in this Revit category, for example \"Doors\". Matches the category name without regard to case. Leave out to list every family.")] string? category = null)
    {
        var document = GetActiveDocument(context);

        return new FilteredElementCollector(document)
            .OfClass(typeof(Family))
            .Cast<Family>()
            .Where(family => !family.IsInPlace)
            .Where(family => category is null
                || string.Equals(family.FamilyCategory?.Name, category, StringComparison.OrdinalIgnoreCase))
            .Select(family => new LoadedFamily(
                family.Name,
                family.FamilyCategory?.Name,
                family.GetFamilySymbolIds()
                    .Select(id => document.GetElement(id)?.Name)
                    .OfType<string>()
                    .OrderBy(name => name)
                    .ToArray()))
            .OrderBy(family => family.Name)
            .ToArray();
    }

    [AiFunction(
        "Loads Revit family files (.rfa) into the active model and activates their types. " +
        "A family whose name is already in the model is skipped unless overwrite is true. " +
        "All loads in one call are a single undo step in Revit.")]
    public LoadResult[] LoadFamilies(
        IRevitExtensionContext context,
        [Description("Absolute paths of the .rfa files to load, for example from findFamilyFiles.")] string[] paths,
        [Description("Reload families that are already in the model, also when they are placed. The model keeps its own parameter values.")] bool overwrite)
    {
        var document = GetActiveDocument(context);

        // The host opens and assimilates the transaction group around this call, so one undo reverts it.
        return paths.Select(path => LoadOne(document, path, overwrite)).ToArray();
    }

    private static LoadResult LoadOne(Document document, string path, bool overwrite)
    {
        var familyName = Path.GetFileNameWithoutExtension(path);

        if (!File.Exists(path))
            return new LoadResult(path, familyName, FamilyLoadStatus.Failed, "The file does not exist or cannot be reached.");

        var status = FamilyLoader.Load(document, path, overwrite, overwriteIfInUse: overwrite, overwriteParameterValues: false);

        var reason = status switch
        {
            FamilyLoadStatus.Skipped => "A family with this name is already in the model. Pass overwrite: true to reload it.",
            FamilyLoadStatus.Failed => "Revit did not load the file. It may be from a newer Revit version, corrupt, or not a loadable family.",
            _ => null
        };

        return new LoadResult(path, familyName, status, reason);
    }

    private static Document GetActiveDocument(IRevitExtensionContext context) =>
        context.UIApplication.ActiveUIDocument?.Document
        ?? throw new InvalidOperationException("No Revit model is open. Open a project in Revit and try again.");
}
