namespace CreateCeilingProfiles;

internal sealed class PatternExportContext(Document document, IList<ElementId> hostIds, CancellationToken token, RevitLinkInstance? link = null) : IExportContext2D
{
    internal Dictionary<ElementId, List<Tuple<XYZ, XYZ>>> Segments { get; } = hostIds.ToDictionary(id => id, _ => new List<Tuple<XYZ, XYZ>>());
    private ElementId current = ElementId.InvalidElementId;
    public bool Start() => true;
    public void Finish() { }
    public bool IsCanceled() => token.IsCancellationRequested;
    public RenderNodeAction OnElementBegin2D(ElementNode node)
    {
        if (link != null && node.Document.Equals(link.Document) && node.ElementId == link.Id) return RenderNodeAction.Proceed;
        current = node.Document.Equals(document) ? node.ElementId : ElementId.InvalidElementId;
        return Segments.ContainsKey(current) ? RenderNodeAction.Proceed : RenderNodeAction.Skip;
    }
    public void OnElementEnd2D(ElementNode node) { current = ElementId.InvalidElementId; }
    public RenderNodeAction OnFaceEdge2D(FaceEdgeNode node) => RenderNodeAction.Skip;
    public RenderNodeAction OnFaceSilhouette2D(FaceSilhouetteNode node) => RenderNodeAction.Skip;
    public RenderNodeAction OnCurve(CurveNode node) => RenderNodeAction.Proceed;
    public RenderNodeAction OnPolyline(PolylineNode node) => RenderNodeAction.Proceed;
    public void OnLineSegment(LineSegment segment) => Add(segment.StartPoint, segment.EndPoint);
    public void OnPolylineSegments(PolylineSegments segments)
    {
        var points = segments.GetVertices();
        for (var i = 1; i < points.Count; i++) Add(points[i - 1], points[i]);
    }
    private void Add(XYZ a, XYZ b)
    {
        token.ThrowIfCancellationRequested();
        if (!Segments.TryGetValue(current, out var output)) return;
        if (output.Count >= 100000) throw new InvalidOperationException("The surface pattern exceeds 100,000 segments; use a coarser pattern.");
        output.Add(Tuple.Create(a, b));
    }
    public void OnText(TextNode node) { }
    public RenderNodeAction OnViewBegin(ViewNode node) => RenderNodeAction.Proceed;
    public void OnViewEnd(ElementId id) { }
    public RenderNodeAction OnElementBegin(ElementId id) { current = id; return Segments.ContainsKey(id) || id == link?.Id ? RenderNodeAction.Proceed : RenderNodeAction.Skip; }
    public void OnElementEnd(ElementId id) { }
    public RenderNodeAction OnInstanceBegin(InstanceNode node) => RenderNodeAction.Proceed;
    public void OnInstanceEnd(InstanceNode node) { }
    public RenderNodeAction OnLinkBegin(LinkNode node) => link == null ? RenderNodeAction.Skip : RenderNodeAction.Proceed;
    public void OnLinkEnd(LinkNode node) { }
    public RenderNodeAction OnFaceBegin(FaceNode node) => RenderNodeAction.Proceed;
    public void OnFaceEnd(FaceNode node) { }
    public void OnRPC(RPCNode node) { }
    public void OnLight(LightNode node) { }
    public void OnMaterial(MaterialNode node) { }
    public void OnPolymesh(PolymeshTopology node) { }
}
