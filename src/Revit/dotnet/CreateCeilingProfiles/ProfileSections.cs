namespace CreateCeilingProfiles;

/// <summary>Exact rectangular bands for orthogonal sections at circular boundaries.</summary>
internal static class ProfileSections
{
    internal static List<CurveLoop> ForCircularHost(CurveLoop profile, double minimum, double maximum, out bool depthClipped)
    {
        depthClipped = false;
        var curves = profile.ToList();
        if (curves.Any(c => c is not Line)) return new() { CurveLoop.CreateViaTransform(profile, Transform.Identity) };
        var points = curves.Select(c => c.GetEndPoint(0)).ToList();
        for (var i = 0; i < points.Count; i++)
        {
            var a = points[i]; var b = points[(i + 1) % points.Count];
            if (Math.Abs(a.X - b.X) > 1e-8 && Math.Abs(a.Y - b.Y) > 1e-8)
                return new() { CurveLoop.CreateViaTransform(profile, Transform.Identity) };
        }
        depthClipped = true;
        var levels = points.Select(p => Math.Max(minimum, Math.Min(maximum, p.Y)))
            .Select(y => Math.Round(y, 9)).Distinct().OrderBy(y => y).ToList();
        var result = new List<CurveLoop>();
        for (var i = 0; i + 1 < levels.Count; i++)
        {
            var low = levels[i]; var high = levels[i + 1]; var middle = (low + high) / 2;
            var xs = new List<double>();
            for (var j = 0; j < points.Count; j++)
            {
                var a = points[j]; var b = points[(j + 1) % points.Count];
                if ((a.Y < middle && b.Y > middle) || (b.Y < middle && a.Y > middle))
                    xs.Add(a.X + (middle - a.Y) * (b.X - a.X) / (b.Y - a.Y));
            }
            xs.Sort();
            for (var j = 0; j + 1 < xs.Count; j += 2)
            {
                var corners = new[] { new XYZ(xs[j], low, 0), new XYZ(xs[j + 1], low, 0),
                    new XYZ(xs[j + 1], high, 0), new XYZ(xs[j], high, 0) };
                var loop = new CurveLoop();
                for (var k = 0; k < 4; k++) loop.Append(Line.CreateBound(corners[k], corners[(k + 1) % 4]));
                result.Add(loop);
            }
        }
        return result;
    }
}
