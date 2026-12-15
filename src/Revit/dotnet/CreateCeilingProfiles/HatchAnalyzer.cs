using CreateCeilingProfiles.Models;

namespace CreateCeilingProfiles;

/// <summary>Reads Revit's actual pattern segments, including alignment, dashes, shift and rotation.</summary>
public sealed class HatchAnalyzer
{
    public Dictionary<ElementId, HatchAnalyze> Analyze(Document document, IList<HostObject> hosts, CancellationToken token, RevitLinkInstance? link = null)
    {
        var sourceDocument = link?.GetLinkDocument() ?? document;
        var placement = link?.GetTotalTransform() ?? Transform.Identity;
        var results = hosts.ToDictionary(h => h.Id, _ => new HatchAnalyze());
        var sectionType = new FilteredElementCollector(document).OfClass(typeof(ViewFamilyType))
            .Cast<ViewFamilyType>().FirstOrDefault(t => t.ViewFamily == ViewFamily.Section)
            ?? throw new InvalidOperationException("A section view type is required to read surface patterns.");
        var jobs = new List<PatternJob>();
        var batches = new List<List<PatternJob>>();
        var views = new Dictionary<List<PatternJob>, View>();
        using var group = new TransactionGroup(document, "Read surface patterns");
        group.Start();
        try
        {
            using (var transaction = new Transaction(document, "Temporary pattern views"))
            {
                transaction.Start();
                foreach (var host in hosts)
                {
                    token.ThrowIfCancellationRequested();
                    using var sub = new SubTransaction(document);
                    sub.Start();
                    var hostJobs = new List<PatternJob>();
                    try
                    {
                        var references = host is Ceiling ? HostObjectUtils.GetBottomFaces(host) : HostObjectUtils.GetTopFaces(host);
                        foreach (var reference in references)
                        {
                            if (host.GetGeometryObjectFromReference(reference) is not PlanarFace face)
                                throw new InvalidOperationException("Curved host surfaces are not supported; planar and sloped surfaces are supported.");
                            var materialId = sourceDocument.GetPaintedMaterial(host.Id, face);
                            if (materialId == ElementId.InvalidElementId) materialId = face.MaterialElementId;
                            if (sourceDocument.GetElement(materialId) is not Material material ||
                                sourceDocument.GetElement(material.SurfaceForegroundPatternId) is not FillPatternElement patternElement) continue;
                            using var pattern = patternElement.GetFillPattern();
                            if (pattern.IsSolidFill || pattern.Target != FillPatternTarget.Model) continue;
                            var thickness = (sourceDocument.GetElement(host.GetTypeId()) as HostObjAttributes)?.GetCompoundStructure()?.GetWidth() ?? 0;
                            if (thickness <= document.Application.ShortCurveTolerance)
                                throw new InvalidOperationException("The host must have a positive compound thickness.");
                            var data = new PatternFace
                            {
                                Reference = reference.ConvertToStableRepresentation(sourceDocument),
                                Origin = placement.OfPoint(face.Origin),
                                Normal = placement.OfVector(face.FaceNormal),
                                MaterialId = link == null ? materialId : ElementId.InvalidElementId,
                                Thickness = thickness,
                                Boundaries = face.GetEdgesAsCurveLoops().Select(l => CurveLoop.CreateViaTransform(l, placement)).ToList()
                            };
                            var frame = Transform.Identity;
                            frame.Origin = data.Origin + data.Normal;
                            frame.BasisX = placement.OfVector(face.XVector); frame.BasisZ = -data.Normal; frame.BasisY = frame.BasisZ.CrossProduct(frame.BasisX);
                            hostJobs.Add(new PatternJob(host.Id, host.CreatedPhaseId, data, frame));
                        }
                        sub.Commit(); jobs.AddRange(hostJobs);
                    }
                    catch (System.OperationCanceledException) { throw; }
                    catch (Exception ex) { sub.RollBack(); results[host.Id].Error = ex.Message; }
                }
                foreach (var job in jobs)
                {
                    var batch = batches.FirstOrDefault(b => CanBatch(b, job));
                    if (batch == null) { batch = new(); batches.Add(batch); }
                    batch.Add(job);
                }
                // Plan batches before creating views: only the views actually exported are needed.
                foreach (var batch in batches)
                {
                    token.ThrowIfCancellationRequested();
                    using var sub = new SubTransaction(document);
                    sub.Start();
                    try
                    {
                        var frame = batch[0].Frame;
                        var inverse = frame.Inverse;
                        var points = batch.SelectMany(j => j.Points).Select(inverse.OfPoint).ToList();
                        var box = new BoundingBoxXYZ
                        {
                            Transform = frame,
                            Min = new XYZ(points.Min(p => p.X) - 1, points.Min(p => p.Y) - 1, 0),
                            Max = new XYZ(points.Max(p => p.X) + 1, points.Max(p => p.Y) + 1,
                                batch.Max(j => j.Face.Thickness) + 3)
                        };
                        var view = ViewSection.CreateSection(document, sectionType.Id, box);
                        view.ViewTemplateId = ElementId.InvalidElementId;
                        view.Scale = 1;
                        view.DetailLevel = ViewDetailLevel.Fine;
                        if (link == null) view.get_Parameter(BuiltInParameter.VIEW_PHASE)?.Set(batch[0].PhaseId);
                        using var overrides = new OverrideGraphicSettings();
                        overrides.SetSurfaceForegroundPatternVisible(true).SetSurfaceBackgroundPatternVisible(false);
                        foreach (var id in batch.Select(j => link?.Id ?? j.HostId).Distinct()) view.SetElementOverrides(id, overrides);
                        // Export visibility is resolved before context callbacks. Existing
                        // profiles/plate families must not mask the host's hatch segments,
                        // particularly when a grid edit puts old markers on new joints.
                        view.IsolateElementsTemporary(batch.Select(job => link?.Id ?? job.HostId).Distinct().ToList());
                        view.ConvertTemporaryHideIsolateToPermanent();
                        sub.Commit();
                        views.Add(batch, view);
                    }
                    catch (System.OperationCanceledException) { throw; }
                    catch (Exception ex)
                    {
                        sub.RollBack();
                        foreach (var job in batch) results[job.HostId].Error = ex.Message;
                    }
                }
                if (transaction.Commit() != TransactionStatus.Committed)
                    throw new InvalidOperationException("Revit could not create the temporary pattern views.");
            }
            foreach (var batch in batches)
            {
                token.ThrowIfCancellationRequested();
                try
                {
                    if (!views.TryGetValue(batch, out var view)) continue;
                    var ids = batch.Select(j => j.HostId).ToList();
                    var edges = Export(document, view, ids, false, token, link);
                    var patterned = Export(document, view, ids, true, token, link);
                    foreach (var job in batch)
                    {
                        var edgeKeys = new HashSet<string>(edges[job.HostId].Select(p => GeometrySignature.Segment(p.Item1, p.Item2)));
                        var seen = new HashSet<string>();
                        // Preserve each native segment independently. Parallel fill grids can
                        // have different pitches and origins, producing uneven row spacing.
                        foreach (var segment in patterned[job.HostId])
                        {
                            token.ThrowIfCancellationRequested();
                            if (edgeKeys.Contains(GeometrySignature.Segment(segment.Item1, segment.Item2))) continue;
                            XYZ Project(XYZ p) => p - job.Face.Normal * ((p - job.Face.Origin).DotProduct(job.Face.Normal));
                            var a = Project(segment.Item1); var b = Project(segment.Item2);
                            if (a.DistanceTo(b) <= document.Application.ShortCurveTolerance) continue;
                            if (seen.Add(GeometrySignature.Segment(a, b))) job.Face.ProfileLines.Add(Line.CreateBound(a, b));
                        }
                        if (patterned[job.HostId].Count == 0)
                            results[job.HostId].Error = "Revit returned no model-pattern segments; existing profiles were preserved.";
                        else results[job.HostId].Faces.Add(job.Face);
                    }
                }
                catch (System.OperationCanceledException) { throw; }
                catch (Exception ex) { foreach (var job in batch) results[job.HostId].Error = ex.Message; }
            }
        }
        finally { group.RollBack(); }
        return results;
    }

    private sealed class PatternJob
    {
        public ElementId HostId { get; }
        public ElementId PhaseId { get; }
        public PatternFace Face { get; }
        public Transform Frame { get; }
        public List<XYZ> Points { get; }
        public double MinX { get; }
        public double MaxX { get; }
        public double MinY { get; }
        public double MaxY { get; }

        public PatternJob(ElementId hostId, ElementId phaseId, PatternFace face, Transform frame)
        {
            HostId = hostId; PhaseId = phaseId; Face = face; Frame = frame;
            Points = face.Boundaries.SelectMany(l => l).SelectMany(c => c.Tessellate()).ToList();
            MinX = Points.Min(p => p.X); MaxX = Points.Max(p => p.X);
            MinY = Points.Min(p => p.Y); MaxY = Points.Max(p => p.Y);
        }
    }

    // Coplanar hosts can share one render pass only when they cannot occlude one another.
    private static bool CanBatch(List<PatternJob> batch, PatternJob job)
    {
        var first = batch[0];
        if (!first.Face.Normal.IsAlmostEqualTo(job.Face.Normal) ||
            Math.Abs((first.Face.Origin - job.Face.Origin).DotProduct(first.Face.Normal)) > 1e-6 ||
            first.PhaseId != job.PhaseId) return false;
        foreach (var other in batch)
        {
            if (other.HostId == job.HostId) return false;
            if (job.MinX <= other.MaxX + 1e-5 && job.MaxX >= other.MinX - 1e-5 &&
                job.MinY <= other.MaxY + 1e-5 && job.MaxY >= other.MinY - 1e-5) return false;
        }
        return true;
    }

    private static Dictionary<ElementId, List<Tuple<XYZ, XYZ>>> Export(Document document, View view, List<ElementId> hosts, bool patterns, CancellationToken token, RevitLinkInstance? link)
    {
        var collector = new PatternExportContext(link?.GetLinkDocument() ?? document, hosts, token, link);
        using var exporter = new CustomExporter(document, collector)
        {
            IncludeGeometricObjects = true,
            Export2DIncludingAnnotationObjects = false,
            Export2DGeometricObjectsIncludingPatternLines = patterns,
            Export2DForceDisplayStyle = DisplayStyle.HLR,
            ShouldStopOnError = true
        };
        exporter.Export(view); token.ThrowIfCancellationRequested();
        return collector.Segments;
    }
}
