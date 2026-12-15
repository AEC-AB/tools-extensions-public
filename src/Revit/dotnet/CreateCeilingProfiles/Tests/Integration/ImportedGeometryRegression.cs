using CreateCeilingProfiles;
using CreateCeilingProfiles.Models;
using CW.Assistant.Extensions.Revit.Services;
using NetTopologySuite.Geometries;
using NetTopologySuite.IO;

namespace CeilingProfilesIntegrationTests;

public sealed partial class RegressionCommand
{
    private static void RunImportedGeometryTests(IRevitExtensionContext context, List<HostObject> hosts,
        Action<string, Action> test, Action<string, Action> change, CancellationToken token)
    {
        var doc = context.UIApplication.ActiveUIDocument.Document;
        PatternFace Rectangle(double left, double right, double z = 0)
        {
            var points = new[] { new XYZ(left, 0, z), new XYZ(right, 0, z), new XYZ(right, 600, z), new XYZ(left, 600, z) }.Select(p => p / 304.8).ToList();
            var loop = new CurveLoop();
            for (var i = 0; i < 4; i++) loop.Append(Line.CreateBound(points[i], points[(i + 1) % 4]));
            return new PatternFace { Origin = points[0], Normal = -XYZ.BasisZ, Thickness = 45 / 304.8, Boundaries = new() { loop } };
        }
        test("imported geometry: panel joints close without filling larger gaps or joining heights", () =>
        {
            var panels = new List<PatternFace> { Rectangle(0, 600), Rectangle(602, 1202), Rectangle(1222, 1822) };
            Check(IfcDwgSource.MergeCoplanar(panels, 0).Count() == 3, "Disabled joint allowance closed a gap");
            var merged = IfcDwgSource.MergeCoplanar(panels, 2 / 304.8).ToList();
            Check(merged.Count == 2, "2 mm joint did not close, or 20 mm opening was filled");
            Check(Math.Abs(merged.Sum(f => f.Boundaries.Sum(b => b.Sum(c => c.Length))) * 304.8 - (2 * (1202 + 600) + 2 * (600 + 600))) < 0.1,
                "Joint closing changed the outside dimensions");
            panels.Add(Rectangle(602, 1202, 100));
            Check(IfcDwgSource.MergeCoplanar(panels, 2 / 304.8).Count() == 3, "Panels at different heights were joined");
            var layers = IfcDwgSource.MergeCoplanar(new() { Rectangle(0, 600), Rectangle(0, 600, 45) }, 0).ToList();
            Check(layers.Count == 1 && Math.Abs(layers[0].Thickness * 304.8 - 90) < 0.01,
                "Touching compound layers created internal underside profiles or lost total thickness");
            Check(IfcDwgSource.MergeCoplanar(new() { Rectangle(0, 600), Rectangle(0, 600, 50) }, 0).Count() == 2,
                "Separated stacked ceilings were combined");
        });
        test("imported geometry: precision-step plate solids pass DirectShape validation", () =>
        {
            var outlines = new[] {
                "POLYGON ((-0.9711286 -0.2378281, -0.9711286 0.2378281, -0.8385827 0.1395997, -0.8385827 0.1395669, -0.8385499 0.1395669, -0.8385171 0.1395341, -0.8385171 0.1395669, 0.7952756 0.1395669, 0.7952756 0.1297244, 0.8018373 0.1297244, 0.8018373 0.1231627, 0.9711286 0.1231627, 0.9711286 -0.2378281, -0.9711286 -0.2378281))",
                "POLYGON ((-0.8333333 -0.7128117, -0.8333333 0.5763615, 0.6492126 0.5763615, 0.6492454 0.5763615, 0.6492782 0.5763615, 0.6492782 0.5763944, 0.8333333 0.7128117, 0.8333333 -0.7128117, -0.8333333 -0.7128117))" };
            change("Validate imported plate corners", () =>
            {
                foreach (var outline in outlines)
                {
                    var polygon = (Polygon)new WKTReader().Read(outline);
                    var definition = PlateShape.Create(new PlateRegion { Footprint = polygon, Normal = -XYZ.BasisZ, XAxis = XYZ.BasisX }, 20 / 304.8);
                    var type = DirectShapeType.Create(doc, "Precision regression " + Guid.NewGuid(), SurfaceGraphics.PlateCategory);
                    var geometry = definition.ValidatedGeometry(type, doc.Application.ShortCurveTolerance, ElementId.InvalidElementId);
                    Check(type.IsValidShape(geometry) && geometry.All(g => g is Solid), "Plate is not valid closed solid geometry");
                    type.SetShape(geometry);
                    var areaError = Math.Abs(geometry.Cast<Solid>().Sum(s => s.Volume) / definition.Thickness - definition.Polygon.Area);
                    Check(areaError <= definition.Polygon.Length * (0.011 / 304.8), "Plate repair exceeded definition precision");
                }
            });
        });
        test("imported geometry: tight straight perimeter retains clipped profile members", () =>
        {
            var points = new[] { new XYZ(0,0,0), new XYZ(4,0,0), new XYZ(4,4,0), new XYZ(2.02,4,0), new XYZ(2.02,3.98,0), new XYZ(1.98,3.98,0), new XYZ(1.98,4,0), new XYZ(0,4,0) };
            var loop = new CurveLoop();
            for (var i = 0; i < points.Length; i++) loop.Append(Line.CreateBound(points[i], points[(i + 1) % points.Length]));
            var data = new HatchAnalyze();
            data.Faces.Add(new PatternFace { Origin = XYZ.Zero, Normal = -XYZ.BasisZ, Thickness = 0.2, Boundaries = new() { loop } });
            using var profile = DefaultProfile.Create();
            var geometry = new DirectShapeCreator().ComputeProfileSolids(hosts[0], data, profile, new(), token);
            Check(geometry.Count > 0 && geometry.Cast<Solid>().Sum(s => s.Volume) > 0, "Tight perimeter lost its profiles");
        });
    }
}
