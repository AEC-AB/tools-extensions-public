namespace LoadFamily;

public class LoadFamilyCommand : IRevitExtension<LoadFamilyArgs>
{
    public IExtensionResult Run(IRevitExtensionContext context, LoadFamilyArgs args, CancellationToken cancellationToken)
    {
        var document = context.UIApplication.ActiveUIDocument?.Document;
        if (document is null)
            return Result.Text.Failed("No active document found");

        if (cancellationToken.IsCancellationRequested)
            return Result.Text.PartiallySucceeded("Operation cancelled");

        var familyPaths = ResolveFamilyPaths(args);

        if (familyPaths.Count == 0)
        {
            return args.Mode == LoadMode.LoadFromDirectory
                ? Result.Text.Failed($"No .rfa files found in '{args.FamilyDirectory}'")
                : Result.Text.Failed("No family files were specified");
        }

        var loadedNames = new List<string>();
        var skippedNames = new List<string>();
        var failedNames = new List<string>();

        using var transactionGroup = new TransactionGroup(document, "Load Families");
        transactionGroup.Start();

        foreach (var path in familyPaths)
        {
            if (cancellationToken.IsCancellationRequested)
                break;

            var name = Path.GetFileNameWithoutExtension(path);

            if (!File.Exists(path))
            {
                failedNames.Add($"{name} (file not found)");
                continue;
            }

            var result = FamilyLoader.Load(document, path, args.OverwriteIfFound, args.OverwriteIfInUse, args.OverwriteParameterValues);
            switch (result)
            {
                case FamilyLoadStatus.Loaded:
                    loadedNames.Add(name);
                    break;
                case FamilyLoadStatus.Skipped:
                    skippedNames.Add(name);
                    break;
                case FamilyLoadStatus.Failed:
                    failedNames.Add(name);
                    break;
            }
        }

        if (cancellationToken.IsCancellationRequested && loadedNames.Count == 0 && skippedNames.Count == 0)
        {
            transactionGroup.RollBack();
            return Result.Text.PartiallySucceeded("Operation cancelled before any families were loaded");
        }

        if (failedNames.Count > 0 && loadedNames.Count == 0 && skippedNames.Count == 0)
        {
            transactionGroup.RollBack();
            return Result.Text.Failed(BuildSummary(loadedNames, skippedNames, failedNames));
        }

        transactionGroup.Assimilate();

        if (failedNames.Count > 0)
            return Result.Text.PartiallySucceeded(BuildSummary(loadedNames, skippedNames, failedNames));

        return Result.Text.Succeeded(BuildSummary(loadedNames, skippedNames, failedNames));
    }

    private static List<string> ResolveFamilyPaths(LoadFamilyArgs args)
    {
        if (args.Mode == LoadMode.LoadFromDirectory)
            return FamilyLoader.FindFamilyFiles(args.FamilyDirectory, args.IncludeSubDirectories);

        return args.FamilyPaths.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
    }

    private static string BuildSummary(List<string> loaded, List<string> skipped, List<string> failed)
    {
        var headline = new List<string>();
        if (loaded.Count > 0) headline.Add($"{loaded.Count} loaded");
        if (skipped.Count > 0) headline.Add($"{skipped.Count} skipped");
        if (failed.Count > 0) headline.Add($"{failed.Count} failed");

        var lines = new List<string> { string.Join(" · ", headline) };

        if (loaded.Count > 0)
            lines.Add($"  Loaded:  {string.Join(", ", loaded)}");

        if (skipped.Count > 0)
            lines.Add($"  Skipped (no changes):  {string.Join(", ", skipped)}");

        if (failed.Count > 0)
            lines.Add($"  Failed:  {string.Join(", ", failed)}");

        return string.Join("\n", lines);
    }
}
