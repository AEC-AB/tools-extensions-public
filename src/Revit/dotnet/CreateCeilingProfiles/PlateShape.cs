using System.Security.Cryptography;
using System.Text;
using NetTopologySuite.Geometries;
using NetTopologySuite.Triangulate.Polygon;

namespace CreateCeilingProfiles;

/// <summary>A translation/quarter-turn independent plate definition. Holes remain part of the identity.</summary>
internal sealed class PlateShape
{
    internal string Key { get; private set; } = string.Empty;
    internal Polygon Polygon { get; private set; } = null!;
    internal Transform Placement { get; private set; } = null!;
    internal double Thickness { get; private set; }
    private const double Precision = 30480; // 0.01 mm. Avoid duplicate types from floating point export noise.

    internal void TransformPlacement(Transform transform) => Placement = transform.Multiply(Placement);

    internal static PlateShape Create(PlateRegion region, double thickness)
    {
        thickness = Math.Round(thickness * Precision) / Precision;
        PlateShape? best = null;
        string? bestText = null;
        var factory = region.Footprint.Factory;
        // Local +Z points down; z=0 is the lower face on ceilings and floors.
        // Reflect floor coordinates into this frame to retain shared geometry types.
        var direction = region.Normal.Z > 0 ? -1.0 : 1.0;
        var normal = region.Normal * direction;
        var worldY = normal.CrossProduct(region.XAxis);
        var bottom = region.PlaneOrigin + (direction < 0 ? -region.Normal * thickness : XYZ.Zero);
        for (var turn = 0; turn < 4; turn++)
        {
            var c = new[] { 1, 0, -1, 0 }[turn]; var s = new[] { 0, 1, 0, -1 }[turn];
            Coordinate Rotate(Coordinate p) => new(c * p.X - s * p.Y * direction, s * p.X + c * p.Y * direction);
            var rotated = region.Footprint.Coordinates.Select(Rotate).ToList();
            var minX = rotated.Min(p => p.X); var minY = rotated.Min(p => p.Y);
            LinearRing Ring(LineString ring)
            {
                var coordinates = ring.Coordinates.Select(Rotate).Select(p => new Coordinate(
                    Math.Round((p.X - minX) * Precision) / Precision, Math.Round((p.Y - minY) * Precision) / Precision)).ToArray();
                var distinct = new List<Coordinate>();
                foreach (var p in coordinates) if (distinct.Count == 0 || !distinct[distinct.Count - 1].Equals2D(p)) distinct.Add(p);
                if (!distinct[0].Equals2D(distinct[distinct.Count - 1])) distinct.Add(distinct[0].Copy());
                return factory.CreateLinearRing(distinct.ToArray());
            }
            var polygon = factory.CreatePolygon(Ring(region.Footprint.ExteriorRing),
                Enumerable.Range(0, region.Footprint.NumInteriorRings).Select(i => Ring(region.Footprint.GetInteriorRingN(i))).ToArray());
            if (!polygon.IsValid || polygon.Area <= 0) throw new InvalidOperationException("The plate outline cannot be represented at 0.01 mm precision.");
            polygon.Normalize();
            var text = "plate-v2-bottom-center|" + GeometrySignature.Number(thickness) + "|" + polygon.AsText();
            if (bestText != null && string.CompareOrdinal(text, bestText) >= 0) continue;
            var placement = Transform.Identity;
            placement.Origin = bottom + region.XAxis * (c * minX + s * minY) + worldY * (-s * minX + c * minY);
            placement.BasisX = region.XAxis * c - worldY * s;
            placement.BasisY = region.XAxis * s + worldY * c;
            placement.BasisZ = normal;
            var bounds = polygon.EnvelopeInternal;
            var centerX = (bounds.MinX + bounds.MaxX) / 2;
            var centerY = (bounds.MinY + bounds.MaxY) / 2;
            placement.Origin = placement.OfPoint(new XYZ(centerX, centerY, 0));
            polygon = (Polygon)NetTopologySuite.Geometries.Utilities.AffineTransformation
                .TranslationInstance(-centerX, -centerY).Transform(polygon);
            using var hash = SHA256.Create();
            best = new PlateShape { Polygon = polygon, Thickness = thickness, Placement = placement,
                Key = BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "") };
            bestText = text;
        }
        return best!;
    }

    internal static IList<GeometryObject> Extrude(NetTopologySuite.Geometries.Polygon polygon, double thickness, double tolerance, ElementId material, ElementId? graphicsStyleId = null) =>
        new PlateShape { Polygon = polygon, Thickness = thickness }.Geometry(tolerance, material, graphicsStyleId: graphicsStyleId);

    internal IList<GeometryObject> ValidatedGeometry(DirectShapeType type, double tolerance, ElementId style)
    {
        var geometry = Geometry(tolerance, graphicsStyleId: style);
        if (type.IsValidShape(geometry)) return geometry;
        foreach (var item in geometry) item.Dispose();
        // Quantized CAD intersections can create 0.01 mm stair-step corners that
        // produce a solid but fail DirectShape validation. Remove only detail within
        // the definition precision, retaining holes and the original placement.
        var simple = new PlateShape { Polygon = (Polygon)NetTopologySuite.Simplify.TopologyPreservingSimplifier.Simplify(Polygon, 1 / Precision), Thickness = Thickness };
        geometry = simple.Geometry(tolerance, graphicsStyleId: style);
        if (type.IsValidShape(geometry)) return geometry;
        foreach (var item in geometry) item.Dispose();
        try
        {
            geometry = simple.Geometry(tolerance, graphicsStyleId: style, forceTessellation: true);
            if (type.IsValidShape(geometry)) return geometry;
            foreach (var item in geometry) item.Dispose();
        }
        catch (Autodesk.Revit.Exceptions.ApplicationException) { }
        throw new InvalidOperationException("The plate contains details below Revit's solid geometry tolerance. Adjust the plate margin to remove narrow slivers.");
    }

    internal IList<GeometryObject> Geometry(double shortCurveTolerance = 1 / 304.8, ElementId? material = null, bool allowScale = true, ElementId? graphicsStyleId = null, bool forceTessellation = false)
    {
        var rings = new[] { Polygon.ExteriorRing }.Concat(Enumerable.Range(0, Polygon.NumInteriorRings).Select(Polygon.GetInteriorRingN)).ToList();
        if (!forceTessellation && rings.All(r => r.Coordinates.Zip(r.Coordinates.Skip(1), (a, b) => a.Distance(b)).All(d => d > shortCurveTolerance)))
        {
            var loops = new List<CurveLoop>();
            try
            {
                foreach (var ring in rings)
                {
                    var loop = new CurveLoop(); loops.Add(loop);
                    var points = ring.Coordinates;
                    for (var i = 0; i < points.Length - 1; i++) loop.Append(Line.CreateBound(
                        new XYZ(points[i].X, points[i].Y, 0), new XYZ(points[i + 1].X, points[i + 1].Y, 0)));
                }
                return new List<GeometryObject> { GeometryCreationUtilities.CreateExtrusionGeometry(loops, -XYZ.BasisZ, Thickness, new SolidOptions(material ?? ElementId.InvalidElementId, graphicsStyleId ?? ElementId.InvalidElementId)) };
            }
            catch (Autodesk.Revit.Exceptions.ApplicationException) { /* Try the short-edge capable solid builder below. */ }
            finally { foreach (var loop in loops) loop.Dispose(); }
        }
        // Construct sub-tolerance corners at a larger scale, then restore the exact dimensions.
        if (allowScale && !forceTessellation)
        {
            const double scale = 100;
            var scaled = (Polygon)NetTopologySuite.Geometries.Utilities.AffineTransformation.ScaleInstance(scale, scale).Transform(Polygon);
            var shape = new PlateShape { Polygon = scaled, Thickness = Thickness * scale };
            var geometry = shape.Geometry(shortCurveTolerance, material, false, graphicsStyleId);
            return geometry.Cast<Solid>().Select(s => (GeometryObject)SolidUtils.CreateTransformed(s, Transform.Identity.ScaleBasis(1 / scale))).ToList();
        }
        // Tessellated faces avoid Revit's short-curve limit on clipped/curved boundaries.
        // A solid is required: never silently substitute an open mesh for a plate.
        using var builder = new TessellatedShapeBuilder();
        builder.GraphicsStyleId = graphicsStyleId ?? ElementId.InvalidElementId;
        builder.OpenConnectedFaceSet(false);
        void Face(IEnumerable<XYZ> points)
        {
            using var face = new TessellatedFace(points.ToList(), material ?? ElementId.InvalidElementId);
            builder.AddFace(face);
        }
        var triangles = PolygonTriangulator.Triangulate(Polygon);
        for (var i = 0; i < triangles.NumGeometries; i++)
        {
            var p = triangles.GetGeometryN(i).Coordinates.Take(3).ToArray();
            if ((p[1].X - p[0].X) * (p[2].Y - p[0].Y) - (p[1].Y - p[0].Y) * (p[2].X - p[0].X) < 0) Array.Reverse(p);
            Face(p.Select(v => new XYZ(v.X, v.Y, 0)));
            Face(p.Reverse().Select(v => new XYZ(v.X, v.Y, -Thickness)));
        }
        void Walls(LineString ring, bool hole)
        {
            var p = ring.Coordinates;
            var ccw = NetTopologySuite.Algorithm.Orientation.IsCCW(p);
            if (ccw == hole) p = p.Reverse().ToArray();
            for (var i = 0; i < p.Length - 1; i++)
                Face(new[] { new XYZ(p[i].X, p[i].Y, 0), new XYZ(p[i].X, p[i].Y, -Thickness),
                    new XYZ(p[i + 1].X, p[i + 1].Y, -Thickness), new XYZ(p[i + 1].X, p[i + 1].Y, 0) });
        }
        Walls(Polygon.ExteriorRing, false);
        for (var i = 0; i < Polygon.NumInteriorRings; i++) Walls(Polygon.GetInteriorRingN(i), true);
        builder.CloseConnectedFaceSet();
        builder.Target = TessellatedShapeBuilderTarget.Solid; builder.Fallback = TessellatedShapeBuilderFallback.Abort;
        builder.Build();
        var result = builder.GetBuildResult().GetGeometricalObjects();
        if (result.Count == 0 || result.Any(g => g is not Solid)) throw new InvalidOperationException("Could not construct a closed plate solid.");
        return result;
    }
}
