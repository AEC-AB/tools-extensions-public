namespace LoadFamily;

/// <summary>
/// The family loading logic shared by the form command and the AI functions.
/// </summary>
public static class FamilyLoader
{
    /// <summary>
    /// Returns the .rfa files in <paramref name="directory"/>, or none if the directory does not exist.
    /// Touches no Revit API.
    /// </summary>
    public static List<string> FindFamilyFiles(string? directory, bool includeSubdirectories)
    {
        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            return [];

        var searchOption = includeSubdirectories
            ? SearchOption.AllDirectories
            : SearchOption.TopDirectoryOnly;

        return [.. Directory.GetFiles(directory, "*.rfa", searchOption)];
    }

    /// <summary>
    /// Loads one family file in its own transaction. The caller owns any transaction group around it.
    /// </summary>
    public static FamilyLoadStatus Load(
        Document document,
        string path,
        bool overwriteIfFound,
        bool overwriteIfInUse,
        bool overwriteParameterValues)
    {
        var familyName = Path.GetFileNameWithoutExtension(path);

        // Revit's IFamilyLoadOptions.OnFamilyFound is not reliably invoked in all Revit versions.
        // Pre-check existence and usage via FilteredElementCollector so control flow never depends
        // on the callback being called.
        var existingFamily = FindFamily(document, familyName);

        if (existingFamily is not null)
        {
            if (!overwriteIfFound)
                return FamilyLoadStatus.Skipped;

            if (!overwriteIfInUse && IsFamilyInUse(document, existingFamily))
                return FamilyLoadStatus.Skipped;
        }

        using var transaction = new Transaction(document, $"Load Family: {familyName}");
        transaction.Start();

        // FamilyLoadOptions is still passed so Revit versions that do invoke the callback
        // can apply OverwriteParameterValues correctly.
        var familyLoadArgs = new FamilyLoadArgs(overwriteIfFound, overwriteIfInUse, overwriteParameterValues);
        var options = new FamilyLoadOptions(familyLoadArgs);
        document.LoadFamily(path, options, out var family);

        // For overwrites, Revit may return false and skip the callback entirely, but the
        // overwrite is still applied inside the transaction. Use our pre-check as the
        // authoritative signal rather than the return value.
        if (existingFamily is not null)
        {
            ActivateFamilySymbols(document, family ?? existingFamily);
            var r = transaction.Commit();
            return r == TransactionStatus.Committed ? FamilyLoadStatus.Loaded : FamilyLoadStatus.Failed;
        }

        // New family — family must be non-null for a successful load.
        if (family is null)
        {
            transaction.RollBack();
            return FamilyLoadStatus.Failed;
        }

        ActivateFamilySymbols(document, family);
        var transactionResult = transaction.Commit();
        return transactionResult == TransactionStatus.Committed ? FamilyLoadStatus.Loaded : FamilyLoadStatus.Failed;
    }

    public static Family? FindFamily(Document document, string familyName) =>
        new FilteredElementCollector(document)
            .OfClass(typeof(Family))
            .Cast<Family>()
            .FirstOrDefault(f => f.Name.Equals(familyName, StringComparison.OrdinalIgnoreCase));

    private static bool IsFamilyInUse(Document document, Family family)
    {
        foreach (var symbolId in family.GetFamilySymbolIds())
        {
            if (new FilteredElementCollector(document)
                    .WherePasses(new FamilyInstanceFilter(document, symbolId))
                    .GetElementCount() > 0)
                return true;
        }
        return false;
    }

    private static void ActivateFamilySymbols(Document document, Family family)
    {
        foreach (var id in family.GetFamilySymbolIds())
        {
            var symbol = document.GetElement(id) as FamilySymbol;
            if (symbol?.IsActive == false)
                symbol.Activate();
        }
    }
}

public enum FamilyLoadStatus
{
    [Description("The family was loaded, or reloaded over the family already in the model.")]
    Loaded,
    [Description("A family with this name is already in the model and was left as it is.")]
    Skipped,
    [Description("Revit did not load the family.")]
    Failed
}
