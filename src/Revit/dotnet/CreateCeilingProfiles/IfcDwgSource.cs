using System.IO;
using CreateCeilingProfiles.Models;
using NetTopologySuite.Geometries;
using NetTopologySuite.Index.Strtree;
using Geometry = NetTopologySuite.Geometries.Geometry;

namespace CreateCeilingProfiles;

/// <summary>Reads placed IFC/DWG geometry. Temporary file import is reserved for regression fixtures.</summary>
internal sealed class IfcDwgSource : IDisposable
{
    private readonly Document document;
    private readonly string file;
    private readonly IfcCeilingIndex index;
    private readonly bool ownsDocument;
    private readonly HashSet<string> loadedGuids = new(StringComparer.Ordinal);
    internal List<HostSource> Sources { get; } = new();
    internal Dictionary<string, HatchAnalyze> Geometry { get; } = new();
    internal List<string> Assignments { get; } = new();
    private static readonly GeometryFactory Factory = new(new PrecisionModel(1e6));

    private IfcDwgSource(Document document, string file, IfcCeilingIndex index, bool ownsDocument = true)
    { this.document = document; this.file = file; this.index = index; this.ownsDocument = ownsDocument; }

    internal static IfcDwgSource ReadPlaced(UIApplication ui, CreateCeilingProfilesArgs args, CancellationToken token)
    {
        var active = ui.ActiveUIDocument.Document;
        if (string.IsNullOrWhiteSpace(args.IfcLink) || active.GetElement(args.IfcLink) is not RevitLinkInstance link)
            throw new InvalidOperationException("Select an IFC ceiling link from the active document. Previous file-picker configurations need a link and grid imports selected.");
        var linked = link.GetLinkDocument() ?? throw new InvalidOperationException("The selected IFC link is unloaded. Reload it before generating profiles; existing output was preserved.");
        var path = IfcLinkCollector.SourcePath(link) ?? throw new InvalidOperationException("The selected link was not created from IFC. Select an IFC link instance.");
        if (!Path.IsPathRooted(path)) path = Path.Combine(Path.GetDirectoryName(active.PathName) ?? string.Empty, path);
        // Geometry comes exclusively from the loaded link. The associated IFC supplies
        // aggregate/storey metadata which Revit does not expose as native relationships.
        if (!File.Exists(path)) throw new InvalidOperationException($"The IFC metadata source recorded by the link is unavailable: {path}. Restore access or reload the IFC link; no separate file selection is needed.");
        var index = IfcCeilingIndex.Read(path, token);
        var settings = args.IfcDwg;
        if (double.IsNaN(settings.PanelJointGap) || double.IsInfinity(settings.PanelJointGap) || settings.PanelJointGap < 0 || settings.PanelJointGap > 50)
            throw new InvalidOperationException("IFC panel joint gap must be between 0 and 50 mm.");
        var drawings = new Dictionary<string, ImportInstance>();
        foreach (var id in args.GridImports ?? new())
        {
            token.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(id) || active.GetElement(id) is not ImportInstance import)
                throw new InvalidOperationException("A selected DWG import/link is missing or invalid. Refresh Ceiling grid imports and select its placed instance.");
            drawings[import.UniqueId] = import;
        }
        if (drawings.Count == 0) throw new InvalidOperationException("Select at least one DWG import/link from Imported Categories in the active document.");
        var levels = index.StoreyByGuid.Values.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var assignments = drawings.ToDictionary(p => p.Key, p => AssignPlacedLevel(p.Value, link, levels,
            args.OverrideGridLevels ? args.GridLevels : null));
        var result = new IfcDwgSource(linked, "LINK:" + link.UniqueId, index, false);
        result.ReadGeometry(assignments, string.Empty, settings.PanelJointGap / 304.8, token,
            id => ReadImport(drawings[id], args.GridLayers, token, link.GetTotalTransform().Inverse), link,
            id => $"{GridImportCollector.Name(drawings[id])} [instance {drawings[id].Id}]");
        return result;
    }

    internal static string AssignPlacedLevel(ImportInstance drawing, RevitLinkInstance link, IList<string> storeys,
        Dictionary<string, string>? overrides)
    {
        var name = GridImportCollector.Name(drawing);
        if (overrides != null)
        {
            var entry = overrides.FirstOrDefault(p => string.Equals(p.Key, drawing.UniqueId, StringComparison.OrdinalIgnoreCase));
            if (entry.Key == null) entry = overrides.FirstOrDefault(p => string.Equals(p.Key, name, StringComparison.OrdinalIgnoreCase));
            if (entry.Key != null)
                return storeys.SingleOrDefault(s => string.Equals(s, entry.Value?.Trim(), StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidOperationException($"Unknown IFC storey '{entry.Value}' for '{name}'. Available storeys: {string.Join(", ", storeys)}");
        }
        var level = drawing.ViewSpecific && drawing.Document.GetElement(drawing.OwnerViewId) is ViewPlan plan
            ? plan.GenLevel : drawing.Document.GetElement(drawing.LevelId) as Level;
        if (level != null)
        {
            var byName = storeys.Where(s => string.Equals(s.Trim(), level.Name.Trim(), StringComparison.OrdinalIgnoreCase)).ToList();
            if (byName.Count == 1) return byName[0];
            var transform = link.GetTotalTransform();
            // Elevation matching is meaningful only for a horizontal linked level plane.
            if (Math.Abs(transform.BasisZ.Z) > 1 - 1e-9)
            {
                var byElevation = new FilteredElementCollector(link.GetLinkDocument()).OfClass(typeof(Level)).Cast<Level>()
                    .Where(l => Math.Abs(transform.OfPoint(new XYZ(0, 0, l.ProjectElevation)).Z - level.ProjectElevation) <= 1.0 / 304.8)
                    .SelectMany(l => storeys.Where(s => string.Equals(s.Trim(), l.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
                    .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                if (byElevation.Count == 1) return byElevation[0];
            }
        }
        if (storeys.Count == 1) return storeys[0];
        throw new InvalidOperationException($"Cannot uniquely match DWG '{name}' reference level '{level?.Name ?? "none"}' to an IFC storey. Assign the DWG to the correct Revit level or enable Override level mapping. Available storeys: {string.Join(", ", storeys)}");
    }

    internal static IfcDwgSource Read(UIApplication ui, IfcDwgSettings args, CancellationToken token, Func<string, Document>? openDocument = null)
    {
        if (double.IsNaN(args.PanelJointGap) || double.IsInfinity(args.PanelJointGap) || args.PanelJointGap < 0 || args.PanelJointGap > 50)
            throw new InvalidOperationException("IFC panel joint gap must be between 0 and 50 mm.");
        var path = ValidatePath(args.IfcFile, ".ifc");
        var drawings = (args.DwgFiles ?? new()).Select(p => ValidatePath(p, ".dwg")).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToList();
        if (drawings.Count == 0) throw new InvalidOperationException("Select at least one ceiling grid DWG.");
        var index = IfcCeilingIndex.Read(path, token);
        var levels = index.StoreyByGuid.Values.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var assignments = drawings.ToDictionary(p => p, p => AssignLevel(p, args.Levels, levels));
        token.ThrowIfCancellationRequested();
        // Only geometry is needed. Native editable imports can auto-join thousands of
        // architectural objects and alter nearly-axis-aligned source edges.
        using var importOptions = new Autodesk.Revit.DB.IFC.IFCImportOptions
        {
            Intent = Autodesk.Revit.DB.IFC.IFCImportIntent.Reference,
            AutoJoin = false,
            AutocorrectOffAxisLines = false,
            ForceImport = true
        };
        var doc = openDocument != null ? openDocument(path) : ui.Application.OpenIFCDocument(path, importOptions);
        var result = new IfcDwgSource(doc, path.ToUpperInvariant(), index);
        try { result.ReadGeometry(assignments, args.Layers, args.PanelJointGap / 304.8, token); return result; }
        catch { result.Dispose(); throw; }
    }

    private void ReadGeometry(Dictionary<string, string> assignments, string layerNames, double jointGap, CancellationToken token,
        Func<string, List<LineString>>? readDrawing = null, RevitLinkInstance? link = null, Func<string, string>? drawingLabel = null)
    {
        var grids = new Dictionary<string, STRtree<LineString>>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in assignments)
        {
            token.ThrowIfCancellationRequested();
            if (!grids.TryGetValue(pair.Value, out var grid)) grids.Add(pair.Value, grid = new());
            var curves = readDrawing != null ? readDrawing(pair.Key) : ReadDrawing(pair.Key, layerNames, token);
            foreach (var line in curves) grid.Insert(line.EnvelopeInternal, line);
            Assignments.Add($"{(drawingLabel != null ? drawingLabel(pair.Key) : Path.GetFileName(pair.Key))} → {pair.Value}: {curves.Count} segments");
        }
        foreach (var grid in grids.Values) grid.Build();
        var found = new HashSet<string>(StringComparer.Ordinal);
        foreach (var element in new FilteredElementCollector(document).WhereElementIsNotElementType())
        {
            token.ThrowIfCancellationRequested();
            var guid = element.get_Parameter(BuiltInParameter.IFC_GUID)?.AsString() ?? element.LookupParameter("IfcGUID")?.AsString();
            if (guid != null) loadedGuids.Add(guid);
            if (guid == null || !index.StoreyByGuid.TryGetValue(guid, out var level) || !grids.TryGetValue(level, out var grid)) continue;
            if (!found.Add(guid)) throw new InvalidOperationException($"More than one imported element has IFC GlobalId {guid}.");
            var source = new HostSource(element, link, ifcFile: file, ifcGuid: guid); Sources.Add(source);
            var data = new HatchAnalyze(); Geometry.Add(source.Key, data);
            try
            {
                using var options = new Options { DetailLevel = ViewDetailLevel.Fine };
                using var geometry = element.get_Geometry(options);
                if (geometry == null) throw new InvalidOperationException("The IFC ceiling has no geometry.");
                var faces = new List<PatternFace>();
                foreach (var solid in Solids(geometry))
                {
                    var vertices = solid.Edges.Cast<Edge>().SelectMany(e => e.Tessellate()).ToList();
                    foreach (var face in solid.Faces.Cast<Face>())
                    {
                        if (face is not PlanarFace plane || plane.FaceNormal.Z >= -0.1) continue;
                        var inward = -plane.FaceNormal;
                        var depth = vertices.Max(p => (p - plane.Origin).DotProduct(inward));
                        if (depth <= document.Application.ShortCurveTolerance) continue;
                        faces.Add(new PatternFace
                        {
                            Origin = plane.Origin, Normal = plane.FaceNormal, Thickness = depth,
                            Boundaries = plane.GetEdgesAsCurveLoops().Select(l => CurveLoop.CreateViaTransform(l, Transform.Identity)).ToList(),
                            MaterialId = ElementId.InvalidElementId
                        });
                    }
                }
                if (faces.Count == 0) throw new InvalidOperationException("The IFC ceiling needs solid geometry with a planar underside; mesh-only or curved undersides are not supported.");
                // Stable face identities use source coordinates, independent of link placement.
                var merged = MergeCoplanar(faces, jointGap).OrderBy(f => f.Origin.Z).ThenBy(f => f.Origin.X).ThenBy(f => f.Origin.Y).ToList();
                var sorted = merged;
                for (var i = 0; i < sorted.Count; i++)
                {
                    var face = sorted[i]; face.Reference = "IFC underside " + i;
                    var polygon = Footprint(face);
                    var perimeter = polygon.Boundary;
                    var lines = grid.Query(polygon.EnvelopeInternal);
                    var unique = new Dictionary<string, Curve>(StringComparer.Ordinal);
                    var boundaryGrid = false;
                    foreach (var line in lines)
                    {
                        token.ThrowIfCancellationRequested();
                        foreach (var clipped in Lines(line.Intersection(polygon)))
                        {
                            // The profile builder creates IFC perimeter profiles separately.
                            var middle = Factory.CreatePoint(new Coordinate((clipped.StartPoint.X + clipped.EndPoint.X) / 2, (clipped.StartPoint.Y + clipped.EndPoint.Y) / 2));
                            if (perimeter.IsWithinDistance(middle, 1e-5) &&
                                perimeter.IsWithinDistance(clipped.StartPoint, 1e-5) && perimeter.IsWithinDistance(clipped.EndPoint, 1e-5)) { boundaryGrid = true; continue; }
                            var a = Lift(clipped.GetCoordinateN(0), face); var b = Lift(clipped.GetCoordinateN(clipped.NumPoints - 1), face);
                            if (a.DistanceTo(b) <= document.Application.ShortCurveTolerance) continue;
                            var ka = GeometrySignature.Point(a); var kb = GeometrySignature.Point(b);
                            var reverse = string.CompareOrdinal(ka, kb) > 0;
                            unique[reverse ? kb + "|" + ka : ka + "|" + kb] = Line.CreateBound(reverse ? b : a, reverse ? a : b);
                        }
                    }
                    if (unique.Count == 0 && !boundaryGrid)
                    {
                        var nearby = new Envelope(polygon.EnvelopeInternal); nearby.ExpandBy(500 / 304.8);
                        var distances = grid.Query(nearby).Select(l => l.Distance(polygon) * 304.8).ToList();
                        var nearest = distances.Count == 0 ? "more than 500" : distances.Min().ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
                        throw new InvalidOperationException($"No grid lines overlap underside {i + 1}/{sorted.Count} of '{element.Name}' on IFC level '{level}' (nearest grid: {nearest} mm). Check drawing coverage and XY alignment.");
                    }
                    face.ProfileLines = unique.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Value).ToList();
                    // Clip in source coordinates so moving/rotating all sources cannot
                    // perturb tiny plate regions through world-coordinate quantization.
                    if (link != null)
                    {
                        var transform = link.GetTotalTransform();
                        face.Origin = transform.OfPoint(face.Origin); face.Normal = transform.OfVector(face.Normal).Normalize();
                        face.Boundaries = face.Boundaries.Select(l => CurveLoop.CreateViaTransform(l, transform)).ToList();
                        face.ProfileLines = face.ProfileLines.Select(c => c.CreateTransformed(transform)).ToList();
                        if (face.Normal.Z >= -0.1) throw new InvalidOperationException("The placed IFC ceiling underside must face downward and cannot be near vertical.");
                    }
                    data.Faces.Add(face);
                }
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { data.Faces.Clear(); data.Error = ex.Message; }
        }
        var missing = index.StoreyByGuid.Where(p => grids.ContainsKey(p.Value) && !found.Contains(p.Key)).Select(p => p.Key).ToList();
        if (missing.Count > 0) throw new InvalidOperationException($"Revit did not import {missing.Count} IFC ceiling(s) with their GlobalIds: {string.Join(", ", missing.Take(5))}. Existing output was preserved.");
        if (Sources.Count == 0) throw new InvalidOperationException("No IFC ceilings were found on the selected DWG levels.");
    }

    private static List<LineString> ReadImport(ImportInstance import, IEnumerable<string>? layerNames, CancellationToken token, Transform toSource)
    {
        var layers = new HashSet<string>((layerNames ?? Enumerable.Empty<string>()).Where(s => !string.IsNullOrEmpty(s)), StringComparer.OrdinalIgnoreCase);
        var result = new List<LineString>();
        using var options = new Options { IncludeNonVisibleObjects = true };
        if (import.ViewSpecific) options.View = (View)import.Document.GetElement(import.OwnerViewId);
        else options.DetailLevel = ViewDetailLevel.Fine;
        using var geometry = import.get_Geometry(options);
        if (geometry == null) throw new InvalidOperationException($"DWG '{GridImportCollector.Name(import)}' has no loaded geometry. Reload its CAD link.");
        void Walk(GeometryElement items, string? inheritedLayer)
        {
            foreach (var item in items)
            {
                token.ThrowIfCancellationRequested();
                var layer = (import.Document.GetElement(item.GraphicsStyleId) as GraphicsStyle)?.GraphicsStyleCategory?.Name ?? inheritedLayer;
                if (item is GeometryInstance instance)
                {
                    using var children = instance.GetInstanceGeometry(); Walk(children, layer); continue;
                }
                if (layers.Count > 0 && (layer == null || !layers.Contains(layer))) continue;
                var points = item is PolyLine polyline ? polyline.GetCoordinates() : item is Curve curve ? curve.Tessellate() : null;
                if (points == null) continue;
                for (var i = 1; i < points.Count; i++)
                {
                    var a = toSource.OfPoint(points[i - 1]); var b = toSource.OfPoint(points[i]);
                    if (Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) < 1e-8) continue;
                    result.Add(Factory.CreateLineString(new[] { new Coordinate(Math.Round(a.X, 6), Math.Round(a.Y, 6)), new Coordinate(Math.Round(b.X, 6), Math.Round(b.Y, 6)) }));
                    if (result.Count > 100000) throw new InvalidOperationException("A DWG contains more than 100,000 grid segments. Select only grid layers.");
                }
            }
        }
        Walk(geometry, null);
        if (result.Count == 0) throw new InvalidOperationException($"DWG '{GridImportCollector.Name(import)}' has no usable linework on the selected layers.");
        return result;
    }

    private List<LineString> ReadDrawing(string path, string layerNames, CancellationToken token)
    {
        var result = new List<LineString>();
        using var transaction = new Transaction(document, "Read ceiling grid DWG"); transaction.Start();
        try
        {
            var view = new FilteredElementCollector(document).OfClass(typeof(View3D)).Cast<View3D>().FirstOrDefault(v => !v.IsTemplate);
            if (view == null)
            {
                var type = new FilteredElementCollector(document).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>().First(t => t.ViewFamily == ViewFamily.ThreeDimensional);
                view = View3D.CreateIsometric(document, type.Id);
            }
            using var options = new DWGImportOptions { Placement = ImportPlacement.Origin, Unit = ImportUnit.Default, ThisViewOnly = false, AutoCorrectAlmostVHLines = false };
            var layers = (layerNames ?? string.Empty).Split(';').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
            if (layers.Count > 0) options.SetLayerSelection(layers);
            if (!document.Import(path, options, view, out var id)) throw new InvalidOperationException($"Could not import DWG '{path}'.");
            using var geometryOptions = new Options { DetailLevel = ViewDetailLevel.Fine };
            using var geometry = document.GetElement(id).get_Geometry(geometryOptions);
            void Add(IList<XYZ> points)
            {
                for (var i = 1; i < points.Count; i++)
                {
                    var a = points[i - 1]; var b = points[i];
                    if (Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) < 1e-8) continue;
                    result.Add(Factory.CreateLineString(new[] { new Coordinate(a.X, a.Y), new Coordinate(b.X, b.Y) }));
                    if (result.Count > 100000) throw new InvalidOperationException("A DWG contains more than 100,000 grid segments. Select only the grid layers.");
                }
            }
            void Walk(GeometryElement items)
            {
                foreach (var item in items)
                {
                    token.ThrowIfCancellationRequested();
                    if (item is GeometryInstance instance) { using var children = instance.GetInstanceGeometry(); Walk(children); }
                    else if (item is PolyLine polyline) Add(polyline.GetCoordinates());
                    else if (item is Curve curve) Add(curve.Tessellate());
                }
            }
            Walk(geometry);
            if (result.Count == 0) throw new InvalidOperationException($"DWG '{Path.GetFileName(path)}' has no usable grid linework on the selected layers. Export hatch patterns as lines if necessary.");
            return result;
        }
        finally { transaction.RollBack(); }
    }

    private static IEnumerable<Solid> Solids(GeometryElement geometry)
    {
        foreach (var item in geometry)
            if (item is Solid solid && solid.Volume > 1e-9) yield return solid;
            else if (item is GeometryInstance instance)
            {
                using var children = instance.GetInstanceGeometry();
                foreach (var child in Solids(children)) yield return child;
            }
    }

    private static Geometry Footprint(PatternFace face)
    {
        Geometry polygon = Factory.CreatePolygon();
        foreach (var loop in face.Boundaries)
        {
            var points = new List<Coordinate>();
            foreach (var p in loop.SelectMany(PlateLayout.Flatten))
            {
                var point = new Coordinate(Math.Round(p.X, 6), Math.Round(p.Y, 6));
                if (points.Count == 0 || !points[points.Count - 1].Equals2D(point)) points.Add(point);
            }
            if (!points[0].Equals2D(points[points.Count - 1])) points.Add(points[0].Copy());
            polygon = polygon.SymmetricDifference(Factory.CreatePolygon(points.ToArray()));
        }
        if (!polygon.IsValid) throw new InvalidOperationException("The IFC ceiling boundary is invalid.");
        return polygon;
    }

    internal static IEnumerable<PatternFace> MergeCoplanar(List<PatternFace> faces, double jointGap)
    {
        // Reference imports may keep compound layers as separate touching solids.
        // Equal footprints stacked without a gap form one exposed underside.
        var exposed = new List<PatternFace>();
        foreach (var stack in faces.GroupBy(f => GeometrySignature.Point(f.Normal) + "|" + Footprint(f).Normalized().AsText()))
        {
            PatternFace? current = null;
            foreach (var face in stack.OrderBy(f => -f.Normal.DotProduct(f.Origin)))
            {
                var start = -face.Normal.DotProduct(face.Origin);
                if (current != null && start <= -current.Normal.DotProduct(current.Origin) + current.Thickness + 0.01 / 304.8)
                    current.Thickness = Math.Max(current.Thickness, start + face.Thickness + current.Normal.DotProduct(current.Origin));
                else
                {
                    current = new PatternFace { Origin = face.Origin, Normal = face.Normal, Thickness = face.Thickness,
                        Boundaries = face.Boundaries, MaterialId = face.MaterialId };
                    exposed.Add(current);
                }
            }
        }
        foreach (var group in exposed.GroupBy(f => GeometrySignature.Point(f.Normal) + "|" +
                     Math.Round(f.Normal.DotProduct(f.Origin), 5).ToString("R", System.Globalization.CultureInfo.InvariantCulture) + "|" +
                     Math.Round(f.Thickness, 5).ToString("R", System.Globalization.CultureInfo.InvariantCulture)))
        {
            var first = group.First();
            if (group.Count() == 1) { yield return first; continue; }
            var union = NetTopologySuite.Operation.Union.UnaryUnionOp.Union(group.Select(Footprint).ToList());
            if (jointGap > 0)
            {
                var radius = jointGap / 2 + 0.005 / 304.8;
                var buffer = new NetTopologySuite.Operation.Buffer.BufferParameters { JoinStyle = NetTopologySuite.Operation.Buffer.JoinStyle.Mitre, MitreLimit = 10 };
                union = NetTopologySuite.Operation.Buffer.BufferOp.Buffer(
                    NetTopologySuite.Operation.Buffer.BufferOp.Buffer(union, radius, buffer), -radius, buffer);
                union = NetTopologySuite.Simplify.TopologyPreservingSimplifier.Simplify(union, 0.01 / 304.8);
            }
            IEnumerable<Polygon> Polygons(Geometry g)
            {
                if (g is Polygon p) yield return p;
                else if (g is GeometryCollection c)
                    for (var i = 0; i < c.NumGeometries; i++) foreach (var p2 in Polygons(c.GetGeometryN(i))) yield return p2;
            }
            foreach (var polygon in Polygons(union))
            {
                var rings = new[] { polygon.ExteriorRing }.Concat(Enumerable.Range(0, polygon.NumInteriorRings).Select(polygon.GetInteriorRingN));
                var loops = new List<CurveLoop>();
                foreach (var ring in rings)
                {
                    var loop = new CurveLoop();
                    for (var i = 1; i < ring.NumPoints; i++) loop.Append(Line.CreateBound(Lift(ring.GetCoordinateN(i - 1), first), Lift(ring.GetCoordinateN(i), first)));
                    loops.Add(loop);
                }
                yield return new PatternFace { Origin = Lift(polygon.ExteriorRing.GetCoordinateN(0), first), Normal = first.Normal,
                    Thickness = first.Thickness, Boundaries = loops, MaterialId = ElementId.InvalidElementId };
            }
        }
    }

    private static IEnumerable<LineString> Lines(Geometry geometry)
    {
        if (geometry is LineString line && !line.IsEmpty) yield return line;
        else if (geometry is GeometryCollection collection)
            for (var i = 0; i < collection.NumGeometries; i++) foreach (var child in Lines(collection.GetGeometryN(i))) yield return child;
    }

    private static XYZ Lift(Coordinate p, PatternFace face) => new(p.X, p.Y,
        face.Origin.Z - (face.Normal.X * (p.X - face.Origin.X) + face.Normal.Y * (p.Y - face.Origin.Y)) / face.Normal.Z);

    private static string ValidatePath(string path, string extension)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.GetExtension(path).Equals(extension, StringComparison.OrdinalIgnoreCase) || !File.Exists(path))
            throw new InvalidOperationException($"Select an existing {extension} file: {path}");
        return Path.GetFullPath(path);
    }

    internal static string AssignLevel(string path, Dictionary<string, string>? mapping, IList<string> levels)
    {
        var name = Path.GetFileName(path);
        var selected = mapping?.FirstOrDefault(p => string.Equals(p.Key, name, StringComparison.OrdinalIgnoreCase) || string.Equals(p.Key, path, StringComparison.OrdinalIgnoreCase)).Value;
        if (!string.IsNullOrWhiteSpace(selected))
            return levels.SingleOrDefault(l => string.Equals(l, selected, StringComparison.OrdinalIgnoreCase)) ?? throw new InvalidOperationException($"Unknown IFC level '{selected}' for '{name}'. Available levels: {string.Join(", ", levels)}");
        var exact = levels.Where(l => string.Equals(l, Path.GetFileNameWithoutExtension(path), StringComparison.OrdinalIgnoreCase)).ToList();
        if (exact.Count == 1) return exact[0];
        if (levels.Count == 1) return levels[0];
        throw new InvalidOperationException($"Assign DWG '{name}' to an IFC level in the filename → level mapping. Available levels: {string.Join(", ", levels)}");
    }

    internal bool IsMissing(Element output)
    {
        var identity = HostSource.IfcIdentity(output);
        return identity != null && identity.Value.File == file && !index.StoreyByGuid.ContainsKey(identity.Value.GlobalId)
            && (ownsDocument || !loadedGuids.Contains(identity.Value.GlobalId));
    }

    public void Dispose() { if (ownsDocument && document.IsValidObject) document.Close(false); }
}
