using Autodesk.Revit.DB.ExtensibleStorage;

namespace CreateCeilingProfiles;

internal sealed class HostProfilesSchema
{
    internal static readonly Guid Id = new("17a406b8-2192-48c5-b312-8d2e45988b47");
    private static readonly Guid LegacyId = new("946e919d-dee1-4e09-a9a6-2e9123651918");
    private const string HostField = "ReferenceElementIdName";
    private const string SignatureField = "GeometrySignature";

    internal List<HostProfileReference> GetExisting(Document document)
    {
        var records = new Dictionary<ElementId, HostProfileReference>();
        foreach (var id in new[] { LegacyId, Id })
        {
            var schema = Schema.Lookup(id);
            if (schema == null) continue;
            using var collector = new FilteredElementCollector(document).OfClass(typeof(DirectShape)).WherePasses(new ExtensibleStorageFilter(id));
            foreach (var shape in collector.Cast<DirectShape>())
            {
                var entity = shape.GetEntity(schema);
                if (!entity.IsValid()) continue;
                records[shape.Id] = new HostProfileReference
                {
                    ElementId = shape.Id,
                    ReferenceElementId = entity.Get<ElementId>(HostField),
                    Signature = id == Id ? entity.Get<string>(SignatureField) : string.Empty
                };
            }
        }
        return records.Values.ToList();
    }

    internal void Set(DirectShape shape, ElementId host, string signature)
    {
        var schema = Schema.Lookup(Id);
        if (schema == null)
        {
            using var builder = new SchemaBuilder(Id);
            builder.SetSchemaName("SurfaceProfilesV2"); builder.SetVendorId("COWI");
            builder.SetReadAccessLevel(AccessLevel.Public); builder.SetWriteAccessLevel(AccessLevel.Public);
            builder.AddSimpleField(HostField, typeof(ElementId)); builder.AddSimpleField(SignatureField, typeof(string));
            schema = builder.Finish();
        }
        var entity = new Entity(schema);
        entity.Set(HostField, host); entity.Set(SignatureField, signature); shape.SetEntity(entity);
    }
}
