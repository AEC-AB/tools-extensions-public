namespace CreateCeilingProfiles.Models;

/// <summary>Detached geometry, safe to use after the export views are rolled back.</summary>
public sealed class HatchAnalyze
{
    public List<PatternFace> Faces { get; } = new();
    public string? Error { get; set; }
}

public sealed class PatternFace
{
    public string Reference { get; set; } = string.Empty;
    public XYZ Origin { get; set; } = XYZ.Zero;
    public XYZ Normal { get; set; } = XYZ.BasisZ;
    public List<CurveLoop> Boundaries { get; set; } = new();
    public List<Curve> ProfileLines { get; set; } = new();
    public ElementId MaterialId { get; set; } = ElementId.InvalidElementId;
    public double Thickness { get; set; }
}
