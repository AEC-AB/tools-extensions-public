using Autodesk.Revit.DB.ExtensibleStorage;
using NetTopologySuite.Geometries;
using NetTopologySuite.Index.Strtree;

namespace CreateCeilingProfiles;

internal sealed class PlateShapeRecord
{
    internal DirectShape Shape { get; set; } = null!;
    internal ElementId Host { get; set; } = ElementId.InvalidElementId;
    internal string Face { get; set; } = string.Empty;
    internal string Key { get; set; } = string.Empty;
    internal XYZ Center { get; set; } = XYZ.Zero;
}

internal sealed class PlateDirectShapes
{
    internal static readonly Guid InstanceSchemaId = new("5249a511-19ea-4891-9de2-9286edfb1685");
    internal static readonly Guid TypeSchemaId = new("4094f47c-cf72-43d3-b4ea-896667ad405e");
    internal readonly List<PlateShapeRecord> Existing;
    private readonly Document doc;
    private readonly CreateCeilingProfilesArgs args;
    private readonly Dictionary<string, DirectShapeType> types;
    private ElementId? plateStyle;
    internal bool Enabled => args.Plates.CreatePlateGeometry;

    internal PlateDirectShapes(Document doc, CreateCeilingProfilesArgs args)
    {
        this.doc = doc; this.args = args;
        if (!Enabled && !args.Delete) { Existing = new(); types = new(); return; }
        if (Enabled && (double.IsNaN(args.Plates.PlateThickness) || double.IsInfinity(args.Plates.PlateThickness) || args.Plates.PlateThickness < 0.1 || args.Plates.PlateThickness > 1000))
            throw new InvalidOperationException("Plate thickness must be between 0.1 and 1000 mm.");
        if (Enabled && (double.IsNaN(args.Plates.PlateMargin) || double.IsInfinity(args.Plates.PlateMargin) || args.Plates.PlateMargin < 0 || args.Plates.PlateMargin > 1000))
            throw new InvalidOperationException("Plate margin must be between 0 and 1000 mm.");
        var schema = Schema.Lookup(InstanceSchemaId);
        Existing = schema == null ? new() : new FilteredElementCollector(doc).OfClass(typeof(DirectShape)).OfCategory(BuiltInCategory.OST_Ceilings)
            .WherePasses(new ExtensibleStorageFilter(InstanceSchemaId)).Cast<DirectShape>().Select(shape =>
            {
                var entity = shape.GetEntity(schema);
                var center = entity.Get<string>("Center").Split('|').Select(v => double.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                return new PlateShapeRecord { Shape = shape, Host = entity.Get<ElementId>("Host"), Face = entity.Get<string>("Face"),
                    Key = entity.Get<string>("PlateKey"), Center = new XYZ(center[0], center[1], center[2]) };
            }).ToList();
        var typeSchema = Schema.Lookup(TypeSchemaId);
        types = typeSchema == null ? new() : new FilteredElementCollector(doc).OfClass(typeof(DirectShapeType))
            .WherePasses(new ExtensibleStorageFilter(TypeSchemaId)).Cast<DirectShapeType>()
            .Where(t => t.Category.Id == SurfaceGraphics.PlateCategory)
            .GroupBy(t => t.GetEntity(typeSchema).Get<string>("ShapeKey")).ToDictionary(g => g.Key, g => g.OrderBy(t => t.Id.ToString(), StringComparer.Ordinal).First());
    }

    internal (int Created, int Updated, int Deleted) Synchronize(Element host, IList<PlateRegion> regions, CancellationToken token, HostSource? source = null, CopiedParameters? parameterValues = null)
    {
        if (!Enabled) return (0, 0, 0);
        source ??= new HostSource(host);
        var available = Existing.Where(r => r.Shape.IsValidObject && HostSource.KeyOf(r.Shape, r.Host) == source.Key).ToList();
        var byKey = available.GroupBy(r => r.Key).ToDictionary(g => g.Key, g => new Queue<PlateShapeRecord>(g));
        var matches = new Dictionary<PlateRegion, PlateShapeRecord>(); var used = new HashSet<ElementId>();
        foreach (var region in regions)
            if (byKey.TryGetValue(region.Key, out var queue) && queue.Count > 0)
            { var record = queue.Dequeue(); matches[region] = record; used.Add(record.Shape.Id); }
        var index = new STRtree<PlateShapeRecord>();
        foreach (var r in available.Where(r => !used.Contains(r.Shape.Id))) index.Insert(new Envelope(r.Center.X, r.Center.X, r.Center.Y, r.Center.Y), r);
        index.Build();
        foreach (var region in regions.Where(r => !matches.ContainsKey(r)))
        {
            token.ThrowIfCancellationRequested();
            var radius = Math.Max(region.Width, region.Height);
            var nearest = index.Query(new Envelope(region.Center.X - radius, region.Center.X + radius, region.Center.Y - radius, region.Center.Y + radius))
                .Where(r => r.Face == region.FaceReference && !used.Contains(r.Shape.Id)).OrderBy(r => r.Center.DistanceTo(region.Center))
                .ThenBy(r => r.Shape.Id.ToString(), StringComparer.Ordinal).FirstOrDefault();
            if (nearest != null) { matches[region] = nearest; used.Add(nearest.Shape.Id); }
        }
        // Reuse remaining IDs on the same host/face even after a large translation.
        var remaining = available.Where(r => !used.Contains(r.Shape.Id)).GroupBy(r => r.Face)
            .ToDictionary(g => g.Key, g => new Queue<PlateShapeRecord>(g.OrderBy(r => r.Key, StringComparer.Ordinal)));
        foreach (var region in regions.Where(r => !matches.ContainsKey(r)))
            if (remaining.TryGetValue(region.FaceReference, out var queue) && queue.Count > 0)
            { var record = queue.Dequeue(); matches[region] = record; used.Add(record.Shape.Id); }

        var created = 0; var updated = 0;
        foreach (var region in regions)
        {
            token.ThrowIfCancellationRequested();
            var definition = PlateShape.Create(region, args.Plates.PlateThickness / 304.8);
            definition.TransformPlacement(source.Placement);
            matches.TryGetValue(region, out var record);
            var shape = record?.Shape;
            // Any existing plate type exposes the category's type parameters.
            // Do not create and delete an unused base type on every unchanged run.
            var currentType = shape == null ? null : doc.GetElement(shape.GetTypeId()) as DirectShapeType;
            var template = currentType ?? types.Values.FirstOrDefault(t => t.IsValidObject) ?? GetType(definition);
            var parameterKey = parameterValues?.TypeKey(template, shape) ?? string.Empty;
            string? currentKey = null;
            var typeSchema = Schema.Lookup(TypeSchemaId);
            if (currentType != null && typeSchema != null)
            {
                var entity = currentType.GetEntity(typeSchema);
                if (entity.IsValid()) currentKey = entity.Get<string>("ShapeKey");
            }
            var baseKey = BaseTypeKey(definition);
            // Removing a copy selection must not clear previously copied type values.
            var keepCurrent = parameterKey.Length == 0 && currentType != null &&
                (currentKey == baseKey || currentKey?.StartsWith(baseKey + "|Parameters:", StringComparison.Ordinal) == true);
            var type = keepCurrent ? currentType! : GetType(definition, parameterKey);
            if (shape != null && shape.GetTypeId() == type.Id && record!.Key == region.Key && HasPlacement(shape, definition.Placement))
            {
                if (parameterValues?.Apply(shape) == true) updated++;
                continue;
            }
            if (shape == null)
            {
                shape = DirectShape.CreateElement(doc, SurfaceGraphics.PlateCategory);
                shape.SetTypeId(type.Id); shape.ApplicationId = "COWI.SurfacePlate"; shape.ApplicationDataId = source.Key; created++;
            }
            else
            {
                if (shape.GetTypeId() != type.Id)
                {
                    var replacement = shape.ChangeTypeId(type.Id);
                    if (replacement != ElementId.InvalidElementId && replacement != shape.Id)
                        throw new InvalidOperationException("Revit attempted to replace a plate during its type change; existing output was preserved.");
                }
                updated++;
            }
            var library = DirectShapeLibrary.GetDirectShapeLibrary(doc);
            // UniqueId makes the registration safe after transaction rollback or manual type deletion.
            var definitionId = "COWI.SurfacePlate." + type.UniqueId;
            if (!library.ContainsType(definitionId)) library.AddDefinitionType(definitionId, type.Id);
            shape.SetShape(DirectShape.CreateGeometryInstance(doc, definitionId, definition.Placement));
            Store(shape, source.OwnerId, region); source.Store(shape);
            parameterValues?.Apply(shape);
        }
        var obsolete = available.Where(r => !used.Contains(r.Shape.Id)).Select(r => r.Shape.Id).ToList();
        if (obsolete.Count > 0) doc.Delete(obsolete);
        return (created, updated, obsolete.Count);
    }

    private DirectShapeType GetType(PlateShape definition, string parameterKey = "")
    {
        var style = plateStyle ??= SurfaceGraphics.Find(doc, SurfaceGraphics.PlateCategory, SurfaceGraphics.Plates);
        var key = BaseTypeKey(definition) + (parameterKey.Length == 0 ? "" : "|Parameters:" + parameterKey);
        if (types.TryGetValue(key, out var type) && type.IsValidObject) return type;
        var bounds = definition.Polygon.EnvelopeInternal;
        type = DirectShapeType.Create(doc, $"Plate {bounds.Width * 304.8:0.##} x {bounds.Height * 304.8:0.##} x {args.Plates.PlateThickness:0.##} mm [{definition.Key.Substring(0, 12)}-{style}]" + (parameterKey.Length == 0 ? "" : " [" + parameterKey + "]"), SurfaceGraphics.PlateCategory);
        var geometry = definition.ValidatedGeometry(type, doc.Application.ShortCurveTolerance, style);
        type.SetShape(geometry);
        var schema = Schema.Lookup(TypeSchemaId);
        if (schema == null)
        {
            using var builder = Builder(TypeSchemaId, "SurfacePlateTypes"); builder.AddSimpleField("ShapeKey", typeof(string)); schema = builder.Finish();
        }
        var entity = new Entity(schema); entity.Set("ShapeKey", key); type.SetEntity(entity);
        types[key] = type;
        return type;
    }

    private string BaseTypeKey(PlateShape definition) => definition.Key + "|Plates:" +
        (plateStyle ??= SurfaceGraphics.Find(doc, SurfaceGraphics.PlateCategory, SurfaceGraphics.Plates));

    private static bool HasPlacement(DirectShape shape, Transform expected)
    {
        using var options = new Options();
        using var geometry = shape.get_Geometry(options);
        var instance = geometry?.OfType<GeometryInstance>().FirstOrDefault();
        if (instance == null) return false;
        var actual = instance.Transform;
        return actual.Origin.DistanceTo(expected.Origin) < 1e-6 && actual.BasisX.IsAlmostEqualTo(expected.BasisX) &&
            actual.BasisY.IsAlmostEqualTo(expected.BasisY) && actual.BasisZ.IsAlmostEqualTo(expected.BasisZ);
    }

    internal int RemoveUnusedTypes()
    {
        var schema = Schema.Lookup(TypeSchemaId);
        if (schema == null) return 0;
        var used = new HashSet<ElementId>(new FilteredElementCollector(doc).OfClass(typeof(DirectShape)).Select(e => e.GetTypeId()));
        var unused = new FilteredElementCollector(doc).OfClass(typeof(DirectShapeType)).WherePasses(new ExtensibleStorageFilter(TypeSchemaId))
            .Where(t => !used.Contains(t.Id)).Select(t => t.Id).ToList();
        if (unused.Count > 0) doc.Delete(unused);
        return unused.Count;
    }

    private static SchemaBuilder Builder(Guid id, string name)
    {
        var builder = new SchemaBuilder(id); builder.SetSchemaName(name); builder.SetVendorId("COWI");
        builder.SetReadAccessLevel(AccessLevel.Public); builder.SetWriteAccessLevel(AccessLevel.Public); return builder;
    }

    private static void Store(DirectShape shape, ElementId host, PlateRegion region)
    {
        var schema = Schema.Lookup(InstanceSchemaId);
        if (schema == null)
        {
            using var builder = Builder(InstanceSchemaId, "SurfacePlateShapes");
            builder.AddSimpleField("Host", typeof(ElementId)); builder.AddSimpleField("Face", typeof(string)); builder.AddSimpleField("PlateKey", typeof(string));
            builder.AddSimpleField("Center", typeof(string));
            schema = builder.Finish();
        }
        var entity = new Entity(schema); entity.Set("Host", host); entity.Set("Face", region.FaceReference); entity.Set("PlateKey", region.Key);
        entity.Set("Center", string.Join("|", new[] { region.Center.X, region.Center.Y, region.Center.Z }.Select(v => v.ToString("R", System.Globalization.CultureInfo.InvariantCulture)))); shape.SetEntity(entity);
    }
}
