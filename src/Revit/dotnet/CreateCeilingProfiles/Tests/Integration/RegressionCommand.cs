using Autodesk.Revit.DB.ExtensibleStorage;
using CreateCeilingProfiles;

namespace CeilingProfilesIntegrationTests;

public sealed class Args
{
    public string Profile { get; set; } = "Verification Profile: 24x30";
    public string TestFilter { get; set; } = string.Empty;
    public string IfcDwgFolder { get; set; } = string.Empty;
}

/// <summary>Run with Assistant MCP on a COPY of the AKER fixture. Every test rolls back.</summary>
public sealed partial class RegressionCommand : IRevitExtension<Args>
{
    private sealed class TemporaryViewCounter : IUpdater
    {
        private readonly UpdaterId id;
        public int Count { get; private set; }
        public TemporaryViewCounter(AddInId addInId) => id = new UpdaterId(addInId, Guid.NewGuid());
        public void Execute(UpdaterData data) => Count += data.GetAddedElementIds()
            .Count(elementId => data.GetDocument().GetElement(elementId) is ViewSection);
        public string GetAdditionalInformation() => "Read-only temporary-view counter for regression verification.";
        public ChangePriority GetChangePriority() => ChangePriority.Views;
        public UpdaterId GetUpdaterId() => id;
        public string GetUpdaterName() => "Ceiling profiles temporary-view verification";
    }

    private static readonly Guid SchemaId = new("17a406b8-2192-48c5-b312-8d2e45988b47");
    public IExtensionResult Run(IRevitExtensionContext context, Args args, CancellationToken token)
    {
        var ui = context.UIApplication.ActiveUIDocument;
        var doc = ui.Document;
        if (!doc.Title.Contains("verification", StringComparison.OrdinalIgnoreCase))
            return Result.Text.Failed("Run this harness only on a working copy with 'verification' in its name.");
        if (args.TestFilter == "export ifc dwg") return ExportIfcDwgFixture(context, args, token);
        if (args.TestFilter == "linked") return RunLinkedTests(context, token);
        if (args.TestFilter == "placed ifc") return RunPlacedIfcTests(context, token);
        if (args.TestFilter == "parameter copy") return RunParameterCopyTests(context, token);
        var hosts = new FilteredElementCollector(doc).OfClass(typeof(Ceiling)).Cast<HostObject>().ToList();
        if (hosts.Count != 10) return Result.Text.Failed("Expected the ten-ceiling AKER fixture.");
        var selected = ui.Selection.GetElementIds();
        var log = new List<string>(); var failures = 0;
        var command = new CreateCeilingProfilesCommand();
        var options = new CreateCeilingProfilesArgs { Mode = SelectMode.Preselected, UseFamily = true, Profile = args.Profile };
        string Run(IEnumerable<HostObject> targets)
        {
            token.ThrowIfCancellationRequested();
            ui.Selection.SetElementIds(targets.Select(h => h.Id).ToList());
            var result = command.Run(context, options, token);
            if (result.Result != ExecutionResult.Succeeded) throw new InvalidOperationException(result.AsText());
            Check(result is MarkdownExtensionResult, "Expected a native Markdown result");
            Check(result.AsText()!.Contains("### Profiles") && result.AsText()!.Contains("### Settings used"), "Report sections missing");
            return result.AsText()!;
        }
        void Test(string name, Action body)
        {
            if (!string.IsNullOrEmpty(args.TestFilter) && !name.Contains(args.TestFilter, StringComparison.OrdinalIgnoreCase)) return;
            using var scope = new TransactionGroup(doc, "Regression: " + name); scope.Start();
            try
            {
                body(); log.Add("PASS " + name);
            }
            catch (Exception ex) { failures++; log.Add("FAIL " + name + ": " + ex.Message); }
            finally { scope.RollBack(); }
        }
        void Change(string name, Action action)
        {
            using var t = new Transaction(doc, name); t.Start(); action();
            Check(t.Commit() == TransactionStatus.Committed, "Mutation was rolled back");
        }
        try
        {
            RunIfcDwgTests(context, args, hosts, command, Test, token, log);
            RunImportedGeometryTests(context, hosts, Test, Change, token);
            Test("pattern coordinates: every native grid segment lies on its host", () =>
            {
                var geometry = new HatchAnalyzer().Analyze(doc, hosts, token);
                foreach (var host in hosts)
                    foreach (var face in geometry[host.Id].Faces)
                    {
                        var native = (PlanarFace)host.GetGeometryObjectFromReference(Reference.ParseFromStableRepresentation(doc, face.Reference));
                        foreach (var line in face.ProfileLines)
                        {
                            var projection = native.Project(line.Evaluate(0.5, true));
                            Check(projection != null && native.IsInside(projection.UVPoint), $"Host {host.Id}: grid midpoint outside its underside");
                        }
                    }
            });
            Test("args migration: legacy and unpublished configurations preserve settings", () =>
            {
                var upgrader = new ArgsUpgrade();
                var legacy = upgrader.Upgrade(new CreateCeilingProfilesArgsV1
                {
                    Mode = SelectMode.Preselected, Profile = args.Profile, Delete = true,
                    AdditionalTop = -5, AdditionalBottom = 0, ParametersToCopy = new() { "Comments" }
                });
                Check(legacy.UseFamily && legacy.Profile == args.Profile, "Legacy profile selection lost");
                Check(legacy.Allowances.AdditionalTop == -5 && legacy.Allowances.AdditionalBottom == 0, "Legacy signed/zero allowances lost");
                Check(legacy.Mode == SelectMode.Preselected && legacy.Delete && legacy.ParametersToCopy.SequenceEqual(new[] { "Comments" }), "Other legacy settings lost");
                Check(!legacy.Plates.CreatePlateGeometry && legacy.Plates.PlateMargin == 1, "Migration enabled plates or lost new defaults");
                Check(!upgrader.Upgrade(new CreateCeilingProfilesArgsV1()).UseFamily, "Empty legacy profile did not use built-in profile");
                Check(upgrader.Upgrade(new CreateCeilingProfilesArgsV1()).Allowances.AdditionalBottom == 10, "Fresh configuration lost its 10 mm default");
                var nested = new CreateCeilingProfilesArgsV1
                {
                    Profile = args.Profile, UseFamily = false,
                    AdditionalTop = 99, AdditionalBottom = 99,
                    Allowances = new() { AdditionalTop = 3, AdditionalBottom = -2 },
                    Plates = new() { CreatePlateGeometry = true, PlateMargin = 0, PlateThickness = 12 },
                    Mode = SelectMode.ByFilter, Filter = new()
                };
                var current = upgrader.Upgrade(nested);
                Check(!current.UseFamily && current.Profile == args.Profile, "Explicit built-in choice was overwritten");
                Check(current.Allowances.AdditionalTop == 3 && current.Allowances.AdditionalBottom == -2, "Nested allowances were overwritten");
                Check(current.Plates.CreatePlateGeometry && current.Plates.PlateMargin == 0 && current.Plates.PlateThickness == 12, "Nested plate settings lost");
                Check(current.Mode == SelectMode.ByFilter && ReferenceEquals(current.Filter, nested.Filter), "Filter selection lost");
                nested.Mode = SelectMode.IfcAndDwg;
                nested.IfcDwg = new() { IfcFile = "Architecture.ifc", DwgFiles = new() { "Grid.dwg" }, Levels = new() { ["Grid.dwg"] = "Level 1" }, Layers = "GRID" };
                var imported = upgrader.Upgrade(nested);
                Check(imported.Mode == SelectMode.IfcAndDwg && ReferenceEquals(imported.IfcDwg, nested.IfcDwg), "Unversioned IFC/DWG inputs lost during migration");
            });
            RunSignedAllowanceTest(context, args, hosts, options, command, Test, Change, Run, token, log);
            RunSubcategoryTest(context, hosts, options, Test, Change, Run, token, log);
            RunPlateClearanceTest(context, hosts, options, command, Test, Change, Run, token, log);
            RunShapePlateTests(context, args, hosts, options, command, Test, Change, Run, token, log);
            Test("current-template typed fields, collectors and validation", () =>
            {
                var properties = typeof(CreateCeilingProfilesArgs).GetProperties();
                Check(properties.Length == 14, "Unexpected extension input keys");
                foreach (var property in properties.Concat(typeof(PlateSettings).GetProperties()).Concat(typeof(ProfileAllowances).GetProperties()))
                {
                    var field = property.GetCustomAttributes(true).OfType<FieldAttribute>().Single();
                    Check(!string.IsNullOrWhiteSpace(field.Label), "Missing field label: " + property.Name);
                    var binding = property.GetCustomAttributes(true).OfType<CW.Assistant.Extensions.Revit.Attributes.CustomRevitAutoFillAttribute>().SingleOrDefault();
                    if (binding != null)
                    {
                        var collector = (IRevitAutoFillCollector<CreateCeilingProfilesArgs>)Activator.CreateInstance(binding.Type, true)!;
                        var values = collector.Get(context.UIApplication, options);
                        if (property.Name != nameof(CreateCeilingProfilesArgs.IfcLink) && property.Name != nameof(CreateCeilingProfilesArgs.GridImports))
                            Check(values.Count > 0, "Empty collector: " + property.Name);
                        if (property.Name == nameof(CreateCeilingProfilesArgs.Profile))
                        {
                            Check(values.ContainsKey(args.Profile), "Verification profile missing from dropdown");
                            Check(values.ContainsKey(new CreateCeilingProfilesArgs().Profile), "Built-in default missing from dropdown");
                        }
                    }
                }
                var invalid = new ProfileAllowances { AdditionalTop = double.PositiveInfinity, AdditionalBottom = double.NegativeInfinity };
                var errors = new List<ValidationResult>();
                Check(!Validator.TryValidateObject(invalid, new ValidationContext(invalid), errors, true) && errors.Count == 2,
                    "Finite allowance validation is not active");
            });
            Test("CeilingProfile family matches built-in and toggle ignores hidden selection", () =>
            {
                var targets = hosts.Concat(CreateFloors(doc, hosts, Change)).ToList();
                try
                {
                    options.UseFamily = true;
                    options.Profile = "CeilingProfile: CeilingProfile";
                    options.Plates.CreatePlateGeometry = true;
                    options.Allowances.AdditionalTop = options.Allowances.AdditionalBottom = 23;
                    log.Add("CeilingProfile family: " + Run(targets));
                    var before = targets.ToDictionary(h => h.Id, h => (Shape(doc, h.Id).UniqueId, Volume(Shape(doc, h.Id))));
                    var plateIds = ShapePlates(doc).Select(p => p.UniqueId).ToHashSet();
                    var plateVolume = ShapePlates(doc).Sum(PlateVolume);
                    options.UseFamily = false;
                    options.Profile = "Missing hidden family";
                    log.Add("Built-in Ceiling Profile: " + Run(targets));
                    foreach (var host in targets)
                    {
                        var shape = Shape(doc, host.Id);
                        Check(shape.UniqueId == before[host.Id].UniqueId, "Toggle replaced profile IDs");
                        Check(Math.Abs(Volume(shape) - before[host.Id].Item2) < 1e-6, "Built-in differs from loaded CeilingProfile geometry");
                    }
                    Check(plateIds.SetEquals(ShapePlates(doc).Select(p => p.UniqueId)), "Toggle replaced plate IDs");
                    Check(Math.Abs(ShapePlates(doc).Sum(PlateVolume) - plateVolume) < 1e-6, "Built-in changed clear plate footprint");
                    Check(Run(targets).Contains("| Geometry unchanged | 16 |"), "Built-in did not settle");
                    options.UseFamily = true;
                    options.Profile = "";
                    Check(Run(targets).Contains("| Geometry unchanged | 16 |"), "Empty family selection did not use built-in");
                }
                finally
                {
                    options.UseFamily = true; options.Profile = args.Profile;
                    options.Plates.CreatePlateGeometry = false; options.Allowances.AdditionalTop = options.Allowances.AdditionalBottom = 0;
                }
            });
            Test("default profile without loaded families on ceilings and floors", () =>
            {
                var targets = hosts.Concat(CreateFloors(doc, hosts, Change)).ToList();
                Change("Remove loaded profile families in test copy", () =>
                {
                    var families = new FilteredElementCollector(doc).OfClass(typeof(FamilySymbol))
                        .OfCategory(BuiltInCategory.OST_ProfileFamilies).Cast<FamilySymbol>()
                        .Select(s => s.Family.Id).Distinct().ToList();
                    foreach (var familyId in families) doc.Delete(familyId);
                });
                var documents = context.UIApplication.Application.Documents.Size;
                try
                {
                    options.Profile = new CreateCeilingProfilesArgs().Profile;
                    var property = typeof(CreateCeilingProfilesArgs).GetProperty(nameof(CreateCeilingProfilesArgs.Profile))!;
                    var binding = property.GetCustomAttributes(true).OfType<CW.Assistant.Extensions.Revit.Attributes.CustomRevitAutoFillAttribute>().Single();
                    var collector = (IRevitAutoFillCollector<CreateCeilingProfilesArgs>)Activator.CreateInstance(binding.Type!, true)!;
                    var choices = collector.Get(context.UIApplication, options);
                    Check(choices.Count == 1 && choices.ContainsKey(options.Profile), "Default must be usable without any profile family");
                    var errors = new List<ValidationResult>();
                    var defaults = new CreateCeilingProfilesArgs();
                    Check(Validator.TryValidateObject(defaults, new ValidationContext(defaults), errors, true),
                        "Default arguments require a profile selection");
                    Run(targets);
                    var ids = targets.ToDictionary(h => h.Id, h => Shape(doc, h.Id).UniqueId);
                    foreach (var host in targets) Check(Volume(Shape(doc, host.Id)) > 1e-8, "Empty default profile geometry");
                    foreach (var selection in new[] { options.Profile, "", "  ", null! })
                    {
                        options.Profile = selection;
                        var result = Run(targets);
                        Check(result.Contains("| Geometry unchanged | 16 |"), "Blank/default selection should be equivalent: " + result);
                        Check(targets.All(h => Shape(doc, h.Id).UniqueId == ids[h.Id]), "Default rerun replaced an element");
                    }
                    Check(documents == context.UIApplication.Application.Documents.Size, "Default opened a family document");
                    Check(new FilteredElementCollector(doc).OfClass(typeof(FamilySymbol)).OfCategory(BuiltInCategory.OST_ProfileFamilies).GetElementCount() == 0,
                        "Default loaded an unnecessary profile family");
                }
                finally { options.Profile = args.Profile; }
            });
            Test("switch default and custom profiles preserves element identity", () =>
            {
                var targets = hosts.Concat(CreateFloors(doc, hosts, Change)).ToList();
                try
                {
                    options.Profile = new CreateCeilingProfilesArgs().Profile;
                    Run(targets);
                    var before = targets.ToDictionary(h => h.Id, h => (Shape(doc, h.Id).Id, Shape(doc, h.Id).UniqueId, Signature(Shape(doc, h.Id)), Volume(Shape(doc, h.Id))));
                    options.Profile = args.Profile;
                    var custom = Run(targets);
                    Check(custom.Contains("| Created | 0 |\n| Regenerated in place | 16 |"), custom);
                    Check(targets.All(h => Signature(Shape(doc, h.Id)) != before[h.Id].Item3), "Custom selection did not invalidate geometry");
                    Check(targets.Any(h => Math.Abs(Volume(Shape(doc, h.Id)) - before[h.Id].Item4) > 1e-8), "Custom selection did not change actual geometry");
                    options.Profile = new CreateCeilingProfilesArgs().Profile;
                    var reverted = Run(targets);
                    Check(reverted.Contains("| Created | 0 |\n| Regenerated in place | 16 |"), reverted);
                    foreach (var host in targets)
                    {
                        var shape = Shape(doc, host.Id); var original = before[host.Id];
                        Check(shape.Id == original.Id && shape.UniqueId == original.UniqueId, "Profile switching replaced an element");
                        Check(Signature(shape) == original.Item3 && Math.Abs(Volume(shape) - original.Item4) < 1e-8, "Default geometry was not restored");
                    }
                    Check(Run(targets).Contains("| Geometry unchanged | 16 |"), "Default repeat was not a no-op");
                }
                finally { options.Profile = args.Profile; }
            });
            Test("all ten ceilings, no-op, stable IDs, no view/family leaks", () =>
            {
                var views = new FilteredElementCollector(doc).OfClass(typeof(View)).GetElementCount();
                var documents = context.UIApplication.Application.Documents.Size;
                log.Add(Run(hosts));
                var ids = hosts.Select(h => Shape(doc, h.Id).Id).ToList();
                var modified = new HashSet<ElementId>();
                EventHandler<Autodesk.Revit.DB.Events.DocumentChangedEventArgs> handler = (_, e) =>
                { if (e.GetDocument() == doc) foreach (var id in e.GetModifiedElementIds()) if (ids.Contains(id)) modified.Add(id); };
                context.UIApplication.Application.DocumentChanged += handler;
                string second;
                try { second = Run(hosts); } finally { context.UIApplication.Application.DocumentChanged -= handler; }
                Check(second.Contains("| Geometry unchanged | 10 |"), second); Check(modified.Count == 0, "No-op modified generated shapes");
                Check(hosts.Select(h => Shape(doc, h.Id).Id).SequenceEqual(ids), "No-op replaced IDs");
                Check(views == new FilteredElementCollector(doc).OfClass(typeof(View)).GetElementCount(), "Temporary view leak");
                Check(documents == context.UIApplication.Application.Documents.Size, "Family document leak");
                foreach (var h in hosts) Check(Volume(Shape(doc, h.Id)) > 1e-8, "Empty geometry for " + h.Id);
                log.Add(second);
            });
            Test("compatible ceiling faces share temporary export views", () =>
            {
                var targets = new[] { 296934, 296942, 299189, 299196 }
                    .Select(id => (HostObject)doc.GetElement(new ElementId(id))).ToList();
                var before = new FilteredElementCollector(doc).OfClass(typeof(View)).GetElementCount();
                // Rolled-back transaction groups suppress DocumentChanged additions.
                // A read-only updater observes the actual views at the inner commit.
                var counter = new TemporaryViewCounter(context.UIApplication.ActiveAddInId);
                UpdaterRegistry.RegisterUpdater(counter, doc, true);
                try
                {
                    UpdaterRegistry.AddTrigger(counter.GetUpdaterId(), new ElementClassFilter(typeof(View)), Element.GetChangeTypeElementAddition());
                    var analyzed = new HatchAnalyzer().Analyze(doc, targets, token);
                    Check(analyzed.Values.All(a => a.Error == null && a.Faces.Count == 1 && a.Faces[0].ProfileLines.Count > 0),
                        "Batch export omitted a host pattern");
                }
                finally { UpdaterRegistry.UnregisterUpdater(counter.GetUpdaterId(), doc); }
                // The rotated pair has overlapping world XY bounds and must remain in separate batches.
                Check(counter.Count == 2, "Expected two shared views for the four fixture faces, got " + counter.Count);
                Check(before == new FilteredElementCollector(doc).OfClass(typeof(View)).GetElementCount(), "Batch view leaked");
            });
            Test("regeneration preserves ElementId and UniqueId on ceilings and floors", () =>
            {
                var targets = hosts.Concat(CreateFloors(doc, hosts, Change)).ToList();
                Run(targets);
                var before = targets.ToDictionary(h => h.Id, h =>
                {
                    var shape = Shape(doc, h.Id);
                    return (Id: shape.Id, UniqueId: shape.UniqueId, Signature: Signature(shape), Volume: Volume(shape));
                });
                var shapeCount = new FilteredElementCollector(doc).OfClass(typeof(DirectShape)).GetElementCount();
                Change("Change all source pattern spacings", () =>
                {
                    foreach (var element in hosts.Select(h => Pattern(doc, h)).GroupBy(p => p.Id).Select(g => g.First()))
                    {
                        using var pattern = element.GetFillPattern();
                        var grids = pattern.GetFillGrids();
                        foreach (var grid in grids) grid.Offset *= 1.17;
                        pattern.SetFillGrids(grids); element.SetFillPattern(pattern);
                    }
                });
                var result = Run(targets);
                Check(result.Contains("| Created | 0 |\n| Regenerated in place | 16 |") && result.Contains("| Deleted | 0 |"), result);
                var volumeChanged = false;
                foreach (var host in targets)
                {
                    var shape = Shape(doc, host.Id); var old = before[host.Id];
                    Check(shape.Id == old.Id && shape.UniqueId == old.UniqueId, "Regeneration replaced element " + old.Id);
                    Check(Signature(shape) != old.Signature, "Changed pattern was not regenerated for " + host.Id);
                    volumeChanged |= Math.Abs(Volume(shape) - old.Volume) > 1e-8;
                }
                Check(volumeChanged, "Test did not change actual generated geometry");
                Check(new FilteredElementCollector(doc).OfClass(typeof(DirectShape)).GetElementCount() == shapeCount, "Regeneration created extra shapes");
            });
            foreach (var change in new[] { "segments", "spacing", "angle", "origin", "shift" })
                Test("grid " + change + " invalidates only affected hosts", () =>
                {
                    Run(hosts);
                    var h = hosts.Single(h => h.Id == new ElementId(296934));
                    var pe = Pattern(doc, h); var original = Signature(Shape(doc, h.Id)); var volume = Volume(Shape(doc, h.Id));
                    Change("Change grid " + change, () =>
                    {
                        var pattern = pe.GetFillPattern(); var grids = pattern.GetFillGrids();
                        foreach (var g in grids)
                        {
                            if (change == "segments") g.SetSegments(new double[] { 0.5, 0.5 });
                            if (change == "spacing") g.Offset *= 1.25;
                            if (change == "angle") g.Angle += 0.2;
                            if (change == "origin") g.Origin += new UV(0.31, 0.27);
                            if (change == "shift") { g.SetSegments(new double[] { 0.5, 0.5 }); g.Shift = 0.37; }
                        }
                        pattern.SetFillGrids(grids); pe.SetFillPattern(pattern);
                    });
                    var result = Run(hosts); Check(result.Contains("| Regenerated in place | 2 |") && result.Contains("| Geometry unchanged | 8 |"), result);
                    Check(Signature(Shape(doc, h.Id)) != original, "Grid fingerprint unchanged");
                    if (change == "segments") Check(Volume(Shape(doc, h.Id)) < volume, "Dash gaps not represented in solids");
                });
            foreach (var layout in new[] { "alternating widths", "mixed repeating pitches" })
                Test("uneven spacing: " + layout + " on ceilings and floors", () =>
                {
                    var floors = CreateFloors(doc, hosts, Change);
                    var targets = hosts.Concat(floors).ToList();
                    Run(targets);
                    Change("Uneven model pattern", () =>
                    {
                        foreach (var element in hosts.Select(h => Pattern(doc, h)).GroupBy(p => p.Id).Select(g => g.First()))
                        {
                            using var pattern = element.GetFillPattern();
                            var rows = layout == "alternating widths"
                                ? new[] { new FillGrid(0, 6) { Origin = new UV(0, 0) }, new FillGrid(0, 6) { Origin = new UV(0, 1) }, new FillGrid(0, 6) { Origin = new UV(0, 3) } }
                                : new[] { new FillGrid(0, 2) { Origin = new UV(0, 0) }, new FillGrid(0, 3.5) { Origin = new UV(0, 0.7) } };
                            using var cross = new FillGrid(Math.PI / 2, 4);
                            try { pattern.SetFillGrids(rows.Concat(new[] { cross }).ToList()); element.SetFillPattern(pattern); }
                            finally { foreach (var row in rows) row.Dispose(); }
                        }
                    });
                    var result = Run(targets); Check(result.Contains("| Regenerated in place | 16 |"), result);
                    var analysis = new HatchAnalyzer().Analyze(doc, targets, token);
                    foreach (var host in targets)
                    {
                        Check(analysis[host.Id].Error == null, analysis[host.Id].Error ?? "");
                        Check(Volume(Shape(doc, host.Id)) > 1e-8, "Empty uneven-grid geometry");
                        var gaps = UnevenRowGaps(analysis[host.Id].Faces);
                        Check(gaps.Count >= 2, "Grid was reduced to uniform spacing on " + host.Id);
                        if (layout == "alternating widths" && host.Id == floors[0].Id)
                            foreach (var expected in new[] { 1.0, 2.0, 3.0 })
                                Check(gaps.Any(g => Math.Abs(g - expected) < 0.001), "Missing expected row gap " + expected);
                        if (host.Id == floors[5].Id)
                        {
                            var face = analysis[host.Id].Faces.Single();
                            var circle = face.Boundaries.Single().OfType<Arc>().First();
                            foreach (var solid in Shape(doc, host.Id).get_Geometry(new Options()).OfType<Solid>())
                                foreach (var point in solid.Edges.Cast<Edge>().SelectMany(e => e.Tessellate()))
                                {
                                    var projected = point - face.Normal * (point - circle.Center).DotProduct(face.Normal);
                                    Check(projected.DistanceTo(circle.Center) <= circle.Radius + 1e-5, "Profile escaped circular boundary");
                                }
                        }
                    }
                    Check(Run(targets).Contains("| Geometry unchanged | 16 |"), "Uneven-grid no-op regenerated geometry");
                    Change("Change one uneven row origin", () =>
                    {
                        var element = Pattern(doc, hosts.Single(h => h.Id == new ElementId(296934)));
                        using var pattern = element.GetFillPattern(); var grids = pattern.GetFillGrids();
                        grids[0].Origin += new UV(0, 0.25); pattern.SetFillGrids(grids); element.SetFillPattern(pattern);
                    });
                    var update = Run(targets);
                    Check(update.Contains("| Regenerated in place | 5 |") && update.Contains("| Geometry unchanged | 11 |"), update);
                });
            Test("instance hatch translation without changing host boundary", () =>
            {
                var h = hosts.Single(h => h.Id == new ElementId(296934)); Run(new[] { h });
                var before = Signature(Shape(doc, h.Id)); var box = h.get_BoundingBox(null);
                var view = (View)doc.GetElement(new ElementId(19209));
                var faceRef = HostObjectUtils.GetBottomFaces(h).First();
                var face = (PlanarFace)h.GetGeometryObjectFromReference(faceRef);
                var count = Pattern(doc, h).GetFillPattern().GridCount;
                var hatch = Reference.ParseFromStableRepresentation(doc, faceRef.ConvertToStableRepresentation(doc) + "/1");
                XYZ origin; XYZ direction;
                using (var t = new Transaction(doc, "Measure hatch"))
                {
                    t.Start(); var references = new ReferenceArray(); references.Append(hatch);
                    references.Append(Reference.ParseFromStableRepresentation(doc, faceRef.ConvertToStableRepresentation(doc) + "/" + (1 + 2 * count)));
                    var dim = doc.Create.NewDimension(view, Line.CreateBound(XYZ.Zero, new XYZ(10, 0, 0)), references);
                    ElementTransformUtils.MoveElement(doc, dim.Id, new XYZ(0.1, 0, 0)); doc.Regenerate();
                    direction = ((Line)dim.Curve).Direction; origin = dim.Origin - direction * dim.Value!.Value / 2;
                    origin = new XYZ(origin.X, origin.Y, face.Origin.Z); t.RollBack();
                }
                ElementId planeId = ElementId.InvalidElementId;
                Change("Align hatch", () =>
                {
                    var lineDirection = direction.CrossProduct(face.FaceNormal).Normalize();
                    var plane = doc.Create.NewReferencePlane(origin, origin + lineDirection * 10, XYZ.BasisZ, view); planeId = plane.Id;
                    doc.Regenerate(); doc.Create.NewAlignment(view, plane.GetReference(), hatch);
                });
                Change("Move hatch", () => ElementTransformUtils.MoveElement(doc, planeId, direction * 0.27));
                Check(box.Min.IsAlmostEqualTo(h.get_BoundingBox(null).Min) && box.Max.IsAlmostEqualTo(h.get_BoundingBox(null).Max), "Host boundary moved");
                var result = Run(new[] { h }); Check(result.Contains("| Regenerated in place | 1 |"), result);
                Check(before != Signature(Shape(doc, h.Id)), "Instance hatch translation missed");
            });
            Test("floor patterns: rectangular, staggered, holes, concave, slope, curved perimeter", () =>
            {
                var floors = CreateFloors(doc, hosts, Change);
                var result = Run(floors); Check(result.Contains("created", StringComparison.OrdinalIgnoreCase), result);
                foreach (var floor in floors)
                {
                    var shape = Shape(doc, floor.Id); Check(Volume(shape) > 1e-8, "Empty floor profiles");
                    var face = (PlanarFace)floor.GetGeometryObjectFromReference(HostObjectUtils.GetTopFaces(floor).First());
                    foreach (var solid in shape.get_Geometry(new Options()).OfType<Solid>())
                        foreach (var p in solid.Edges.Cast<Edge>().SelectMany(e => e.Tessellate()))
                            Check((p - face.Origin).DotProduct(face.FaceNormal) < 1e-4, "Floor profile protrudes above the surface");
                }
                Check(Run(floors).Contains("| Geometry unchanged | 6 |"), "Floor no-op failed");
                // A new opening changes the interior boundary without changing the bounding box.
                var floor0 = floors[0]; var old = Signature(Shape(doc, floor0.Id));
                Change("Add floor opening", () =>
                {
                    var curves = new CurveArray(); foreach (var curve in Rectangle(4, 4, 7, 7)) curves.Append(curve);
                    doc.Create.NewOpening(floor0, curves, true);
                });
                Check(Run(new[] { floor0 }).Contains("| Regenerated in place | 1 |"), "Opening was not regenerated");
                Check(old != Signature(Shape(doc, floor0.Id)), "Opening fingerprint unchanged");
            });
            Test("profile allowance, parameter-only changes and removed patterns", () =>
            {
                var h = hosts[0]; Run(new[] { h }); var shape = Shape(doc, h.Id); var original = Signature(shape);
                options.Allowances.AdditionalTop = 10;
                try { Check(Run(new[] { h }).Contains("| Regenerated in place | 1 |"), "Allowance change missed"); } finally { options.Allowances.AdditionalTop = 0; }
                Check(Signature(shape) != original, "Allowance omitted from signature"); Run(new[] { h });
                Change("Change host mark", () => h.get_Parameter(BuiltInParameter.ALL_MODEL_MARK).Set("PROFILE-REGRESSION"));
                options.ParametersToCopy = new() { ((int)BuiltInParameter.ALL_MODEL_MARK).ToString() };
                try { var r = Run(new[] { h }); Check(r.Contains("| Geometry unchanged | 1 |") && r.Contains("| Parameters updated | 1 |"), r); }
                finally { options.ParametersToCopy.Clear(); }
                Check(shape.get_Parameter(BuiltInParameter.ALL_MODEL_MARK).AsString() == "PROFILE-REGRESSION", "Parameter copy failed");
                var face = (PlanarFace)h.GetGeometryObjectFromReference(HostObjectUtils.GetBottomFaces(h).First());
                Change("Remove pattern", () => ((Material)doc.GetElement(face.MaterialElementId)).SurfaceForegroundPatternId = ElementId.InvalidElementId);
                Check(Run(new[] { h }).Contains("| Deleted | 1 |"), "Obsolete geometry retained after pattern removal");
            });
            Test("reloaded profile geometry invalidates existing profiles", () =>
            {
                var h = hosts[0]; Run(new[] { h });
                var before = Signature(Shape(doc, h.Id)); var volume = Volume(Shape(doc, h.Id));
                var symbol = new FilteredElementCollector(doc).OfClass(typeof(FamilySymbol)).Cast<FamilySymbol>()
                    .Single(s => $"{s.FamilyName}: {s.Name}" == args.Profile);
                var family = doc.EditFamily(symbol.Family);
                try
                {
                    using (var transaction = new Transaction(family, "Widen verification profile"))
                    {
                        transaction.Start();
                        var curves = new FilteredElementCollector(family).OfCategory(BuiltInCategory.OST_Lines)
                            .OfType<CurveElement>().ToList();
                        // Snapshot endpoints before Revit propagates connected-curve edits.
                        var replacements = curves.Select(c => new { Element = c, A = c.GeometryCurve.GetEndPoint(0), B = c.GeometryCurve.GetEndPoint(1) }).ToList();
                        foreach (var c in replacements)
                            c.Element.SetGeometryCurve(Line.CreateBound(new XYZ(c.A.X * 1.5, c.A.Y, c.A.Z), new XYZ(c.B.X * 1.5, c.B.Y, c.B.Z)), true);
                        Check(transaction.Commit() == TransactionStatus.Committed, "Profile edit rolled back");
                    }
                    family.LoadFamily(doc, new ReloadProfile());
                }
                finally { family.Close(false); }
                Check(Run(new[] { h }).Contains("| Regenerated in place | 1 |"), "Family geometry reload missed");
                Check(Signature(Shape(doc, h.Id)) != before, "Profile curves omitted from signature");
                Check(Volume(Shape(doc, h.Id)) > volume, "Wider profile did not change generated geometry");
            });
            Test("legacy profiles migrate in place and duplicates are removed", () =>
            {
                var h = hosts[0]; Run(new[] { h }); var shape = Shape(doc, h.Id); var id = shape.Id;
                Change("Restore legacy storage", () =>
                {
                    var legacyId = new Guid("946e919d-dee1-4e09-a9a6-2e9123651918");
                    var legacy = Schema.Lookup(legacyId);
                    if (legacy == null)
                    {
                        using var builder = new SchemaBuilder(legacyId);
                        builder.SetSchemaName("CeilingProfiles"); builder.SetVendorId("COWI");
                        builder.SetReadAccessLevel(AccessLevel.Public); builder.SetWriteAccessLevel(AccessLevel.Public);
                        builder.AddSimpleField("ReferenceElementIdName", typeof(ElementId));
                        builder.AddSimpleField("HashCode", typeof(int)); legacy = builder.Finish();
                    }
                    shape.DeleteEntity(Schema.Lookup(SchemaId));
                    var entity = new Entity(legacy); entity.Set("ReferenceElementIdName", h.Id); entity.Set("HashCode", 0);
                    shape.SetEntity(entity);
                    var duplicate = DirectShape.CreateElement(doc, h.Category.Id); duplicate.SetEntity(entity);
                });
                var result = Run(new[] { h }); Check(result.Contains("| Regenerated in place | 1 |") && result.Contains("| Deleted | 1 |"), result);
                Check(Shape(doc, h.Id).Id == id, "Migration replaced the existing shape");
                Check(Run(new[] { h }).Contains("| Geometry unchanged | 1 |"), "Migrated profile did not settle to no-op");
            });
            Test("invalid profile preserves existing geometry", () =>
            {
                var h = hosts[0]; Run(new[] { h }); var shape = Shape(doc, h.Id); var signature = Signature(shape); var volume = Volume(shape);
                options.Profile = "Missing regression profile";
                try
                {
                    var result = command.Run(context, options, token);
                    Check(result.Result == ExecutionResult.Failed, "Invalid profile was accepted");
                    Check(Signature(shape) == signature && Math.Abs(Volume(shape) - volume) < 1e-8, "Failed run damaged existing profiles");
                }
                finally { options.Profile = args.Profile; }
            });
            Test("orphan cleanup and cancellation", () =>
            {
                var floors = CreateFloors(doc, hosts, Change); Run(new[] { floors[0] }); var id = Shape(doc, floors[0].Id).Id;
                Change("Remove floor", () => doc.Delete(floors[0].Id)); options.Delete = true;
                try { Run(new[] { hosts[0] }); Check(doc.GetElement(id) == null, "Orphan retained"); } finally { options.Delete = false; }
                var count = new FilteredElementCollector(doc).OfClass(typeof(DirectShape)).GetElementCount();
                using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
                var result = command.Run(context, options, cancelled.Token);
                Check(result.Result == ExecutionResult.Failed && result.AsText()!.Contains("Cancelled"), "Cancellation was swallowed");
                Check(count == new FilteredElementCollector(doc).OfClass(typeof(DirectShape)).GetElementCount(), "Cancellation changed shapes");
            });
        }
        finally { ui.Selection.SetElementIds(selected); }
        var summary = $"{log.Count(s => s.StartsWith("PASS"))} passed; {failures} failed. All test model changes rolled back." + Environment.NewLine + string.Join(Environment.NewLine, log);
        return failures == 0 ? Result.Text.Succeeded(summary) : Result.Text.Failed(summary);
    }

    private static List<HostObject> CreateFloors(Document doc, List<HostObject> ceilings, Action<string, Action> change)
    {
        var result = new List<HostObject>();
        change("Floor verification fixtures", () =>
        {
            var source = new FilteredElementCollector(doc).OfClass(typeof(FloorType)).Cast<FloorType>().First();
            var level = (Level)doc.GetElement(ceilings[0].LevelId);
            var mats = new[] { 296934, 296926 }.Select(id =>
            { var h = (HostObject)doc.GetElement(new ElementId(id)); return ((PlanarFace)h.GetGeometryObjectFromReference(HostObjectUtils.GetBottomFaces(h).First())).MaterialElementId; }).ToArray();
            for (int i = 0; i < 6; i++)
            {
                var type = (FloorType)source.Duplicate("Regression floor " + i);
                var structure = type.GetCompoundStructure();
                for (var layer = 0; layer < structure.LayerCount; layer++) structure.SetMaterialId(layer, mats[i % 2]);
                type.SetCompoundStructure(structure);
                var x = i * 30.0; var loops = new List<CurveLoop> { Rectangle(x, 0, x + 20, 15) };
                if (i == 2) loops.Add(Rectangle(x + 5, 5, x + 9, 9));
                if (i == 3) loops = new() { Polygon(new[] { new XYZ(x, 0, 0), new XYZ(x + 20, 0, 0), new XYZ(x + 20, 8, 0), new XYZ(x + 10, 8, 0), new XYZ(x + 10, 15, 0), new XYZ(x, 15, 0) }) };
                if (i == 5) loops = new() { CurveLoop.Create(new Curve[] { Arc.Create(new XYZ(x + 10, 0, 0), 10, 0, Math.PI, XYZ.BasisX, XYZ.BasisY), Arc.Create(new XYZ(x + 10, 0, 0), 10, Math.PI, 2 * Math.PI, XYZ.BasisX, XYZ.BasisY) }) };
                var floor = i == 4 ? Floor.Create(doc, loops, type.Id, level.Id, false, Line.CreateBound(new XYZ(x, 0, 0), new XYZ(x + 20, 0, 0)), 0.05) : Floor.Create(doc, loops, type.Id, level.Id);
                result.Add(floor);
            }
        }); return result;
    }
    private static CurveLoop Rectangle(double x, double y, double xx, double yy) => Polygon(new[] { new XYZ(x, y, 0), new XYZ(xx, y, 0), new XYZ(xx, yy, 0), new XYZ(x, yy, 0) });
    private static CurveLoop Polygon(XYZ[] points) => CurveLoop.Create(points.Select((p, i) => (Curve)Line.CreateBound(p, points[(i + 1) % points.Length])).ToList());
    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static FillPatternElement Pattern(Document doc, HostObject host)
    { var f = (PlanarFace)host.GetGeometryObjectFromReference(HostObjectUtils.GetBottomFaces(host).First()); return (FillPatternElement)doc.GetElement(((Material)doc.GetElement(f.MaterialElementId)).SurfaceForegroundPatternId); }
    private static DirectShape Shape(Document doc, ElementId host)
    { var schema = Schema.Lookup(SchemaId); return new FilteredElementCollector(doc).OfClass(typeof(DirectShape)).Cast<DirectShape>().Single(s => s.GetEntity(schema).IsValid() && s.GetEntity(schema).Get<ElementId>("ReferenceElementIdName") == host); }
    private static string Signature(DirectShape shape) => shape.GetEntity(Schema.Lookup(SchemaId)).Get<string>("GeometrySignature");
    private static double Volume(DirectShape shape) => shape.get_Geometry(new Options()).OfType<Solid>().Sum(s => s.Volume);

    // Measure perpendicular distances between parallel rendered lines. No grid-index
    // or regular-spacing assumption is used, including for rotated and sloped faces.
    private static List<double> UnevenRowGaps(IEnumerable<CreateCeilingProfiles.Models.PatternFace> faces)
    {
        var best = new List<double>();
        foreach (var face in faces)
            foreach (var seed in face.ProfileLines.Cast<Line>())
            {
                var normal = face.Normal.CrossProduct(seed.Direction).Normalize();
                var positions = face.ProfileLines.Cast<Line>()
                    .Where(l => Math.Abs(l.Direction.DotProduct(seed.Direction)) > 0.999999)
                    .Select(l => Math.Round(l.GetEndPoint(0).DotProduct(normal), 4)).Distinct().OrderBy(x => x).ToList();
                var gaps = positions.Skip(1).Select((p, i) => Math.Round(p - positions[i], 3)).Distinct().ToList();
                if (gaps.Count > best.Count) best = gaps;
            }
        return best;
    }

    private sealed class ReloadProfile : IFamilyLoadOptions
    {
        public bool OnFamilyFound(bool familyInUse, out bool overwriteParameterValues)
        { overwriteParameterValues = true; return true; }
        public bool OnSharedFamilyFound(Family sharedFamily, bool familyInUse, out FamilySource source, out bool overwriteParameterValues)
        { source = FamilySource.Family; overwriteParameterValues = true; return true; }
    }
}
