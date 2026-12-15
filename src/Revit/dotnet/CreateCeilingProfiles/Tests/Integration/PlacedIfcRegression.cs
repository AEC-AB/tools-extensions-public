using CreateCeilingProfiles;

namespace CeilingProfilesIntegrationTests;

public sealed partial class RegressionCommand
{
    private static IExtensionResult RunPlacedIfcTests(IRevitExtensionContext context, CancellationToken token)
    {
        var ui = context.UIApplication; var doc = ui.ActiveUIDocument.Document;
        var log = new List<string>();
        using var group = new TransactionGroup(doc, "Placed IFC regression"); group.Start();
        try
        {
            var links = new IfcLinkCollector().Get(ui, new());
            Check(links.Count == 1, "Fixture needs one loaded IFC link");
            var drawings = new GridImportCollector().Get(ui, new());
            Check(drawings.Count == 3, "Fixture needs the three T-A-200 DWG imports");
            var link = (RevitLinkInstance)doc.GetElement(links.Keys.Single());
            var linkedDoc = link.GetLinkDocument();
            var options = new CreateCeilingProfilesArgs { Mode = SelectMode.IfcAndDwg, IfcLink = link.UniqueId, OverrideGridLevels = true,
                GridImports = drawings.Keys.ToList(), IfcDwg = new() { PanelJointGap = 2 },
                GridLayers = new() { "266- Himling og innvendig overflate(Nye konstruksjoner)", "256- Faste himlinger og overflatebehandling(Nye konstruksjoner)" },
                Plates = new() { CreatePlateGeometry = true, PlateMargin = 1.5 } };
            foreach (var id in options.GridImports)
            {
                var name = GridImportCollector.Name((ImportInstance)doc.GetElement(id));
                var level = Enumerable.Range(1, 3).Select(i => i + ". etasje").Single(l => name.Contains(l));
                options.GridLevels[id] = level;
            }
            Check(typeof(IfcDwgSettings).GetProperties().All(p => p.Name != "IfcFile" && p.Name != "DwgFiles"), "File pickers remain public inputs");
            var layers = new GridLayerCollector().Get(ui, options);
            Check(options.GridLayers.All(layers.ContainsKey), "Selected DWG grid layers missing from collector");
            Check(new GridLayerCollector().Get(ui, new()).Count == 0, "Layer collector included unselected drawings");
            Check(layers.Keys.Distinct(StringComparer.OrdinalIgnoreCase).Count() == layers.Count, "Duplicate layer options");
            log.Add("PASS grid layer collector lists selected import layers once and excludes unselected imports.");
            var storeys = options.GridLevels.Values.Distinct().ToList();
            var storeyOptions = new IfcStoreyCollector().Get(ui, options);
            Check(storeys.ToHashSet().SetEquals(storeyOptions.Keys), "IFC collector does not match the three ceiling storeys");
            Check(storeyOptions.All(p => p.Key == p.Value), "IFC mapping values must preserve canonical storey names");
            Check(new IfcStoreyCollector().Get(ui, new()).Count == 0, "Storey collector included an unselected IFC link");
            log.Add("PASS IFC mapping value collector lists only the selected link's ceiling storeys with canonical names.");
            var drawing = (ImportInstance)doc.GetElement(options.GridImports[0]);
            var target = options.GridLevels[drawing.UniqueId];
            var linkedLevel = new FilteredElementCollector(linkedDoc).OfClass(typeof(Level)).Cast<Level>().Single(l => l.Name == target);
            Check(!new CreateCeilingProfilesArgs().OverrideGridLevels, "Manual mapping should be off by default");
            using (var t = new Transaction(doc, "Test automatic DWG level mapping"))
            {
                t.Start(); drawing.Pinned = false;
                var reference = Level.Create(doc, link.GetTotalTransform().OfPoint(new XYZ(0, 0, linkedLevel.ProjectElevation)).Z);
                reference.Name = "DWG elevation regression";
                // Work Plane parameter exposed by ImportInstance in the fixture.
                Check(drawing.get_Parameter((BuiltInParameter)(-1007702)).Set(reference.Id), "Cannot set DWG reference level");
                doc.Regenerate();
                Check(IfcDwgSource.AssignPlacedLevel(drawing, link, storeys, null) == target, "Placed-elevation match failed");
                reference.Name = target;
                Check(IfcDwgSource.AssignPlacedLevel(drawing, link, storeys, null) == target, "Reference-level name match failed");
                var other = storeys.First(s => s != target);
                Check(IfcDwgSource.AssignPlacedLevel(drawing, link, storeys, new() { [drawing.UniqueId] = other }) == other, "Manual override did not take precedence");
                Check(IfcDwgSource.AssignPlacedLevel(drawing, link, storeys, new()) == target, "Partial override did not fall back to automatic mapping");
                reference.Name = "Unmatched level"; reference.Elevation += 100;
                var rejected = false;
                try { IfcDwgSource.AssignPlacedLevel(drawing, link, storeys, null); }
                catch (InvalidOperationException ex) { rejected = ex.Message.Contains("Override level mapping"); }
                Check(rejected, "Unmatched reference level was guessed");
                t.RollBack();
            }
            log.Add("PASS automatic reference-level name/elevation mapping, manual override, partial override and unmatched-level protection.");
            log.Add("PASS root IFC-link and DWG-import collectors identify placed instances; no public file inputs.");
            var openDocs = ui.Application.Documents.Size;
            var views = new FilteredElementCollector(doc).OfClass(typeof(View)).GetElementCount();
            var command = new CreateCeilingProfilesCommand();
            string Run()
            {
                var result = command.Run(context, options, token);
                Check(result.Result == ExecutionResult.Succeeded, result.AsText() ?? "Generation failed");
                Check(ui.Application.Documents.Size == openDocs && linkedDoc.IsValidObject, "Loaded source document was closed or another document opened");
                Check(new FilteredElementCollector(doc).OfClass(typeof(View)).GetElementCount() == views, "Temporary views were created");
                return result.AsText()!;
            }
            List<DirectShape> Output() => new FilteredElementCollector(doc).OfClass(typeof(DirectShape)).Cast<DirectShape>()
                .Where(s => HostSource.IfcIdentity(s)?.File == "LINK:" + link.UniqueId).ToList();
            var first = Run(); var output = Output();
            var profiles = output.Where(s => s.ApplicationId == "COWI.CreateCeilingProfiles").ToList();
            Check(profiles.All(s => s.GetTypeId() != ElementId.InvalidElementId), "Profiles have no type: Revit Select All Instances is disabled");
            Check(profiles.Select(s => s.GetTypeId()).Distinct().Count() == 1, "Profiles do not share a selectable type");
            Check(output.Where(s => s.ApplicationId == "COWI.SurfacePlate").All(s => s.GetTypeId() != profiles[0].GetTypeId()), "Profile selection includes plates");
            Check(output.Count(s => s.ApplicationId == "COWI.CreateCeilingProfiles") == 132, "Expected 132 profiles");
            var ids = output.Select(s => s.UniqueId).ToHashSet();
            Check(Run().Contains("| Geometry unchanged | 132 |") && ids.SetEquals(Output().Select(s => s.UniqueId)), "Unchanged run changed geometry or IDs");
            log.Add($"PASS 132 ceilings; {output.Count(s => s.ApplicationId == "COWI.SurfacePlate")} plates; unchanged rerun retained all {ids.Count} IDs; no temporary imports/documents/views.");
            XYZ Center(DirectShape s)
            {
                using var g = s.get_Geometry(new Options()); return g.OfType<GeometryInstance>().Single().Transform.Origin;
            }
            var centers = output.Where(s => s.ApplicationId == "COWI.SurfacePlate").ToDictionary(s => s.UniqueId, Center);
            var translation = new XYZ(13, -7, 2);
            const double angle = 0.13;
            var expected = Transform.CreateRotation(XYZ.BasisZ, angle).Multiply(Transform.CreateTranslation(translation));
            using (var t = new Transaction(doc, "Move IFC and DWG instances"))
            {
                t.Start();
                var moveIds = options.GridImports.Select(id => doc.GetElement(id).Id).Append(link.Id).ToList();
                foreach (var id in moveIds) doc.GetElement(id).Pinned = false;
                ElementTransformUtils.MoveElements(doc, moveIds, translation);
                using var axis = Line.CreateBound(XYZ.Zero, XYZ.BasisZ);
                ElementTransformUtils.RotateElements(doc, moveIds, axis, angle); t.Commit();
            }
            Check(Run().Contains("| Regenerated in place | 132 |"), "Placed transform did not regenerate all profiles");
            Check(ids.SetEquals(Output().Select(s => s.UniqueId)), "Moving sources replaced IDs");
            foreach (var plate in Output().Where(s => centers.ContainsKey(s.UniqueId)))
                Check(Center(plate).DistanceTo(expected.OfPoint(centers[plate.UniqueId])) < 0.1 / 304.8, "Plate did not follow link translation/rotation");
            log.Add("PASS translated/rotated link and imports regenerate in place; plate centers match the placement transform.");
            var selected = options.GridImports; options.GridImports = new() { "missing-import" };
            Check(command.Run(context, options, token).Result == ExecutionResult.Failed && ids.SetEquals(Output().Select(s => s.UniqueId)), "Missing drawing changed existing output");
            options.GridImports = selected; options.IfcLink = string.Empty;
            Check(command.Run(context, options, token).Result == ExecutionResult.Failed && ids.SetEquals(Output().Select(s => s.UniqueId)), "Missing link changed existing output");
            log.Add("PASS missing selectors preserve all existing output.");
            return Result.Text.Succeeded(string.Join("\n", log) + "\nAll model changes rolled back.");
        }
        catch (Exception ex) { return Result.Text.Failed(string.Join("\n", log) + "\nFAIL: " + ex.Message); }
        finally { group.RollBack(); }
    }
}
