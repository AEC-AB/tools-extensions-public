using CreateCeilingProfiles;
using CreateCeilingProfiles.Models;

namespace CeilingProfilesIntegrationTests;

public sealed partial class RegressionCommand
{
    private static void RunPlateClearanceTest(IRevitExtensionContext context, List<HostObject> hosts, CreateCeilingProfilesArgs options,
        CreateCeilingProfilesCommand command, Action<string, Action> test, Action<string, Action> change,
        Func<IEnumerable<HostObject>, string> run, CancellationToken token, List<string> log)
    {
        test("plate clearance: default section uses its vertical web rather than its lower flange", () =>
        {
            var args = new CreateCeilingProfilesArgs { Plates = new PlateSettings { CreatePlateGeometry = true, PlateThickness = 20 } };
            var side = 600 / 304.8; var half = side / 2;
            var data = new HatchAnalyze();
            data.Faces.Add(new PatternFace
            {
                Reference = "measured plate fixture", Origin = XYZ.Zero, Normal = -XYZ.BasisZ, Thickness = 60 / 304.8,
                Boundaries = new() { Rectangle(0, 0, side, side) },
                ProfileLines = new() { Line.CreateBound(new XYZ(half, 0, 0), new XYZ(half, side, 0)),
                    Line.CreateBound(new XYZ(0, half, 0), new XYZ(side, half, 0)) }
            });
            using var profile = DefaultProfile.Create();
            var defaultPlates = PlateLayout.Compute(hosts[0], data, profile, args, token);
            Check(args.Plates.PlateMargin == 1 && defaultPlates.Count == 4 && defaultPlates.All(p => Math.Abs(p.Width * 304.8 - 294) < 0.01 && Math.Abs(p.Height * 304.8 - 294) < 0.01), "Default 1 mm clearance was not applied per edge");
            args.Plates.PlateMargin = 0;
            var plates = PlateLayout.Compute(hosts[0], data, profile, args, token);
            Check(plates.Count == 4, "Expected four individual plate regions");
            var widths = plates.Select(p => p.Width * 304.8).ToArray();
            var heights = plates.Select(p => p.Height * 304.8).ToArray();
            Check(widths.Concat(heights).All(d => Math.Abs(d - 296) < 0.01),
                "Expected 296 mm plates against the 4 mm vertical web; actual widths: " + string.Join(", ", widths.Select(d => d.ToString("F3"))));
            foreach (var bottom in new[] { 0.0, 10.0, 23.0 })
            {
                args.Allowances.AdditionalBottom = bottom;
                var adjusted = PlateLayout.Compute(hosts[0], data, profile, args, token);
                Check(adjusted.Count == 4 && adjusted.All(p => Math.Abs(p.Width * 304.8 - 296) < 0.01), "Flange below the plate body affected plate width");
            }
            args.Plates.PlateMargin = 3;
            var clearance = PlateLayout.Compute(hosts[0], data, profile, args, token);
            Check(clearance.Count == 4 && clearance.All(p => Math.Abs(p.Width * 304.8 - 290) < 0.01 && Math.Abs(p.Height * 304.8 - 290) < 0.01), "3 mm clearance was not applied per edge");
            var floor = CreateFloors(context.UIApplication.ActiveUIDocument.Document, hosts, change)[0];
            data.Faces[0].Normal = XYZ.BasisZ;
            args.Allowances.AdditionalTop = 23;
            Check(PlateLayout.Compute(floor, data, profile, args, token).All(p => Math.Abs(p.Width * 304.8 - 290) < 0.01), "Floor clearance differs from ceiling clearance");
            data.Faces[0].Normal = -XYZ.BasisZ;
            // Material genuinely inside the plate still requires its full width.
            args.Plates.PlateMargin = 0;
            using var flangeInside = Rectangle(-30 / 304.8, 1 / 304.8, 30 / 304.8, 3 / 304.8);
            Check(PlateLayout.Compute(hosts[0], data, flangeInside, args, token).All(p => Math.Abs(p.Width * 304.8 - 240) < 0.01), "Profile material inside the plate body was ignored");
            data.Faces[0].ProfileLines = new() { Line.CreateBound(new XYZ(half, 100 / 304.8, 0), new XYZ(half, 200 / 304.8, 0)) };
            args.Plates.PlateMargin = 3;
            var dash = PlateLayout.Compute(hosts[0], data, profile, args, token);
            var endpoint = new NetTopologySuite.Geometries.GeometryFactory().CreatePoint(new NetTopologySuite.Geometries.Coordinate(half, -200 / 304.8));
            Check(Math.Abs(dash.Min(p => p.Footprint.Distance(endpoint)) * 304.8 - 3) < 0.01, "Margin did not clear the finite dash end");
            log.Add("Measured 296 x 296 mm plates at zero clearance and 290 x 290 mm at 3 mm per edge on a 300 mm grid; floor orientation, lower flange contact, occupied flanges and dash-end clearance verified.");
        });

        test("plate clearance: changed margins update only plates, preserve IDs and validate inputs", () =>
        {
            var doc = context.UIApplication.ActiveUIDocument.Document;
            var oldFamily = options.UseFamily; var oldPlates = options.Plates.CreatePlateGeometry; var oldMargin = options.Plates.PlateMargin;
            try
            {
                options.UseFamily = false; options.Plates.CreatePlateGeometry = true; options.Plates.PlateMargin = 0;
                var host = hosts.First(h => h.Id == new ElementId(296934));
                run(new[] { host });
                List<DirectShape> Plates() => ShapePlates(doc).Where(p => p.GetEntity(Autodesk.Revit.DB.ExtensibleStorage.Schema.Lookup(PlateDirectShapes.InstanceSchemaId)).Get<ElementId>("Host") == host.Id).ToList();
                var ids = Plates().Select(p => p.UniqueId).ToHashSet();
                var volume = Plates().Sum(PlateVolume);
                var shape = Shape(doc, host.Id); var profileId = shape.UniqueId; var signature = Signature(shape);
                options.Plates.PlateMargin = 3;
                var updated = run(new[] { host });
                Check(updated.Contains("| Geometry unchanged | 1 |"), "A plate-only margin edit regenerated the profile");
                Check(Shape(doc, host.Id).UniqueId == profileId && Signature(Shape(doc, host.Id)) == signature, "Margin changed the profile ID or signature");
                Check(Plates().Count > 0 && Plates().Sum(PlateVolume) < volume, "Increasing margin did not shrink plates");
                Check(Plates().All(p => ids.Contains(p.UniqueId)), "Margin edit replaced retained plates");
                var repeated = run(new[] { host });
                Check(repeated.Contains("| DirectShape plates updated | 0 |"), "Margin rerun did not settle to no-op");
                ids = Plates().Select(p => p.UniqueId).ToHashSet();
                foreach (var invalid in new[] { -1.0, double.NaN, double.PositiveInfinity, 1001.0 })
                {
                    options.Plates.PlateMargin = invalid;
                    var result = command.Run(context, options, token);
                    Check(result.Result == ExecutionResult.Failed && result.AsText()!.Contains("Plate margin"), "Invalid plate margin accepted");
                    Check(ids.SetEquals(Plates().Select(p => p.UniqueId)), "Invalid margin changed existing output");
                }
                log.Add("Plate margin edits shrink output and retain profile/plate identities; repeated runs are unchanged and invalid margins preserve output.");
            }
            finally { options.UseFamily = oldFamily; options.Plates.CreatePlateGeometry = oldPlates; options.Plates.PlateMargin = oldMargin; }
        });
    }
}
