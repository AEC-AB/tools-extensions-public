namespace CreateCeilingProfiles;

/// <summary>A shared type enables Revit's Select All Instances; geometry stays on each instance.</summary>
internal sealed class ProfileTypes
{
    private readonly Document document;
    private readonly Dictionary<string, DirectShapeType> types = new();
    internal ProfileTypes(Document document) { this.document = document; }

    // Called inside the host transaction. Discard cached types if their creation
    // was rolled back with a failed host.
    internal bool Ensure(DirectShape shape, CopiedParameters? parameters = null)
    {
        DirectShapeType Find(string name)
        {
            var key = shape.Category.Id + "|" + name;
            if (!types.TryGetValue(key, out var found) || !found.IsValidObject)
            {
                found = new FilteredElementCollector(document).OfClass(typeof(DirectShapeType)).Cast<DirectShapeType>()
                    .FirstOrDefault(t => t.Category.Id == shape.Category.Id && t.Name == name)
                    ?? DirectShapeType.Create(document, name, shape.Category.Id);
                types[key] = found;
            }
            return found;
        }
        var existing = document.GetElement(shape.GetTypeId()) as DirectShapeType;
        var type = existing ?? Find("Profiles");
        var signature = parameters?.TypeKey(type, shape) ?? string.Empty;
        if (signature.Length > 0) type = Find("Profiles [" + signature + "]");
        if (shape.GetTypeId() == type.Id) return false;
        if (existing == null) shape.SetTypeId(type.Id);
        else
        {
            var replacement = shape.ChangeTypeId(type.Id);
            if (replacement != ElementId.InvalidElementId && replacement != shape.Id)
                throw new InvalidOperationException("Revit attempted to replace a profile during a copied-parameter type change.");
        }
        return true;
    }
}
