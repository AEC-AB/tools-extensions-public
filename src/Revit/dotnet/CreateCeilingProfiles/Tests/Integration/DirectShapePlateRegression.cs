using Autodesk.Revit.DB.ExtensibleStorage;
using CreateCeilingProfiles;
using NetTopologySuite.Geometries;

namespace CeilingProfilesIntegrationTests;

public sealed partial class RegressionCommand
{
    private static List<DirectShape> ShapePlates(Document doc) => Schema.Lookup(PlateDirectShapes.InstanceSchemaId) == null ? new() :
        new FilteredElementCollector(doc).OfClass(typeof(DirectShape)).WherePasses(new ExtensibleStorageFilter(PlateDirectShapes.InstanceSchemaId)).Cast<DirectShape>().ToList();
    private static List<DirectShapeType> PlateTypes(Document doc) => Schema.Lookup(PlateDirectShapes.TypeSchemaId) == null ? new() :
        new FilteredElementCollector(doc).OfClass(typeof(DirectShapeType)).WherePasses(new ExtensibleStorageFilter(PlateDirectShapes.TypeSchemaId)).Cast<DirectShapeType>().ToList();
    private static double PlateVolume(DirectShape shape) => shape.get_Geometry(new Options()).OfType<GeometryInstance>()
        .SelectMany(i => i.GetInstanceGeometry().OfType<Solid>()).Sum(s => s.Volume);

    private static void RunShapePlateTests(IRevitExtensionContext context, Args args, List<HostObject> hosts, CreateCeilingProfilesArgs options,
        CreateCeilingProfilesCommand command, Action<string, Action> test, Action<string, Action> change,
        Func<IEnumerable<HostObject>, string> run, CancellationToken token, List<string> log)
    {
        var doc = context.UIApplication.ActiveUIDocument.Document;
        void Setup()
        {
            options.Plates.CreatePlateGeometry = true; options.Plates.PlateThickness = 20; options.Profile = new CreateCeilingProfilesArgs().Profile;
            var existing = ShapePlates(doc);
            if (existing.Count > 0) change("Isolate DirectShape plate fixtures", () => doc.Delete(existing.Select(s => s.Id).ToList()));
        }
        void Reset() { options.Plates.CreatePlateGeometry = false; options.Plates.PlateThickness = 20; options.Profile = args.Profile; options.Delete = false; }
        test("DirectShape plates: all ceilings and floors, shared types, no-op and thickness IDs", () =>
        {
            Setup();
            try
            {
                var targets = hosts.Concat(CreateFloors(doc, hosts, change)).ToList();
                var first = run(targets); log.Add("DirectShape creation: " + first);
                var shapes = ShapePlates(doc); Check(shapes.Count > 1000, "Expected plate solids across all fixtures");
                Check(shapes.All(s => PlateVolume(s) > 0), "Plate output must contain solid geometry instances");
                foreach (var shape in shapes)
                {
                    var entity = shape.GetEntity(Schema.Lookup(PlateDirectShapes.InstanceSchemaId));
                    var reference = Reference.ParseFromStableRepresentation(doc, entity.Get<string>("Face"));
                    var face = (PlanarFace)doc.GetElement(reference).GetGeometryObjectFromReference(reference);
                    foreach (var solid in shape.get_Geometry(new Options()).OfType<GeometryInstance>().SelectMany(i => i.GetInstanceGeometry().OfType<Solid>()))
                        foreach (var vertex in solid.Faces.Cast<Face>().SelectMany(f => f.Triangulate().Vertices))
                        {
                            var distance = (vertex - face.Origin).DotProduct(face.FaceNormal);
                            Check(distance <= 1e-5 && distance >= -20 / 304.8 - 1e-5, "Plate extruded away from the host or with incorrect depth");
                            var projection = face.Project(vertex);
                            Check(projection != null && face.IsInside(projection.UVPoint), "Plate vertex lies outside source face or inside its opening");
                        }
                }
                foreach (var shape in shapes)
                {
                    var instance = shape.get_Geometry(new Options()).OfType<GeometryInstance>().Single();
                    var vertices = instance.GetSymbolGeometry().OfType<Solid>()
                        .SelectMany(s => s.Faces.Cast<Face>()).SelectMany(f => f.Triangulate().Vertices).ToList();
                    Check(Math.Abs(vertices.Min(p => p.X) + vertices.Max(p => p.X)) < 1e-6 &&
                        Math.Abs(vertices.Min(p => p.Y) + vertices.Max(p => p.Y)) < 1e-6,
                        "Plate origin is not centered in its local footprint bounds");
                    Check(Math.Abs(vertices.Max(p => p.Z)) < 1e-6 && instance.Transform.BasisZ.Z < 0,
                        "Plate origin is not on its bottom face");
                }
                var ids = shapes.ToDictionary(s => s.Id, s => s.UniqueId);
                var volume = shapes.Sum(PlateVolume);
                var types = PlateTypes(doc); Check(types.Count < shapes.Count / 2, "Matching plates did not reuse types");
                Check(types.Select(t => t.GetEntity(Schema.Lookup(PlateDirectShapes.TypeSchemaId)).Get<string>("ShapeKey")).Distinct().Count() == types.Count, "Duplicate geometry types");
                log.Add($"DirectShape plates: {shapes.Count} instances; {types.Count} shared types.");
                var repeated = run(targets); log.Add("DirectShape no-op: " + repeated);
                Check(repeated.Contains("| DirectShape plates created | 0 |\n| DirectShape plates updated | 0 |\n| DirectShape plates deleted | 0 |"), repeated);
                Check(types.Select(t => t.Id).ToHashSet().SetEquals(PlateTypes(doc).Select(t => t.Id)), "No-op changed types");
                // Simulate the old corner-based definition without moving its world geometry.
                var migrated = shapes[0]; var migrationId = migrated.UniqueId;
                var originalInstance = migrated.get_Geometry(new Options()).OfType<GeometryInstance>().Single();
                var originalFrame = originalInstance.Transform;
                var originalVolume = PlateVolume(migrated);
                var originalBounds = migrated.get_BoundingBox(null);
                change("Legacy corner-origin fixture", () =>
                {
                    var offset = new XYZ(2, 3, 0);
                    var legacyType = DirectShapeType.Create(doc, "Legacy corner-origin test", migrated.Category.Id);
                    legacyType.SetShape(originalInstance.GetSymbolGeometry().OfType<Solid>()
                        .Select(s => (GeometryObject)SolidUtils.CreateTransformed(s, Transform.CreateTranslation(offset))).ToList());
                    var library = DirectShapeLibrary.GetDirectShapeLibrary(doc);
                    library.AddDefinitionType(legacyType.UniqueId, legacyType.Id);
                    var legacyFrame = originalFrame.Multiply(Transform.CreateTranslation(-offset));
                    migrated.ChangeTypeId(legacyType.Id);
                    migrated.SetShape(DirectShape.CreateGeometryInstance(doc, legacyType.UniqueId, legacyFrame));
                });
                Check(Math.Abs(PlateVolume(migrated) - originalVolume) < 1e-7, "Legacy fixture changed world volume");
                var migration = run(targets);
                Check(migration.Contains("| DirectShape plates updated | 1 |"), migration);
                var migratedFrame = migrated.get_Geometry(new Options()).OfType<GeometryInstance>().Single().Transform;
                var migratedBounds = migrated.get_BoundingBox(null);
                Check(migrated.UniqueId == migrationId && migratedFrame.Origin.DistanceTo(originalFrame.Origin) < 1e-6,
                    "Origin migration replaced the plate or failed to restore its center");
                Check(Math.Abs(PlateVolume(migrated) - originalVolume) < 1e-7 &&
                    migratedBounds.Min.DistanceTo(originalBounds.Min) < 1e-6 &&
                    migratedBounds.Max.DistanceTo(originalBounds.Max) < 1e-6, "Origin migration moved or resized geometry");
                Check(run(targets).Contains("| DirectShape plates updated | 0 |"), "Migration failed to settle to no-op");
                options.Plates.PlateThickness = 25;
                var untouched = shapes.Where(s => s.GetEntity(Schema.Lookup(PlateDirectShapes.InstanceSchemaId)).Get<ElementId>("Host") != targets[0].Id)
                    .ToDictionary(s => s.Id, s => (s.GetTypeId(), PlateVolume(s)));
                run(new[] { targets[0] });
                Check(untouched.All(p => doc.GetElement(p.Key) is DirectShape s && s.GetTypeId() == p.Value.Item1 && Math.Abs(PlateVolume(s) - p.Value.Item2) < 1e-7),
                    "Changing one host altered another host through a shared type");
                run(targets);
                Check(ids.All(p => doc.GetElement(p.Key)?.UniqueId == p.Value), "Thickness change replaced plate IDs");
                Check(Math.Abs(ShapePlates(doc).Sum(PlateVolume) / volume - 1.25) < 1e-5, "Thickness did not change solid volume correctly");
                Check(PlateTypes(doc).All(t => ShapePlates(doc).Any(s => s.GetTypeId() == t.Id)), "Unused old plate types were retained");
                Check(run(targets).Contains("| DirectShape plates updated | 0 |"), "Changed thickness did not settle to no-op");
            }
            finally { Reset(); }
        });
        test("DirectShape plates: shifted grids, movement repair, missing output, cleanup and cancellation", () =>
        {
            Setup();
            try
            {
                var host = hosts.First(h => h.Id == new ElementId(296934));
                run(new[] { host });
                var ids = ShapePlates(doc).Select(s => s.UniqueId).ToHashSet();
                change("Change native grid spacing", () =>
                {
                    var element = Pattern(doc, host); using var pattern = element.GetFillPattern(); var grids = pattern.GetFillGrids();
                    foreach (var grid in grids) grid.Offset *= 1.2;
                    pattern.SetFillGrids(grids); element.SetFillPattern(pattern);
                });
                run(new[] { host }); var changed = ShapePlates(doc);
                Check(changed.Count > 0 && changed.All(s => ids.Contains(s.UniqueId)), "Grid resize failed to reuse existing plate IDs");
                var moved = changed[0]; var oldId = moved.UniqueId;
                change("Move managed plate", () => ElementTransformUtils.MoveElement(doc, moved.Id, new XYZ(1, 2, 3)));
                var repair = run(new[] { host }); Check(repair.Contains("| DirectShape plates updated | 1 |"), repair);
                Check(moved.UniqueId == oldId, "Repair replaced moved plate");
                change("Delete one plate", () => doc.Delete(moved.Id));
                Check(run(new[] { host }).Contains("| DirectShape plates created | 1 |"), "Missing plate was not recreated");
                ids = ShapePlates(doc).Select(s => s.UniqueId).ToHashSet();
                options.Plates.PlateThickness = double.NaN;
                Check(command.Run(context, options, token).Result == ExecutionResult.Failed, "Invalid thickness accepted");
                Check(ids.SetEquals(ShapePlates(doc).Select(s => s.UniqueId)), "Invalid thickness changed output"); options.Plates.PlateThickness = 20;
                var cancelled = command.Run(context, options, new CancellationToken(true));
                Check(cancelled.Result == ExecutionResult.Failed && ids.SetEquals(ShapePlates(doc).Select(s => s.UniqueId)), "Cancellation changed plates");
                options.Plates.CreatePlateGeometry = false; run(new[] { host });
                Check(ids.SetEquals(ShapePlates(doc).Select(s => s.UniqueId)), "Disabled mode changed plates");
                options.Plates.CreatePlateGeometry = true;
                var patternElement = Pattern(doc, host);
                var material = (Material)doc.GetElement(((PlanarFace)host.GetGeometryObjectFromReference(HostObjectUtils.GetBottomFaces(host).First())).MaterialElementId);
                change("Remove surface pattern", () => material.SurfaceForegroundPatternId = ElementId.InvalidElementId);
                run(new[] { host }); Check(ShapePlates(doc).Count == 0, "Plate geometry retained after pattern removal");
                change("Restore surface pattern", () => material.SurfaceForegroundPatternId = patternElement.Id);
                run(new[] { host }); ids = ShapePlates(doc).Select(s => s.UniqueId).ToHashSet();
                change("Delete source host", () => doc.Delete(host.Id)); options.Delete = true;
                run(new[] { hosts.First(h => h.IsValidObject) });
                Check(!ShapePlates(doc).Any(s => ids.Contains(s.UniqueId)), "Orphan plates retained");
            }
            finally { Reset(); }
        });
        test("DirectShape plates: rotated definitions, equal bounds with different shapes and holes", () =>
        {
            Setup();
            try
            {
                var factory = new GeometryFactory();
                NetTopologySuite.Geometries.Polygon Rect(double x, double y, double w, double h) => factory.CreatePolygon(new[] {
                    new Coordinate(x,y), new Coordinate(x+w,y), new Coordinate(x+w,y+h), new Coordinate(x,y+h), new Coordinate(x,y) });
                PlateRegion Region(NetTopologySuite.Geometries.Polygon polygon) => new() { Footprint = polygon, Normal = XYZ.BasisZ, XAxis = XYZ.BasisX };
                var a = PlateShape.Create(Region(Rect(0, 0, 2, 3)), 0.1);
                var b = PlateShape.Create(Region(Rect(12, 7, 3, 2)), 0.1);
                Check(a.Key == b.Key, "Rotated/translated rectangle created a different type");
                Check(a.Placement.Origin.DistanceTo(new XYZ(1, 1.5, -0.1)) < 1e-6, "Floor bottom center is incorrect");
                var ceilingRegion = Region(Rect(0, 0, 2, 3)); ceilingRegion.Normal = -XYZ.BasisZ;
                var ceiling = PlateShape.Create(ceilingRegion, 0.1);
                Check(ceiling.Key == a.Key, "Equal floor and ceiling plates failed to share a type");
                Check(ceiling.Placement.Origin.DistanceTo(new XYZ(1, -1.5, 0)) < 1e-6, "Ceiling bottom center is incorrect");
                var outer = Rect(0, 0, 2, 3); var inner = Rect(0.5, 1, 1, 1);
                var holed = factory.CreatePolygon((LinearRing)outer.ExteriorRing, new[] { (LinearRing)inner.ExteriorRing });
                var hole = PlateShape.Create(Region(holed), 0.1);
                Check(hole.Key != a.Key, "Different outlines with identical bounds shared a type");
                Check(Math.Abs(hole.Geometry().OfType<Solid>().Sum(s => s.Volume) - 0.5) < 1e-6, "Plate hole was filled or volume incorrect");
                var concave = factory.CreatePolygon(new[] { new Coordinate(0,0), new Coordinate(2,0), new Coordinate(2,1), new Coordinate(1,1), new Coordinate(1,3), new Coordinate(0,3), new Coordinate(0,0) });
                var cut = PlateShape.Create(Region(concave), 0.1);
                Check(cut.Key != a.Key && cut.Key != hole.Key, "Irregular cut geometry collapsed to a bounding rectangle");
                Check(Math.Abs(cut.Geometry().OfType<Solid>().Sum(s => s.Volume) - 0.4) < 1e-6, "Concave plate volume incorrect");
            }
            finally { Reset(); }
        });
    }
}
