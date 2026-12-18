using CreateCeilingProfiles.Models;
using NetTopologySuite.Geometries;
using NetTopologySuite.Operation.Buffer;
using NetTopologySuite.Operation.Union;
using Geometry = NetTopologySuite.Geometries.Geometry;

namespace CreateCeilingProfiles;

internal sealed class PlateRegion
{
    internal string FaceReference { get; set; } = string.Empty;
    internal string Key { get; set; } = string.Empty;
    internal XYZ Center { get; set; } = XYZ.Zero;
    internal XYZ XAxis { get; set; } = XYZ.BasisX;
    internal XYZ Normal { get; set; } = XYZ.BasisZ;
    internal double Width { get; set; }
    internal double Height { get; set; }
    internal Polygon Footprint { get; set; } = null!;
    internal XYZ PlaneOrigin { get; set; } = XYZ.Zero;
}

/// <summary>Subtracts profiles within the plate body and optional edge clearance, without assuming an evenly spaced grid.</summary>
internal static class PlateLayout
{
    private static readonly GeometryFactory Factory = new(new PrecisionModel(1e6));
    private const double ChordTolerance = 0.1 / 304.8; // 0.1 mm on curved boundaries.
    internal const int MaximumInstances = 10000;

    internal static List<PlateRegion> Compute(Element owner, HatchAnalyze data, CurveLoop profile, CreateCeilingProfilesArgs args, CancellationToken token)
    {
        var tolerance = owner.Document.Application.ShortCurveTolerance;
        var points = profile.SelectMany(Flatten).ToList();
        var sectionPoints = new List<Coordinate>();
        foreach (var point in points)
        {
            var coordinate = new Coordinate(Math.Round(point.X, 9), Math.Round(point.Y, 9));
            if (sectionPoints.Count == 0 || !sectionPoints[sectionPoints.Count - 1].Equals2D(coordinate)) sectionPoints.Add(coordinate);
        }
        if (!sectionPoints[0].Equals2D(sectionPoints[sectionPoints.Count - 1])) sectionPoints.Add(sectionPoints[0].Copy());
        var section = Factory.CreatePolygon(sectionPoints.ToArray());
        if (!section.IsValid) throw new InvalidOperationException("The profile cross-section could not be resolved for plate sizing.");
        var sectionBounds = section.EnvelopeInternal;
        var outside = (owner is not Floor ? args.Allowances.AdditionalBottom : args.Allowances.AdditionalTop) / 304.8;
        var inside = (owner is not Floor ? args.Allowances.AdditionalTop : args.Allowances.AdditionalBottom) / 304.8;
        var thickness = args.Plates.PlateThickness / 304.8;
        var margin = args.Plates.PlateMargin / 304.8;
        var result = new List<PlateRegion>();
        foreach (var face in data.Faces)
        {
            token.ThrowIfCancellationRequested();
            if (face.Thickness + outside + inside <= 1e-9)
                throw new InvalidOperationException("Additional top and bottom leave no positive clipping thickness. Increase either allowance.");
            // Local profile Y points into both ceilings and floors. Only material
            // inside the actual plate body can block a plate: the default flange
            // at Y=-3..0 is below it, while the vertical web at Y=0..53 is inside.
            // Polygon extraction discards mere line contact with the lower flange.
            var low = Math.Max(0, -outside);
            var high = Math.Min(thickness, face.Thickness + inside);
            if (high - low <= 1e-9)
                throw new InvalidOperationException("The profile does not intersect the plate thickness. Adjust plate thickness or clipping allowances.");
            var clippedSection = section.Intersection(Factory.ToGeometry(new Envelope(sectionBounds.MinX - 1, sectionBounds.MaxX + 1, low, high)));
            var widths = Polygons(clippedSection).Select(p => p.EnvelopeInternal).Where(e => e.Width > 1e-8).ToList();
            if (widths.Count == 0) throw new InvalidOperationException("The profile has no width inside the plate thickness. Adjust the profile, plate thickness or clipping allowances.");
            var x = GridAxis(face); var y = face.Normal.CrossProduct(x).Normalize();
            Coordinate To2D(XYZ p) => new(Math.Round((p - face.Origin).DotProduct(x), 6), Math.Round((p - face.Origin).DotProduct(y), 6));
            XYZ To3D(Coordinate p) => face.Origin + x * p.X + y * p.Y;
            Geometry host = Factory.CreatePolygon();
            var strips = new List<Geometry>();
            foreach (var loop in face.Boundaries)
            {
                var coordinates = new List<Coordinate>();
                foreach (var curve in loop)
                    foreach (var point in Flatten(curve).Select(To2D))
                        if (coordinates.Count == 0 || !coordinates[coordinates.Count - 1].Equals2D(point)) coordinates.Add(point);
                if (!coordinates[0].Equals2D(coordinates[coordinates.Count - 1])) coordinates.Add(coordinates[0].Copy());
                var polygon = Factory.CreatePolygon(coordinates.ToArray());
                if (!polygon.IsValid) throw new InvalidOperationException("The host boundary could not be resolved into plate areas.");
                // Even/odd nesting handles holes and multiple disconnected outer loops.
                host = host.SymmetricDifference(polygon);
                var boundary = Factory.CreateLineString(coordinates.ToArray());
                foreach (var width in widths) strips.Add(Band(boundary, width.MinX, width.MaxX));
            }
            foreach (var line in face.ProfileLines)
            {
                token.ThrowIfCancellationRequested();
                var path = Factory.CreateLineString(new[] { To2D(line.GetEndPoint(0)), To2D(line.GetEndPoint(1)) });
                foreach (var width in widths) strips.Add(Band(path, width.MinX, width.MaxX));
            }
            var occupied = UnaryUnionOp.Union(strips);
            // Expand the occupied footprint rather than just parallel offsets:
            // this also clears finite dash ends, corners and opening perimeters.
            if (margin > 0)
                occupied = BufferOp.Buffer(occupied, margin, new BufferParameters { JoinStyle = JoinStyle.Mitre, MitreLimit = 10 });
            token.ThrowIfCancellationRequested();
            var clear = host.Difference(occupied);
            foreach (var polygon in Polygons(clear))
            {
                token.ThrowIfCancellationRequested();
                var bounds = polygon.EnvelopeInternal;
                if (bounds.Width < tolerance || bounds.Height < tolerance || polygon.Area < tolerance * tolerance) continue;
                var center = Factory.CreatePoint(new Coordinate((bounds.MinX + bounds.MaxX) / 2, (bounds.MinY + bounds.MaxY) / 2));
                if (!polygon.Covers(center)) center = polygon.Centroid;
                if (!polygon.Covers(center)) center = polygon.InteriorPoint;
                var world = To3D(center.Coordinate);
                result.Add(new PlateRegion
                {
                    FaceReference = face.Reference, Center = world, XAxis = x, Normal = face.Normal,
                    Width = bounds.Width, Height = bounds.Height,
                    Footprint = polygon, PlaneOrigin = face.Origin,
                    Key = face.Reference + "|" + GeometrySignature.Number(center.X) + "," + GeometrySignature.Number(center.Y) + "|" + GeometrySignature.Point(x) + "|" +
                          GeometrySignature.Number(bounds.Width) + "|" + GeometrySignature.Number(bounds.Height)
                });
                if (result.Count > MaximumInstances) throw new InvalidOperationException($"More than {MaximumInstances} plate areas were found on one host. Existing output was preserved.");
            }
        }
        return result.OrderBy(r => r.Key, StringComparer.Ordinal).ToList();
    }

    private static Geometry Band(LineString line, double minX, double maxX)
    {
        // PlaceProfile uses inward.CrossProduct(tangent), i.e. the right side of
        // an oriented path. Single-sided buffers preserve asymmetric profiles.
        var options = new BufferParameters { IsSingleSided = true, EndCapStyle = EndCapStyle.Flat, JoinStyle = JoinStyle.Mitre, MitreLimit = 10 };
        Geometry Side(double distance) => Math.Abs(distance) < 1e-10 ? Factory.CreatePolygon() : BufferOp.Buffer(line, distance, options);
        var left = -maxX; var right = -minX;
        if (left <= 0 && right >= 0) return Side(left).Union(Side(right));
        return left > 0 ? Side(right).Difference(Side(left)) : Side(left).Difference(Side(right));
    }

    private static XYZ GridAxis(PatternFace face)
    {
        var x = XYZ.BasisX - face.Normal * XYZ.BasisX.DotProduct(face.Normal);
        if (x.GetLength() < 1e-6) x = XYZ.BasisY - face.Normal * XYZ.BasisY.DotProduct(face.Normal);
        x = x.Normalize(); var y = face.Normal.CrossProduct(x).Normalize();
        var directions = face.ProfileLines.OfType<Line>().Select(l =>
        {
            var angle = Math.Atan2(l.Direction.DotProduct(y), l.Direction.DotProduct(x));
            angle = ((angle % (Math.PI / 2)) + Math.PI / 2) % (Math.PI / 2);
            if (angle < 1e-6 || Math.Abs(angle - Math.PI / 2) < 1e-6) angle = 0;
            return (Angle: Math.Round(angle, 6), l.Length);
        }).GroupBy(a => a.Angle).OrderByDescending(g => g.Sum(a => a.Length)).ThenBy(g => g.Key).FirstOrDefault();
        var rotation = directions?.Key ?? 0;
        return x * Math.Cos(rotation) + y * Math.Sin(rotation);
    }

    private static IEnumerable<Polygon> Polygons(Geometry geometry)
    {
        if (geometry is Polygon polygon) { if (!polygon.IsEmpty) yield return polygon; }
        else if (geometry is GeometryCollection collection)
            for (var i = 0; i < collection.NumGeometries; i++)
                foreach (var item in Polygons(collection.GetGeometryN(i))) yield return item;
    }

    internal static IEnumerable<XYZ> Flatten(Curve curve)
    {
        if (curve is Line) return new[] { curve.GetEndPoint(0), curve.GetEndPoint(1) };
        var result = new List<XYZ> { curve.Evaluate(0, true) };
        void Subdivide(double a, double b, int depth)
        {
            var start = curve.Evaluate(a, true); var end = curve.Evaluate(b, true);
            var middle = curve.Evaluate((a + b) / 2, true);
            var quarter = curve.Evaluate((3 * a + b) / 4, true);
            var threeQuarter = curve.Evaluate((a + 3 * b) / 4, true);
            if (depth < 16 && (middle.DistanceTo((start + end) / 2) > ChordTolerance ||
                quarter.DistanceTo(start * 0.75 + end * 0.25) > ChordTolerance ||
                threeQuarter.DistanceTo(start * 0.25 + end * 0.75) > ChordTolerance))
            { Subdivide(a, (a + b) / 2, depth + 1); Subdivide((a + b) / 2, b, depth + 1); }
            else result.Add(end);
        }
        Subdivide(0, 1, 0);
        return result;
    }
}
