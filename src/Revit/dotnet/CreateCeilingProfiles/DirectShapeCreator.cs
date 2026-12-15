using CreateCeilingProfiles.Models;
using CW.Assistant.Extensions.Revit.Extensions;
using CW.Assistant.Extensions.Revit.Services;

namespace CreateCeilingProfiles;

internal sealed class DirectShapeCreator
{
    internal List<GeometryObject> ComputeProfileSolids(Element host, HatchAnalyze data, CurveLoop profile,
        CreateCeilingProfilesArgs args, CancellationToken token, ElementId? graphicsStyleId = null)
    {
        var result = new List<GeometryObject>();
        var isCeiling = host is not Floor;
        var outside = (isCeiling ? args.Allowances.AdditionalBottom : args.Allowances.AdditionalTop) / 304.8;
        var inside = (isCeiling ? args.Allowances.AdditionalTop : args.Allowances.AdditionalBottom) / 304.8;
        var profilePoints = profile.SelectMany(c => c.Tessellate()).ToList();
        var halfWidth = profilePoints.Max(p => Math.Abs(p.X));
        foreach (var face in data.Faces)
        {
            token.ThrowIfCancellationRequested();
            if (face.Thickness + outside + inside <= 1e-9)
                throw new InvalidOperationException("Additional top and bottom leave no positive clipping thickness. Increase either allowance.");
            var inward = -face.Normal;
            var circleBoundary = CircularBoundary(face.Boundaries);
            var depthClipped = false;
            var sections = circleBoundary == null
                ? new List<CurveLoop> { CurveLoop.CreateViaTransform(profile, Transform.Identity) }
                : ProfileSections.ForCircularHost(profile, -outside, face.Thickness + inside, out depthClipped);
            // The section is depth-clipped before construction on circular hosts.
            // Extend only the clipping cylinder's caps to avoid coincident/sliver faces.
            var capMargin = depthClipped ? 1 / 304.8 : 0;
            var shiftedLoops = face.Boundaries.Select(l => CurveLoop.CreateViaTransform(l, Transform.CreateTranslation(face.Normal * (outside + capMargin)))).ToList();
            var options = new SolidOptions(face.MaterialId, graphicsStyleId ?? ElementId.InvalidElementId);
            using var envelope = GeometryCreationUtilities.CreateExtrusionGeometry(shiftedLoops, inward, face.Thickness + outside + inside + 2 * capMargin, options);
            foreach (var section in sections)
            {
                var sectionPoints = section.SelectMany(c => c.Tessellate()).ToList();
                halfWidth = sectionPoints.Max(p => Math.Abs(p.X));
                var withinDepth = sectionPoints.Min(p => p.Y) >= -outside && sectionPoints.Max(p => p.Y) <= face.Thickness + inside;
                foreach (var path in face.ProfileLines)
                {
                    token.ThrowIfCancellationRequested();
                    var sweepPath = (Line)path;
                    using var loop = PlaceProfile(sweepPath, section, inward);
                    var solid = GeometryCreationUtilities.CreateExtrusionGeometry(new[] { loop }, sweepPath.Direction, sweepPath.Length, options);
                    // Revit already clips hatch centerlines, so only profiles near an edge/hole
                    // need the costly solid Boolean. Curved boundaries take the conservative path.
                    if (!withinDepth || !ClearOfEdges(path, face.Boundaries, halfWidth + 1e-5))
                    {
                        try { solid = Intersect(envelope, solid); }
                        catch (Autodesk.Revit.Exceptions.InvalidOperationException)
                        {
                            // A strip cap tangent to a circular face can defeat the solid kernel.
                            // Extend boundary endpoints before exact clipping; interior dash ends
                            // remain fixed. Retry only after failure, keeping the normal path fast.
                            var circle = CircularBoundary(face.Boundaries);
                            if (circle == null)
                            {
                                solid.Dispose();
                                result.AddRange(PlanarStrip.Create(sweepPath, section, face, -outside, face.Thickness + inside, options, host.Document.Application.ShortCurveTolerance));
                                continue;
                            }
                            if (!depthClipped) throw;
                            var start = path.GetEndPoint(0); var end = path.GetEndPoint(1);
                            var extension = 2 * circle.Radius;
                            using var extended = Line.CreateBound(
                                Math.Abs(start.DistanceTo(circle.Center) - circle.Radius) < host.Document.Application.ShortCurveTolerance ? start - sweepPath.Direction * extension : start,
                                Math.Abs(end.DistanceTo(circle.Center) - circle.Radius) < host.Document.Application.ShortCurveTolerance ? end + sweepPath.Direction * extension : end);
                            using var extendedSection = PlaceProfile(extended, section, inward);
                            using var extendedSolid = GeometryCreationUtilities.CreateExtrusionGeometry(new[] { extendedSection }, extended.Direction, extended.Length, options);
                            Solid trimmed;
                            try { trimmed = Intersect(envelope, extendedSolid); }
                            catch (Autodesk.Revit.Exceptions.InvalidOperationException)
                            { trimmed = CircularStrip.Create(extended, section, circle, inward, options, host.Document.Application.ShortCurveTolerance); }
                            solid.Dispose();
                            solid = trimmed;
                        }
                    }
                    if (solid.Volume > 1e-10) result.Add(solid);
                }
                foreach (var boundary in face.Boundaries)
                {
                    token.ThrowIfCancellationRequested();
                    var first = boundary.First();
                    var loop = PlaceProfile(first, section, inward);
                    // Do not silently omit perimeter geometry if a sweep cannot be constructed.
                    Solid solid;
                    try
                    {
                        solid = GeometryCreationUtilities.CreateSweptGeometry(boundary, 0, first.GetEndParameter(0), new[] { loop }, options);
                        solid = Intersect(envelope, solid);
                    }
                    catch (Autodesk.Revit.Exceptions.ApplicationException) when (boundary.All(c => c is Line))
                    {
                        // Small jogs in imported outlines can make a closed sweep self-intersect.
                        // Build the straight members independently, with overlapping end joints,
                        // and clip every member to the same exact ceiling envelope.
                        foreach (var edge in boundary.Cast<Line>())
                        {
                            token.ThrowIfCancellationRequested();
                            using var extended = Line.CreateBound(edge.GetEndPoint(0) - edge.Direction * halfWidth,
                                edge.GetEndPoint(1) + edge.Direction * halfWidth);
                            using var placed = PlaceProfile(extended, section, inward);
                            using var member = GeometryCreationUtilities.CreateExtrusionGeometry(new[] { placed }, extended.Direction, extended.Length, options);
                            try
                            {
                                var clipped = Intersect(envelope, member);
                                if (clipped.Volume > 1e-10) result.Add(clipped); else clipped.Dispose();
                            }
                            catch (Autodesk.Revit.Exceptions.InvalidOperationException)
                            {
                                result.AddRange(PlanarStrip.Create(extended, section, face, -outside, face.Thickness + inside, options, host.Document.Application.ShortCurveTolerance));
                            }
                        }
                        continue;
                    }
                    if (solid.Volume > 1e-10) result.Add(solid);
                }
            }
            foreach (var section in sections) section.Dispose();
        }
        if (result.Count == 0) throw new InvalidOperationException("The profile does not intersect the host thickness. Check the profile origin and height.");
        return result;
    }

    private static Solid Intersect(Solid envelope, Solid profile) =>
        BooleanOperationsUtils.ExecuteBooleanOperation(envelope, profile, BooleanOperationsType.Intersect);

    private static Arc? CircularBoundary(IList<CurveLoop> boundaries)
    {
        // Restrict extension to a convex circular footprint. Extending through a
        // hole or concave boundary could otherwise reach a different host region.
        if (boundaries.Count != 1) return null;
        var arcs = boundaries[0].OfType<Arc>().ToList();
        var first = arcs.FirstOrDefault();
        return first != null && arcs.Count == boundaries[0].Count() &&
            arcs.All(a => a.Center.IsAlmostEqualTo(first.Center) && Math.Abs(a.Radius - first.Radius) < 1e-8) &&
            Math.Abs(arcs.Sum(a => a.Length) - 2 * Math.PI * first.Radius) < 1e-7 ? first : null;
    }

    private static CurveLoop PlaceProfile(Curve path, CurveLoop profile, XYZ inward)
    {
        var tangent = path.ComputeDerivatives(path.GetEndParameter(0), false).BasisX.Normalize();
        var transform = Transform.Identity;
        transform.Origin = path.GetEndPoint(0);
        transform.BasisX = inward.CrossProduct(tangent).Normalize();
        transform.BasisY = inward;
        transform.BasisZ = tangent;
        return CurveLoop.CreateViaTransform(profile, transform);
    }

    private static bool ClearOfEdges(Curve path, IList<CurveLoop> boundaries, double clearance)
    {
        var a = path.GetEndPoint(0); var b = path.GetEndPoint(1);
        foreach (var edge in boundaries.SelectMany(l => l))
        {
            if (edge is not Line) return false;
            var c = edge.GetEndPoint(0); var d = edge.GetEndPoint(1);
            // A separating axis (the edge normal within the face plane) bounds the
            // whole strip. For concave boundaries this is deliberately conservative.
            var delta = d - c;
            var t = (b - a).Normalize();
            var edgeDirection = delta.Normalize();
            var cross = t.CrossProduct(edgeDirection);
            var distance = Math.Min(Math.Min(PointSegmentDistance(a, c, d), PointSegmentDistance(b, c, d)),
                Math.Min(PointSegmentDistance(c, a, b), PointSegmentDistance(d, a, b)));
            if (distance <= clearance) return false;
            if (cross.GetLength() > 1e-9)
            {
                var normal = cross.Normalize();
                var s1 = (c - a).CrossProduct(t).DotProduct(normal);
                var s2 = (d - a).CrossProduct(t).DotProduct(normal);
                var s3 = (a - c).CrossProduct(edgeDirection).DotProduct(normal);
                var s4 = (b - c).CrossProduct(edgeDirection).DotProduct(normal);
                if (s1 * s2 <= 0 && s3 * s4 <= 0) return false;
            }
        }
        return true;
    }

    private static double PointSegmentDistance(XYZ p, XYZ a, XYZ b)
    {
        var v = b - a;
        var t = Math.Max(0, Math.Min(1, (p - a).DotProduct(v) / v.DotProduct(v)));
        return p.DistanceTo(a + v * t);
    }

    internal CopiedParameters PrepareParameters(Element host, IEnumerable<string> names) => new(host, names);
}
