using CreateCeilingProfiles.Models;
using NetTopologySuite.Geometries;
using Geometry = NetTopologySuite.Geometries.Geometry;

namespace CreateCeilingProfiles;

/// <summary>Planar clipping fallback for straight members with orthogonal profile sections.</summary>
internal static class PlanarStrip
{
    internal static List<GeometryObject> Create(Line path, CurveLoop profile, PatternFace face,
        double lowLimit, double highLimit, SolidOptions options, double tolerance)
    {
        var sections = ProfileSections.ForCircularHost(profile, lowLimit, highLimit, out var rectangular);
        try
        {
            if (!rectangular) throw new InvalidOperationException("Planar profile clipping requires an orthogonal section.");
            var factory = new GeometryFactory(new PrecisionModel(1e7));
            var inward = -face.Normal; var x = path.Direction; var y = inward.CrossProduct(x).Normalize();
            var start = path.GetEndPoint(0);
            Geometry footprint = factory.CreatePolygon();
            foreach (var boundary in face.Boundaries)
            {
                var coordinates = new List<Coordinate>();
                foreach (var p in boundary.SelectMany(PlateLayout.Flatten))
                {
                    var delta = p - start;
                    var c = new Coordinate(Math.Round(delta.DotProduct(x), 7), Math.Round(delta.DotProduct(y), 7));
                    if (coordinates.Count == 0 || !coordinates[coordinates.Count - 1].Equals2D(c)) coordinates.Add(c);
                }
                if (!coordinates[0].Equals2D(coordinates[coordinates.Count - 1])) coordinates.Add(coordinates[0].Copy());
                footprint = footprint.SymmetricDifference(factory.CreatePolygon(coordinates.ToArray()));
            }
            IEnumerable<Polygon> Polygons(Geometry geometry)
            {
                if (geometry is Polygon p && !p.IsEmpty) yield return p;
                else if (geometry is GeometryCollection c)
                    for (var i = 0; i < c.NumGeometries; i++) foreach (var p2 in Polygons(c.GetGeometryN(i))) yield return p2;
            }
            var result = new List<GeometryObject>();
            foreach (var section in sections)
            {
                var points = section.Select(c => c.GetEndPoint(0)).ToList();
                var low = points.Min(p => p.Y); var high = points.Max(p => p.Y);
                var clip = footprint.Intersection(factory.ToGeometry(new Envelope(0, path.Length, points.Min(p => p.X), points.Max(p => p.X))));
                foreach (var polygon in Polygons(clip))
                {
                    if (polygon.Area < 1e-12) continue;
                    var simple = (Polygon)NetTopologySuite.Simplify.TopologyPreservingSimplifier.Simplify(polygon, 0.01 / 304.8);
                    var frame = Transform.Identity; frame.Origin = start + inward * high;
                    frame.BasisX = x; frame.BasisY = y; frame.BasisZ = inward;
                    foreach (var solid in PlateShape.Extrude(simple, high - low, tolerance, options.MaterialId, options.GraphicsStyleId).Cast<Solid>())
                    {
                        result.Add(SolidUtils.CreateTransformed(solid, frame)); solid.Dispose();
                    }
                }
            }
            return result;
        }
        finally { foreach (var section in sections) section.Dispose(); }
    }
}
