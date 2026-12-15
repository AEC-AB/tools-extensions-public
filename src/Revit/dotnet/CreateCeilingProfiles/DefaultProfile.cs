namespace CreateCeilingProfiles;

internal static class DefaultProfile
{
    internal const string Id = "__builtin_ceiling_profile__";
    internal const string Label = "Built-in Ceiling Profile (60 mm)";

    internal static bool IsSelected(string? name) => string.IsNullOrWhiteSpace(name) || name == Id || name == "__builtin_rectangular_24x30__";

    internal static CurveLoop Create()
    {
        // Centred on the pattern line; positive Y extends into the host.
        // Measured from CeilingProfile: CeilingProfile, in millimetres.
        // Preserve its family origin, flange and both stems exactly.
        var outline = new (double X, double Y)[]
        {
            (30, -3), (30, 0), (2, 0), (2, 53), (-2, 53), (-2, 0),
            (-30, 0), (-30, -3), (-0.5, -3), (-0.5, -23), (0.5, -23), (0.5, -3)
        };
        var points = outline.Select(p => new XYZ(p.X / 304.8, p.Y / 304.8, 0)).ToArray();
        var loop = new CurveLoop();
        for (var i = 0; i < points.Length; i++)
            loop.Append(Line.CreateBound(points[i], points[(i + 1) % points.Length]));
        return loop;
    }
}
