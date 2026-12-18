using CW.Assistant.Extensions.Revit.Extensions;

namespace CreateCeilingProfiles;

/// <summary>Planar circle/rectangle clipping with a bounded 0.01 mm chord fallback.</summary>
internal static class CircularStrip
{
    internal static Solid Create(Line path, CurveLoop section, Arc circle, XYZ inward, SolidOptions options, double tolerance)
    {
        try { return CreateAnalytic(path, section, circle, inward, options, tolerance); }
        catch (Exception ex) when (ex is Autodesk.Revit.Exceptions.ApplicationException || ex is InvalidOperationException)
        {
            // A clipped dash can leave a circular edge shorter than Revit permits.
            // Keep a closed solid using the same short-edge builder as plates.
            // Circle chord error is bounded by 0.01 mm.
            var factory = new NetTopologySuite.Geometries.GeometryFactory();
            var points = section.SelectMany(c => c.Tessellate()).ToList();
            var low = points.Min(p => p.Y); var high = points.Max(p => p.Y);
            var min = points.Min(p => p.X); var max = points.Max(p => p.X);
            var u = path.Direction; var v = inward.CrossProduct(u).Normalize();
            var delta = circle.Center - path.GetEndPoint(0);
            var cx = delta.DotProduct(u); var cy = delta.DotProduct(v);
            var count = (int)Math.Ceiling(Math.PI / Math.Acos(1 - 0.01 / 304.8 / circle.Radius));
            var ring = Enumerable.Range(0, count).Select(i => new NetTopologySuite.Geometries.Coordinate(
                cx + circle.Radius * Math.Cos(2 * Math.PI * i / count),
                cy + circle.Radius * Math.Sin(2 * Math.PI * i / count))).ToList();
            ring.Add(ring[0].Copy());
            var disk = factory.CreatePolygon(ring.ToArray());
            var box = factory.ToGeometry(new NetTopologySuite.Geometries.Envelope(0, path.Length, min, max));
            var clipped = disk.Intersection(box) as NetTopologySuite.Geometries.Polygon
                ?? throw new InvalidOperationException("Circular strip did not produce one closed footprint.", ex);
            clipped = (NetTopologySuite.Geometries.Polygon)NetTopologySuite.Simplify.TopologyPreservingSimplifier.Simplify(clipped, 1e-7);
            const double scale = 100;
            clipped = (NetTopologySuite.Geometries.Polygon)NetTopologySuite.Geometries.Utilities.AffineTransformation.ScaleInstance(scale, scale).Transform(clipped);
            var transform = Transform.Identity; transform.Origin = path.GetEndPoint(0) + inward * high;
            transform.BasisX = u; transform.BasisY = v; transform.BasisZ = inward;
            using var solid = PlateShape.Extrude(clipped, (high - low) * scale, tolerance, options.MaterialId, options.GraphicsStyleId).OfType<Solid>().Single();
            return SolidUtils.CreateTransformed(solid, transform.ScaleBasis(1 / scale));
        }
    }

    private static Solid CreateAnalytic(Line path, CurveLoop section, Arc circle, XYZ inward, SolidOptions options, double tolerance)
    {
        var points = section.SelectMany(c => c.Tessellate()).ToList();
        var low = points.Min(p => p.Y); var high = points.Max(p => p.Y);
        var min = points.Min(p => p.X); var max = points.Max(p => p.X);
        var u = path.Direction; var v = inward.CrossProduct(u).Normalize();
        var start = path.GetEndPoint(0); var delta = circle.Center - start;
        var cx = delta.DotProduct(u); var cy = delta.DotProduct(v); var radius = circle.Radius;
        XYZ World(double x, double y) => start + u * x + v * y + inward * low;
        var corners = new (double X, double Y)[] { (0, min), (path.Length, min), (path.Length, max), (0, max) };
        var curves = new List<Curve>();
        var angles = new List<double>();
        for (var i = 0; i < 4; i++)
        {
            var a = corners[i]; var b = corners[(i + 1) % 4];
            var dx = b.X - a.X; var dy = b.Y - a.Y;
            var ax = a.X - cx; var ay = a.Y - cy;
            var aa = dx * dx + dy * dy; var bb = 2 * (ax * dx + ay * dy);
            var cc = ax * ax + ay * ay - radius * radius;
            var cuts = new List<double> { 0, 1 }; var disc = bb * bb - 4 * aa * cc;
            if (disc >= 0)
                foreach (var t in new[] { (-bb - Math.Sqrt(disc)) / (2 * aa), (-bb + Math.Sqrt(disc)) / (2 * aa) })
                    if (t >= 0 && t <= 1)
                    {
                        cuts.Add(t);
                        var angle = Math.Atan2(a.Y + dy * t - cy, a.X + dx * t - cx);
                        angles.Add(angle < 0 ? angle + 2 * Math.PI : angle);
                    }
            cuts = cuts.Distinct().OrderBy(t => t).ToList();
            for (var j = 0; j + 1 < cuts.Count; j++)
            {
                var t = (cuts[j] + cuts[j + 1]) / 2;
                var x = a.X + dx * t - cx; var y = a.Y + dy * t - cy;
                var p = World(a.X + dx * cuts[j], a.Y + dy * cuts[j]);
                var q = World(a.X + dx * cuts[j + 1], a.Y + dy * cuts[j + 1]);
                if (x * x + y * y <= radius * radius + 1e-9 && p.DistanceTo(q) > tolerance)
                    curves.Add(Line.CreateBound(p, q));
            }
        }
        angles = angles.Distinct().OrderBy(t => t).ToList();
        if (angles.Count == 0) angles.AddRange(new[] { 0.0, Math.PI });
        angles.Add(angles[0] + 2 * Math.PI);
        XYZ At(double t) => World(cx + radius * Math.Cos(t), cy + radius * Math.Sin(t));
        for (var i = 0; i + 1 < angles.Count; i++)
        {
            var mid = (angles[i] + angles[i + 1]) / 2;
            var x = cx + radius * Math.Cos(mid); var y = cy + radius * Math.Sin(mid);
            if (x >= -1e-9 && x <= path.Length + 1e-9 && y >= min - 1e-9 && y <= max + 1e-9 &&
                radius * (angles[i + 1] - angles[i]) > tolerance)
                curves.Add(Arc.Create(At(angles[i]), At(angles[i + 1]), At(mid)));
        }
        CurveUtils.SortCurvesContiguous(curves, false);
        using var loop = CurveLoop.Create(curves);
        return GeometryCreationUtilities.CreateExtrusionGeometry(new[] { loop }, inward, high - low, options);
    }
}
