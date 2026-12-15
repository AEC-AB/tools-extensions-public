using CW.Assistant.Extensions.Revit.Services;

namespace CreateCeilingProfiles;

public sealed class CreateCeilingProfilesCommand : IRevitExtension<CreateCeilingProfilesArgs>
{
    // Allows integration verification to reuse a freshly converted IFC document.
    internal Func<string, Document>? OpenIfcDocument { get; set; }
    public IExtensionResult Run(IRevitExtensionContext context, CreateCeilingProfilesArgs args, CancellationToken cancellationToken)
    {
        var ui = context.UIApplication.ActiveUIDocument;
        if (ui == null) return RunReport.Failed("Revit has no active model open.");
        var doc = ui.Document;
        var selectedIds = ui.Selection.GetElementIds();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            if (double.IsNaN(args.Allowances.AdditionalTop) || double.IsInfinity(args.Allowances.AdditionalTop) ||
                double.IsNaN(args.Allowances.AdditionalBottom) || double.IsInfinity(args.Allowances.AdditionalBottom))
                return RunReport.Failed("Additional Top and Bottom must be finite millimetre values.");
            using var ifc = args.Mode != SelectMode.IfcAndDwg ? null : OpenIfcDocument != null
                ? IfcDwgSource.Read(context.UIApplication, args.IfcDwg, cancellationToken, OpenIfcDocument)
                : IfcDwgSource.ReadPlaced(context.UIApplication, args, cancellationToken);
            var sources = ifc?.Sources ?? HostSource.Select(ui, args);
            var hosts = sources.Select(s => s.Host).ToList();
            if (args.Mode == SelectMode.SelectElements) selectedIds = sources.Select(s => s.OwnerId).ToList();
            if (hosts.Count == 0) return RunReport.Failed("Select at least one ceiling or floor.");
            using var profile = GetProfileCurveLoop(doc, args.GetProfileName());
            var plateShapes = new PlateDirectShapes(doc, args);
            var profileTypes = new ProfileTypes(doc);
            var schema = new HostProfilesSchema();
            var existing = schema.GetExisting(doc);
            var byHost = existing.GroupBy(r => HostSource.KeyOf(doc.GetElement(r.ElementId), r.ReferenceElementId)).ToDictionary(g => g.Key, g => g.OrderBy(r => r.ElementId.ToString(), StringComparer.Ordinal).ToList());
            var analyzer = new HatchAnalyzer();
            var geometry = ifc?.Geometry ?? new Dictionary<string, CreateCeilingProfiles.Models.HatchAnalyze>();
            foreach (var batch in sources.Where(s => s.IfcFile == null).GroupBy(s => s.Link?.Id ?? ElementId.InvalidElementId))
            {
                var analyzed = analyzer.Analyze(doc, batch.Select(s => (HostObject)s.Host).ToList(), cancellationToken, batch.First().Link);
                foreach (var source in batch) geometry[source.Key] = analyzed[source.Host.Id];
            }
            var creator = new DirectShapeCreator();
            var created = 0; var regenerated = 0; var unchanged = 0; var parametersUpdated = 0; var deleted = 0; var skipped = 0;
            var shapesCreated = 0; var shapesUpdated = 0; var shapesDeleted = 0;
            var errors = new List<string>();
            using var group = new TransactionGroup(doc, "Create ceiling and floor profiles"); group.Start();
            SurfaceGraphics.Ensure(doc, sources.Select(s => s.ProfileCategory), plateShapes.Enabled);
            foreach (var source in sources)
            {
                var host = source.Host;
                cancellationToken.ThrowIfCancellationRequested();
                var data = geometry[source.Key];
                if (data.Error != null) { errors.Add($"{source.Key}: {data.Error}"); continue; }
                byHost.TryGetValue(source.Key, out var records);
                try
                {
                    if (data.Faces.Count == 0)
                    {
                        var obsoleteShapes = plateShapes.Enabled ? plateShapes.Existing.Where(p => p.Shape.IsValidObject && HostSource.KeyOf(p.Shape, p.Host) == source.Key).Select(p => p.Shape.Id).ToList() : new List<ElementId>();
                        if (records?.Count > 0 || obsoleteShapes.Count > 0)
                        {
                            using var removal = new Transaction(doc, "Remove profiles without a model pattern"); removal.Start();
                            if (records != null) foreach (var obsolete in records) doc.Delete(obsolete.ElementId);
                            if (obsoleteShapes.Count > 0) doc.Delete(obsoleteShapes);
                            RequireCommit(removal); deleted += records?.Count ?? 0; shapesDeleted += obsoleteShapes.Count;
                        }
                        skipped++; continue;
                    }
                    var profileStyle = SurfaceGraphics.Find(doc, source.ProfileCategory, SurfaceGraphics.Profiles);
                    var signature = GeometrySignature.Compute(data, profile, args) + "|Profiles:" + profileStyle;
                    var record = records?.FirstOrDefault();
                    var same = record != null && record.Signature == signature;
                    // Geometry is constructed before starting a modifying transaction.
                    var solids = same ? null : creator.ComputeProfileSolids(host, data, profile, args, cancellationToken, profileStyle);
                    var regions = plateShapes.Enabled ? PlateLayout.Compute(host, source.PlateData(data), profile, args, cancellationToken) : new List<PlateRegion>();
                    var parameterValues = creator.PrepareParameters(host, args.ParametersToCopy ?? new List<string>());
                    using var transaction = new Transaction(doc, "Surface profiles"); transaction.Start();
                    // Regeneration must retain the existing ElementId/UniqueId.
                    // Create only for a host without output; update existing geometry in place.
                    var shape = record == null ? DirectShape.CreateElement(doc, source.ProfileCategory) : (DirectShape)doc.GetElement(record.ElementId);
                    var typeAssigned = profileTypes.Ensure(shape, parameterValues);
                    if (!same)
                    {
                        shape.SetShape(solids!); schema.Set(shape, source.OwnerId, signature); source.Store(shape);
                        if (record == null) { shape.ApplicationId = "COWI.CreateCeilingProfiles"; shape.ApplicationDataId = source.Key; }
                    }
                    var copied = parameterValues.Apply(shape);
                    var shapeChanges = plateShapes.Synchronize(host, regions, cancellationToken, source, parameterValues);
                    if (records?.Count > 1) foreach (var duplicate in records.Skip(1)) doc.Delete(duplicate.ElementId);
                    if (same && !typeAssigned && !copied && records!.Count == 1 && shapeChanges == (0, 0, 0)) transaction.RollBack(); else RequireCommit(transaction);
                    shapesCreated += shapeChanges.Created; shapesUpdated += shapeChanges.Updated; shapesDeleted += shapeChanges.Deleted;
                    if (record == null) created++; else if (same) unchanged++; else regenerated++;
                    if (copied) parametersUpdated++;
                    if (records?.Count > 1) deleted += records.Count - 1;
                }
                catch (System.OperationCanceledException) { throw; }
                catch (Exception ex) { errors.Add($"{source.Key}: {ex.Message}"); }
            }
            if (args.Delete)
            {
                var orphans = existing.Where(r => doc.GetElement(r.ElementId) is Element output && (HostSource.IsMissing(output, r.ReferenceElementId) || ifc?.IsMissing(output) == true)).ToList();
                var orphanShapes = plateShapes.Existing.Where(r => r.Shape.IsValidObject && (HostSource.IsMissing(r.Shape, r.Host) || ifc?.IsMissing(r.Shape) == true)).ToList();
                if (orphans.Count > 0 || orphanShapes.Count > 0)
                {
                    using var transaction = new Transaction(doc, "Remove orphaned profiles"); transaction.Start();
                    foreach (var orphan in orphans) { cancellationToken.ThrowIfCancellationRequested(); doc.Delete(orphan.ElementId); }
                    foreach (var orphan in orphanShapes) { cancellationToken.ThrowIfCancellationRequested(); doc.Delete(orphan.Shape.Id); }
                    RequireCommit(transaction); deleted += orphans.Count; shapesDeleted += orphanShapes.Count;
                }
            }
            if (plateShapes.Enabled || args.Delete)
            {
                using var cleanup = new Transaction(doc, "Remove unused plate types"); cleanup.Start();
                if (plateShapes.RemoveUnusedTypes() > 0) RequireCommit(cleanup); else cleanup.RollBack();
            }
            group.Assimilate();
            return RunReport.Create(args, sources.Count(s => s.Host is Ceiling || s.IfcFile != null), hosts.Count(h => h is Floor), watch.Elapsed,
                (created, regenerated, unchanged, parametersUpdated, deleted, skipped),
                (shapesCreated, shapesUpdated, shapesDeleted), errors, ifc?.Assignments);
        }
        catch (System.OperationCanceledException) { return RunReport.Failed("Cancelled; changes from this run were rolled back."); }
        catch (Autodesk.Revit.Exceptions.OperationCanceledException) { return RunReport.Failed("Selection cancelled."); }
        catch (Exception ex) { return RunReport.Failed(ex.Message); }
        finally { ui.Selection.SetElementIds(selectedIds.Where(id => doc.GetElement(id) != null).ToList()); }
    }

    private static void RequireCommit(Transaction transaction)
    {
        if (transaction.Commit() != TransactionStatus.Committed) throw new InvalidOperationException("Revit rolled back the profile transaction.");
    }

    private static CurveLoop GetProfileCurveLoop(Document document, string name)
    {
        if (DefaultProfile.IsSelected(name)) return DefaultProfile.Create();
        var symbol = new FilteredElementCollector(document).OfCategory(BuiltInCategory.OST_ProfileFamilies).OfClass(typeof(FamilySymbol))
            .Cast<FamilySymbol>().FirstOrDefault(s => $"{s.FamilyName}: {s.Name}" == name)
            ?? throw new InvalidOperationException("The selected profile family/type is not loaded. Choose an available profile or the built-in default. The profile's positive Y direction extends into the ceiling or floor.");
        var family = document.EditFamily(symbol.Family);
        try
        {
            var type = family.FamilyManager.Types.Cast<FamilyType>().FirstOrDefault(t => t.Name == symbol.Name);
            if (type != null)
            {
                using var transaction = new Transaction(family, "Evaluate selected profile type"); transaction.Start();
                family.FamilyManager.CurrentType = type; family.Regenerate(); RequireCommit(transaction);
            }
            var curves = new FilteredElementCollector(family).OfCategory(BuiltInCategory.OST_Lines).WhereElementIsNotElementType()
                .OfType<CurveElement>().Select(c => c.GeometryCurve.Clone()).ToList();
            CurveUtils.SortCurvesContiguous(curves, false);
            var loop = CurveLoop.Create(curves);
            if (loop.IsOpen() || !loop.HasPlane() || Math.Abs(loop.GetPlane().Normal.DotProduct(XYZ.BasisZ)) < 0.999999 || Math.Abs(loop.GetPlane().Origin.Z) > 1e-6)
                throw new InvalidOperationException("The profile must be one closed planar loop in the family XY plane.");
            return loop;
        }
        finally { family.Close(false); }
    }
}
