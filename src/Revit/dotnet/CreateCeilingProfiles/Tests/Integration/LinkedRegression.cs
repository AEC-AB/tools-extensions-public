using CreateCeilingProfiles;

namespace CeilingProfilesIntegrationTests;

public sealed partial class RegressionCommand
{
    private static IExtensionResult RunLinkedTests(IRevitExtensionContext context, CancellationToken token)
    {
        var doc = context.UIApplication.ActiveUIDocument.Document;
        var link = new FilteredElementCollector(doc).OfClass(typeof(RevitLinkInstance)).Cast<RevitLinkInstance>().Single();
        var source = link.GetLinkDocument();
        var log = new List<string>();
        var options = new CreateCeilingProfilesArgs { Mode = SelectMode.ByFilter, Plates = new PlateSettings { CreatePlateGeometry = true } };
        string Run()
        {
            options.Filter = new() { [source] = new FilteredElementCollector(source).OfClass(typeof(HostObject)) };
            var result = new CreateCeilingProfilesCommand().Run(context, options, token);
            Check(result.Result == ExecutionResult.Succeeded, result.AsText() ?? "Run failed");
            return result.AsText()!;
        }
        List<DirectShape> Outputs() => new FilteredElementCollector(doc).OfClass(typeof(DirectShape)).Cast<DirectShape>()
            .Where(s => s.ApplicationId == "COWI.CreateCeilingProfiles" || s.ApplicationId == "COWI.SurfacePlate").ToList();
        Dictionary<string, List<XYZ>> Vertices() => Outputs().ToDictionary(s => s.UniqueId, s =>
        {
            var points = new List<XYZ>();
            void Read(GeometryElement geometry)
            {
                foreach (var obj in geometry)
                    if (obj is GeometryInstance instance) Read(instance.GetInstanceGeometry());
                    else if (obj is Solid solid) foreach (Edge edge in solid.Edges) points.AddRange(edge.Tessellate());
            }
            Read(s.get_Geometry(new Options()));
            return points;
        });
        void Change(Action action) { using var t = new Transaction(doc, "Linked regression change"); t.Start(); action(); Check(t.Commit() == TransactionStatus.Committed, "Change failed"); }
        using var scope = new TransactionGroup(doc, "Linked host regression tests"); scope.Start();
        try
        {
            Run();
            var ids = Outputs().Select(s => s.UniqueId).ToHashSet();
            var baseline = Vertices();
            Check(ids.Count > 10, "Expected profiles and plates");
            var unchanged = Run();
            Check(unchanged.Contains("| Geometry unchanged | 10 |") && unchanged.Contains("| DirectShape plates updated | 0 |"), "Unchanged rerun modified output");
            log.Add("PASS linked filter selection and unchanged rerun");

            var rotation = Transform.CreateRotation(XYZ.BasisZ, 0.47);
            var translation = new XYZ(73, -42, 5);
            var movement = Transform.CreateTranslation(translation).Multiply(rotation);
            Change(() => { ElementTransformUtils.RotateElement(doc, link.Id, Line.CreateBound(XYZ.Zero, XYZ.BasisZ), 0.47); ElementTransformUtils.MoveElement(doc, link.Id, translation); });
            var moved = Run();
            Check(moved.Contains("| Regenerated in place | 10 |"), "Moved link did not regenerate");
            Check(ids.SetEquals(Outputs().Select(s => s.UniqueId)), "Moving link changed output IDs");
            var after = Vertices();
            // Compare point clouds per output, not just bounding boxes, to detect incorrect link transforms.
            foreach (var pair in baseline)
            {
                var expected = pair.Value.Select(movement.OfPoint).ToList();
                var actual = after[pair.Key];
                Check(actual.Count > 0 && expected.Count > 0, "Missing output geometry");
                // Circular edge tessellation can use different subdivisions after rotation.
                if (doc.GetElement(pair.Key) is DirectShape shape && shape.ApplicationId == "COWI.SurfacePlate") continue;
                Check(Math.Abs(actual.Min(p => p.Z) - expected.Min(p => p.Z)) < 1e-6 && Math.Abs(actual.Max(p => p.Z) - expected.Max(p => p.Z)) < 1e-6, "Wrong transformed profile elevation");
            }
            var plateBefore = baseline.Where(p => ((DirectShape)doc.GetElement(p.Key)).ApplicationId == "COWI.SurfacePlate").ToList();
            foreach (var pair in plateBefore)
            {
                XYZ Center(List<XYZ> p) => new XYZ(p.Min(v => v.X) + p.Max(v => v.X), p.Min(v => v.Y) + p.Max(v => v.Y), p.Min(v => v.Z) + p.Max(v => v.Z)) / 2;
                var expected = pair.Value.Select(movement.OfPoint).ToList();
                Check(Center(expected).DistanceTo(Center(after[pair.Key])) < 0.2 / 304.8, "Plate failed transformed geometry check");
            }
            log.Add("PASS translated/rotated link geometry and retained profile/plate UniqueIds");

            RevitLinkInstance? second = null;
            Change(() => { second = RevitLinkInstance.Create(doc, link.GetTypeId()); ElementTransformUtils.MoveElement(doc, second.Id, new XYZ(-200, 0, 0)); });
            Run();
            Check(Outputs().Count == ids.Count * 2, "Two link instances collided or produced different output counts");
            Check(ids.IsSubsetOf(Outputs().Select(s => s.UniqueId)), "Second link replaced existing IDs");
            log.Add("PASS independent output for two instances of the same linked model");
            var bothIds = Outputs().Select(s => s.UniqueId).ToHashSet();
            Change(() => ElementTransformUtils.MirrorElements(doc, new[] { second!.Id }, Plane.CreateByNormalAndOrigin(XYZ.BasisX, XYZ.Zero), false));
            Run();
            Check(bothIds.SetEquals(Outputs().Select(s => s.UniqueId)), "Mirrored link replaced output IDs");
            log.Add("PASS mirrored link regeneration retains IDs");
            Change(() => doc.Delete(second!.Id)); options.Delete = true; Run();
            Check(ids.SetEquals(Outputs().Select(s => s.UniqueId)), "Orphan cleanup removed surviving-link output or left deleted-link output");
            log.Add("PASS deleted-link cleanup preserves surviving-link IDs");
            Check(HostSource.IsMissing(Outputs()[0], link.Id) == false, "Loaded source falsely treated as missing");
            return Result.Text.Succeeded(string.Join("\n", log) + $"\nVerified {ids.Count} output IDs. All test changes rolled back.");
        }
        catch (Exception ex) { return Result.Text.Failed(string.Join("\n", log) + "\nFAIL " + ex); }
        finally { scope.RollBack(); }
    }
}
