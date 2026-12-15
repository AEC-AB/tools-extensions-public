namespace CreateCeilingProfiles;

/// <summary>DirectShape geometry uses these subcategories while elements retain a top-level category.</summary>
internal static class SurfaceGraphics
{
    internal const string Profiles = "Profiles";
    internal const string Plates = "Plates";
    internal static ElementId PlateCategory => new(BuiltInCategory.OST_Ceilings);

    internal static ElementId Find(Document doc, ElementId parentId, string name) =>
        Category.GetCategory(doc, parentId).SubCategories.Cast<Category>()
            .FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase))?
            .GetGraphicsStyle(GraphicsStyleType.Projection).Id ?? ElementId.InvalidElementId;

    internal static ElementId GetOrCreate(Document doc, ElementId parentId, string name)
    {
        var existing = Find(doc, parentId, name);
        if (existing != ElementId.InvalidElementId) return existing;
        return doc.Settings.Categories.NewSubcategory(Category.GetCategory(doc, parentId), name)
            .GetGraphicsStyle(GraphicsStyleType.Projection).Id;
    }

    internal static void Ensure(Document doc, IEnumerable<ElementId> profileCategories, bool plates)
    {
        var missing = profileCategories.Distinct().Where(id => Find(doc, id, Profiles) == ElementId.InvalidElementId).ToList();
        var missingPlates = plates && Find(doc, PlateCategory, Plates) == ElementId.InvalidElementId;
        if (missing.Count == 0 && !missingPlates) return;
        using var transaction = new Transaction(doc, "Create profile and plate subcategories"); transaction.Start();
        foreach (var id in missing) GetOrCreate(doc, id, Profiles);
        if (missingPlates) GetOrCreate(doc, PlateCategory, Plates);
        if (transaction.Commit() != TransactionStatus.Committed)
            throw new InvalidOperationException("Revit could not create the Profiles/Plates subcategories.");
    }
}
