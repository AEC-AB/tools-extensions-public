using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using CreateCeilingProfiles.Models;

namespace CreateCeilingProfiles;

internal static class GeometrySignature
{
    // ~0.3 microns: suppress export roundoff, well below Revit's short-curve tolerance.
    internal static string Number(double value) => Math.Round(value, 6).ToString("F6", CultureInfo.InvariantCulture);
    internal static string Point(XYZ p) => $"{Number(p.X)},{Number(p.Y)},{Number(p.Z)}";
    internal static string Segment(XYZ a, XYZ b)
    {
        var first = Point(a); var last = Point(b);
        return string.CompareOrdinal(first, last) < 0 ? first + ":" + last : last + ":" + first;
    }
    internal static string CurveKey(Curve c) => c.GetType().Name + ":" + string.Join(";", c.Tessellate().Select(Point));
    internal static string Compute(HatchAnalyze data, CurveLoop profile, CreateCeilingProfilesArgs args)
    {
        var text = new StringBuilder("NativePatternProfiles-v4|");
        text.Append(DefaultProfile.IsSelected(args.GetProfileName()) ? DefaultProfile.Id : args.GetProfileName())
            .Append('|').Append(Number(args.Allowances.AdditionalTop)).Append('|').Append(Number(args.Allowances.AdditionalBottom));
        foreach (var curve in profile) text.Append('|').Append(CurveKey(curve));
        foreach (var face in data.Faces.OrderBy(f => Point(f.Origin), StringComparer.Ordinal))
        {
            text.Append('|').Append(Point(face.Origin)).Append('|').Append(Point(face.Normal))
                .Append('|').Append(Number(face.Thickness)).Append('|').Append(face.MaterialId);
            foreach (var loop in face.Boundaries)
                foreach (var curve in loop) text.Append('|').Append(CurveKey(curve));
            foreach (var line in face.ProfileLines.Select(c => Segment(c.GetEndPoint(0), c.GetEndPoint(1))).OrderBy(s => s, StringComparer.Ordinal))
                text.Append('|').Append(line);
        }
        using var sha = SHA256.Create();
        return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text.ToString()))).Replace("-", "");
    }
}
