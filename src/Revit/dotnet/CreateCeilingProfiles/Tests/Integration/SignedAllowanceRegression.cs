using CreateCeilingProfiles;

namespace CeilingProfilesIntegrationTests;

public sealed partial class RegressionCommand
{
    private static void RunSignedAllowanceTest(IRevitExtensionContext context, Args args, List<HostObject> hosts,
        CreateCeilingProfilesArgs options, CreateCeilingProfilesCommand command, Action<string, Action> test,
        Action<string, Action> change, Func<IEnumerable<HostObject>, string> run, CancellationToken token, List<string> log)
    {
        test("signed allowances clip ceilings and floors and preserve failed output", () =>
        {
            var doc = context.UIApplication.ActiveUIDocument.Document;
            var targets = hosts.Concat(CreateFloors(doc, hosts, change)).ToList();
            var data = new HatchAnalyzer().Analyze(doc, targets, token);
            try
            {
                options.UseFamily = false;
                options.Plates.CreatePlateGeometry = true;
                options.Allowances.AdditionalTop = options.Allowances.AdditionalBottom = 23;
                run(targets);
                var ids = targets.ToDictionary(h => h.Id, h => Shape(doc, h.Id).UniqueId);
                foreach (var host in targets)
                {
                    var face = data[host.Id].Faces.Single();
                    List<double> Depths() => Shape(doc, host.Id).get_Geometry(new Options()).OfType<Solid>()
                        .SelectMany(s => s.Faces.Cast<Face>()).SelectMany(f => f.Triangulate().Vertices)
                        .Select(p => (p - face.Origin).DotProduct(-face.Normal) * 304.8).ToList();
                    Check(Math.Abs(Depths().Min() + 23) < 0.001, "Positive outward allowance did not retain the 23 mm stem");
                    options.Allowances.AdditionalTop = host is Ceiling ? 10 - face.Thickness * 304.8 : -5;
                    options.Allowances.AdditionalBottom = host is Ceiling ? -5 : 10 - face.Thickness * 304.8;
                    var validation = new List<ValidationResult>();
                    Check(Validator.TryValidateObject(options.Allowances, new ValidationContext(options.Allowances), validation, true),
                        "Signed values rejected by field validation");
                    run(new[] { host });
                    var depths = Depths();
                    Check(Math.Abs(depths.Min() - 5) < 0.001 && Math.Abs(depths.Max() - 10) < 0.001,
                        "Negative allowances did not trim geometry to 5..10 mm inside the host: " + host.Id);
                    Check(Shape(doc, host.Id).UniqueId == ids[host.Id], "Signed clipping replaced the profile ID");
                    Check(run(new[] { host }).Contains("| Geometry unchanged | 1 |"), "Signed clipping did not settle to no-op");
                }
                var first = targets[0];
                var before = Shape(doc, first.Id);
                var beforeVolume = Volume(before); var beforeSignature = Signature(before);
                var plateIds = ShapePlates(doc).Select(p => p.UniqueId).ToHashSet();
                options.Allowances.AdditionalTop = -data[first.Id].Faces.Single().Thickness * 304.8 - 1;
                options.Allowances.AdditionalBottom = 0;
                context.UIApplication.ActiveUIDocument.Selection.SetElementIds(new[] { first.Id });
                var invalid = command.Run(context, options, token);
                Check(invalid.Result == ExecutionResult.Failed && invalid.AsText()!.Contains("no positive clipping thickness"),
                    "Crossed clipping limits did not produce a clear failure");
                Check(before.UniqueId == ids[first.Id] && Signature(before) == beforeSignature && Math.Abs(Volume(before) - beforeVolume) < 1e-8,
                    "Invalid clipping changed the existing profile");
                Check(plateIds.SetEquals(ShapePlates(doc).Select(p => p.UniqueId)), "Invalid clipping changed plate IDs");
                log.Add("Signed clipping verified on 10 ceilings and 6 floors: positive outward allowance reaches -23 mm local Y; inward trimming gives 5..10 mm local Y. Profile IDs retained, reruns unchanged, crossed limits preserve prior output.");
            }
            finally
            {
                options.UseFamily = true; options.Profile = args.Profile;
                options.Allowances.AdditionalTop = options.Allowances.AdditionalBottom = 0;
                options.Plates.CreatePlateGeometry = false;
            }
        });
    }
}
