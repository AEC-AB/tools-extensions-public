using System.IO;
using System.Text.RegularExpressions;
using CreateCeilingProfiles;

namespace CeilingProfilesIntegrationTests;

public sealed partial class RegressionCommand
{
    private static void RunIfcDwgTests(IRevitExtensionContext context, Args args, List<HostObject> hosts,
        CreateCeilingProfilesCommand command, Action<string, Action> test, CancellationToken token, List<string> log)
    {
        test("ifc dwg: STEP classification, Unicode and incomplete-file protection", () =>
        {
            var path = Path.GetTempFileName();
            try
            {
                // Minimal metadata-only fixture: geometry is intentionally outside this parser's responsibility.
                const string records = """
                    ISO-10303-21;
                    DATA;
                    /* Ignore ; and ' inside comments. */
                    #1=IFCBUILDINGSTOREY('level',$,'Etasje \X2\00D8\X0\; nord',$,$,$,$,$,.ELEMENT.,0.);
                    #2=IFCCOVERING('direct',$,'a,b; c''d',$,$,$,$,$,.CEILING.);
                    #3=IFCCOVERING('typed',$,$,$,$,$,$,$,.NOTDEFINED.);
                    #4=IFCCOVERINGTYPE('type',$,$,$,$,$,$,$,$,.CEILING.);
                    #5=IFCRELDEFINESBYTYPE('r',$,$,$,(#3),#4);
                    #6=IFCRELCONTAINEDINSPATIALSTRUCTURE('r',$,$,$,(#2,#7),#1);
                    #7=IFCELEMENTASSEMBLY('assembly',$,$,$,$,$,$,$,$,$);
                    #8=IFCRELAGGREGATES('r',$,$,$,#7,(#3));
                    #9=IFCCOVERING('floor',$,$,$,$,$,$,$,.FLOORING.);
                    ENDSEC;
                    END-ISO-10303-21;
                    """;
                File.WriteAllText(path, records);
                var index = IfcCeilingIndex.Read(path, token);
                Check(index.StoreyByGuid.Count == 2 && index.StoreyByGuid["direct"] == "Etasje Ø; nord" && index.StoreyByGuid["typed"] == "Etasje Ø; nord", "IFC metadata classification/containment/Unicode parsing failed");
                File.WriteAllText(path, records.Replace("IFCELEMENTASSEMBLY('assembly',$,$,$,$,$,$,$,$,$)", "IFCCOVERING('assembly',$,$,$,$,$,$,$,.CEILING.)"));
                var aggregated = IfcCeilingIndex.Read(path, token);
                Check(aggregated.StoreyByGuid.Count == 2 && aggregated.StoreyByGuid.ContainsKey("assembly") && !aggregated.StoreyByGuid.ContainsKey("typed"), "Ceiling assembly and its child would be generated twice");
                void Reject(string text, string message)
                {
                    File.WriteAllText(path, text); var rejected = false;
                    try { IfcCeilingIndex.Read(path, token); } catch (InvalidOperationException) { rejected = true; }
                    Check(rejected, message);
                }
                Reject(records.Replace("END-ISO-10303-21;", ""), "Truncated IFC accepted");
                Reject(records.Replace("(#2,#7),#1", "(#2),#1"), "Ceiling without storey accepted");
                Reject(records.Replace("'typed'", "'direct'"), "Duplicate GlobalId accepted");
                Reject(records.Replace("ENDSEC;", "#10=IFCBUILDINGSTOREY('second',$,'Etasje \\X2\\00D8\\X0\\; nord',$,$,$,$,$,.ELEMENT.,0.);\n#11=IFCRELCONTAINEDINSPATIALSTRUCTURE('r',$,$,$,(#3),#10);\nENDSEC;"), "Ambiguous duplicate storey names accepted");
            }
            finally { File.Delete(path); }
        });
        test("ifc dwg: geometry, storeys, slopes and rotated grid placement", () =>
        {
            var settings = FixtureSettings(args.IfcDwgFolder);
            var doc = context.UIApplication.ActiveUIDocument.Document;
            var native = new HatchAnalyzer().Analyze(doc, hosts, token);
            var openDocuments = context.UIApplication.Application.Documents.Size;
            using (var source = IfcDwgSource.Read(context.UIApplication, settings, token))
            {
                Check(source.Sources.Count == 11, "Expected eleven IFC ceilings on two storeys");
                Check(source.Sources.All(s => source.Geometry[s.Key].Error == null), "IFC geometry/grid analysis failed");
                foreach (var item in source.Sources)
                {
                    var data = source.Geometry[item.Key];
                    var tag = item.Host.LookupParameter("Tag")?.AsString() ?? item.Host.LookupParameter("IfcTag")?.AsString();
                    Check(data.Faces.Count == 1, $"Ceiling '{item.Host.Name}', tag '{tag}' has {data.Faces.Count} undersides: {string.Join("; ", data.Faces.Select(f => f.Normal + " @ " + f.Origin.Z))}");
                    var host = hosts.FirstOrDefault(h => h.Id.ToString() == tag);
                    if (host == null)
                    {
                        Check(Math.Abs(data.Faces.Single().Origin.Z * 304.8 - 16600) < 0.01, "Second-level ceiling did not use its IFC height");
                        Check(data.Faces.Single().ProfileLines.Count >= 22, "Second-level grid missing");
                        continue;
                    }
                    var expected = native[host.Id].Faces.Single(); var actual = data.Faces.Single();
                    Check(actual.Normal.IsAlmostEqualTo(expected.Normal), "IFC underside normal changed");
                    Check(Math.Abs((actual.Origin - expected.Origin).DotProduct(expected.Normal)) < 1e-5, "IFC underside height changed");
                    var length = actual.ProfileLines.Sum(l => l.Length); var expectedLength = expected.ProfileLines.Sum(l => l.Length);
                    Check(Math.Abs(length - expectedLength) < 0.02, $"Host {host.Id}: IFC/DWG grid length differs from native pattern ({length} vs {expectedLength})");
                    var face = (PlanarFace)host.GetGeometryObjectFromReference(Reference.ParseFromStableRepresentation(doc, expected.Reference));
                    foreach (var line in actual.ProfileLines)
                    {
                        var projection = face.Project(line.Evaluate(0.5, true));
                        Check(projection != null && face.IsInside(projection.UVPoint), "DWG grid escaped its IFC ceiling footprint");
                    }
                }
            }
            Check(context.UIApplication.Application.Documents.Size == openDocuments, "IFC document was left open");
            Check(IfcDwgSource.AssignLevel("custom.dwg", new() { ["custom.dwg"] = "2. Etasje" }, new[] { "1. Etasje", "2. Etasje" }) == "2. Etasje", "Explicit DWG level mapping failed");
            var ambiguous = false;
            try { IfcDwgSource.AssignLevel("custom.dwg", null, new[] { "1. Etasje", "2. Etasje" }); } catch (InvalidOperationException) { ambiguous = true; }
            Check(ambiguous, "Ambiguous DWG level was guessed");
            log.Add("11 IFC ceilings: native underside heights/normals and total grid lengths match, including rotated/sloped ceilings and overlapping plans on two storeys.");
        });

        test("ifc dwg: regeneration, file edits, orphan cleanup and error preservation", () =>
        {
            // Historical file-import fixture, separate from production placed-source selection.
            command = new CreateCeilingProfilesCommand { OpenIfcDocument = path =>
            {
                using var importOptions = new Autodesk.Revit.DB.IFC.IFCImportOptions { Intent = Autodesk.Revit.DB.IFC.IFCImportIntent.Reference, AutoJoin = false, ForceImport = true };
                return context.UIApplication.Application.OpenIFCDocument(path, importOptions);
            } };
            var settings = FixtureSettings(args.IfcDwgFolder);
            var folder = Path.Combine(args.IfcDwgFolder, "regression-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
            File.Copy(settings.IfcFile, Path.Combine(folder, "Ceilings.ifc"));
            foreach (var file in settings.DwgFiles) File.Copy(file, Path.Combine(folder, Path.GetFileName(file)));
            settings = FixtureSettings(folder);
            var options = new CreateCeilingProfilesArgs { Mode = SelectMode.IfcAndDwg, IfcDwg = settings, Delete = true, Plates = new() { CreatePlateGeometry = true } };
            var doc = context.UIApplication.ActiveUIDocument.Document; var key = Path.GetFullPath(settings.IfcFile).ToUpperInvariant();
            List<DirectShape> Output() => new FilteredElementCollector(doc).OfClass(typeof(DirectShape)).Cast<DirectShape>().Where(s => HostSource.IfcIdentity(s)?.File == key).ToList();
            string Run()
            {
                var result = command.Run(context, options, token);
                Check(result.Result == ExecutionResult.Succeeded, result.AsText() ?? "IFC run failed"); return result.AsText()!;
            }
            Run();
            var before = Output();
            var profiles = before.Where(s => s.ApplicationId == "COWI.CreateCeilingProfiles").ToDictionary(s => s.UniqueId, s => s.get_BoundingBox(null).Min.Z);
            Check(profiles.Count == 11, "Initial IFC profiles missing");
            var ids = before.Select(s => s.UniqueId).ToHashSet();
            var platesByHost = before.Where(s => s.ApplicationId == "COWI.SurfacePlate").GroupBy(s => HostSource.IfcIdentity(s)!.Value.GlobalId)
                .ToDictionary(g => g.Key, g => g.Select(s => s.UniqueId).ToHashSet());
            Check(Run().Contains("| Geometry unchanged | 11 |"), "Unchanged IFC rerun rebuilt profiles");
            Check(ids.SetEquals(Output().Select(s => s.UniqueId)), "Unchanged IFC rerun replaced output IDs");
            var text = File.ReadAllText(settings.IfcFile);
            Check(text.Contains("IFCCARTESIANPOINT((0.,0.,10000.))"), "Unexpected fixture IFC level placement");
            File.WriteAllText(settings.IfcFile, text.Replace("IFCCARTESIANPOINT((0.,0.,10000.))", "IFCCARTESIANPOINT((0.,0.,10500.))"));
            var moved = Run();
            Check(moved.Contains("| Regenerated in place | 10 |") && moved.Contains("| Geometry unchanged | 1 |"), "IFC height edit changed the wrong storeys");
            var afterMove = Output();
            Check(ids.SetEquals(afterMove.Select(s => s.UniqueId)), "IFC height edit replaced IDs");
            Check(afterMove.Where(s => profiles.ContainsKey(s.UniqueId)).Count(s => Math.Abs((s.get_BoundingBox(null).Min.Z - profiles[s.UniqueId]) * 304.8 - 500) < 0.01) == 10, "Profiles did not follow the 500 mm IFC geometry height edit");
            ExportShiftedGrid(context, hosts, settings.DwgFiles[0], 25 / 304.8, token);
            var changed = Run();
            Check(changed.Contains("| Regenerated in place | 10 |") && changed.Contains("| Geometry unchanged | 1 |"), "DWG edit changed the wrong storeys");
            Check(profiles.Keys.All(id => Output().Any(s => s.UniqueId == id)), "DWG edit replaced profile IDs");
            foreach (var batch in Output().Where(s => s.ApplicationId == "COWI.SurfacePlate").GroupBy(s => HostSource.IfcIdentity(s)!.Value.GlobalId))
                Check(batch.Count(s => platesByHost[batch.Key].Contains(s.UniqueId)) == Math.Min(batch.Count(), platesByHost[batch.Key].Count), "DWG edit failed to reuse the available plate IDs on its host");
            var missingPath = settings.DwgFiles[0]; settings.DwgFiles[0] = Path.Combine(folder, "missing.dwg");
            var stable = Output().Select(s => s.UniqueId).ToHashSet();
            Check(command.Run(context, options, token).Result == ExecutionResult.Failed, "Missing DWG accepted");
            Check(stable.SetEquals(Output().Select(s => s.UniqueId)), "Missing source deleted output"); settings.DwgFiles[0] = missingPath;
            var currentText = File.ReadAllText(settings.IfcFile);
            var entity = Regex.Match(currentText, @"IFCCOVERING\('([^']+)'[^\r\n]+\.CEILING\.\);");
            Check(entity.Success, "No ceiling to remove from IFC test"); var removedGuid = entity.Groups[1].Value;
            var survivingIds = Output().Where(s => HostSource.IfcIdentity(s)?.GlobalId != removedGuid).Select(s => s.UniqueId).ToHashSet();
            File.WriteAllText(settings.IfcFile, currentText.Replace(entity.Value, entity.Value.Replace(".CEILING.", ".FLOORING.")));
            Run();
            Check(Output().All(s => HostSource.IfcIdentity(s)?.GlobalId != removedGuid), "Removed IFC ceiling output was not cleaned up");
            Check(survivingIds.SetEquals(Output().Select(s => s.UniqueId)), "IFC cleanup changed surviving output IDs");
            log.Add($"IFC height and DWG grid edits retained profile IDs; unchanged rerun preserved {ids.Count} output IDs; missing-file protection and GlobalId-based cleanup passed.");
        });
    }

    private static IfcDwgSettings FixtureSettings(string folder)
    {
        Check(!string.IsNullOrWhiteSpace(folder), "Set IfcDwgFolder to the exported fixture directory");
        return new() { IfcFile = Path.Combine(folder, "Ceilings.ifc"), DwgFiles = new() { Path.Combine(folder, "1. Etasje.dwg"), Path.Combine(folder, "2. Etasje.dwg") } };
    }

    private static void ExportShiftedGrid(IRevitExtensionContext context, List<HostObject> hosts, string path, double shift, CancellationToken token)
    {
        var doc = context.UIApplication.ActiveUIDocument.Document;
        var data = new HatchAnalyzer().Analyze(doc, hosts, token);
        using var group = new TransactionGroup(doc, "Shifted DWG test"); group.Start();
        try
        {
            ViewDrafting view;
            using (var transaction = new Transaction(doc, "Shift grid lines"))
            {
                transaction.Start();
                var type = new FilteredElementCollector(doc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>().First(t => t.ViewFamily == ViewFamily.Drafting);
                view = ViewDrafting.Create(doc, type.Id); view.Scale = 1;
                foreach (var line in data.Values.SelectMany(d => d.Faces).SelectMany(f => f.ProfileLines))
                {
                    var a = line.GetEndPoint(0); var b = line.GetEndPoint(1);
                    doc.Create.NewDetailCurve(view, Line.CreateBound(new XYZ(a.X + shift, a.Y, 0), new XYZ(b.X + shift, b.Y, 0)));
                }
                Check(transaction.Commit() == TransactionStatus.Committed, "Could not prepare shifted DWG");
            }
            using var options = new DWGExportOptions { TargetUnit = ExportUnit.Millimeter, SharedCoords = false, MergedViews = true };
            Check(doc.Export(Path.GetDirectoryName(path)!, Path.GetFileNameWithoutExtension(path), new List<ElementId> { view.Id }, options), "Could not export shifted DWG");
        }
        finally { group.RollBack(); }
    }
}
