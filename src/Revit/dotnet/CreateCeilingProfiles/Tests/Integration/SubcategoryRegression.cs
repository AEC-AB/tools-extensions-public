using CreateCeilingProfiles;
using NetTopologySuite.Geometries;

namespace CeilingProfilesIntegrationTests;

public sealed partial class RegressionCommand
{
    private static void RunSubcategoryTest(IRevitExtensionContext context, List<HostObject> hosts, CreateCeilingProfilesArgs options,
        Action<string, Action> test, Action<string, Action> change, Func<IEnumerable<HostObject>, string> run,
        CancellationToken token, List<string> log)
    {
        test("subcategories: ceiling plates, independent visibility, fallback solids and stable IDs", () =>
        {
            var doc = context.UIApplication.ActiveUIDocument.Document;
            var oldFamily = options.UseFamily; var oldPlates = options.Plates.CreatePlateGeometry;
            try
            {
                options.UseFamily = false; options.Plates.CreatePlateGeometry = true;
                var old = ShapePlates(doc);
                if (old.Count > 0) change("Isolate category fixtures", () => doc.Delete(old.Select(p => p.Id).ToList()));
                var targets = hosts.Concat(CreateFloors(doc, hosts, change)).ToList();
                run(targets);
                var profiles = targets.Select(h => Shape(doc, h.Id)).ToList();
                var plates = ShapePlates(doc);
                Check(plates.Count > 1000 && plates.All(p => p.Category.Id == SurfaceGraphics.PlateCategory), "Plates must be in Ceilings");
                Check(PlateTypes(doc).All(t => t.Category.Id == SurfaceGraphics.PlateCategory), "Plate types must be in Ceilings");
                var ids = profiles.Concat(plates).ToDictionary(p => p.Id, p => p.UniqueId);
                var types = plates.Select(p => p.GetTypeId()).ToHashSet();
                var repeated = run(targets);
                Check(repeated.Contains("| Geometry unchanged | 16 |") && repeated.Contains("| DirectShape plates updated | 0 |"), "Repeat did not settle to no-op");
                Check(ids.All(p => doc.GetElement(p.Key)?.UniqueId == p.Value), "Subcategory rerun replaced IDs");
                Check(types.SetEquals(ShapePlates(doc).Select(p => p.GetTypeId())), "Repeat changed shared types");
                var plateStyle = SurfaceGraphics.Find(doc, SurfaceGraphics.PlateCategory, SurfaceGraphics.Plates);
                View3D view = null!;
                var probeIds = new List<ElementId>();
                change("Prepare subcategory export view and short-edge probes", () =>
                {
                    var factory = new GeometryFactory();
                    var outline = factory.CreatePolygon(new[] { new Coordinate(0,0), new Coordinate(2,0), new Coordinate(2,3),
                        new Coordinate(0,3), new Coordinate(0,0) });
                    var region = new PlateRegion { Footprint = outline, Normal = -XYZ.BasisZ, XAxis = XYZ.BasisX };
                    var definition = PlateShape.Create(region, 0.1);
                    foreach (var scale in new[] { true, false })
                    {
                        var shape = DirectShape.CreateElement(doc, SurfaceGraphics.PlateCategory);
                        // Raise the supplied tolerance to exercise both fallbacks with a valid regular solid.
                        shape.SetShape(definition.Geometry(4, allowScale: scale, graphicsStyleId: plateStyle));
                        probeIds.Add(shape.Id);
                    }
                    var type = new FilteredElementCollector(doc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>().First(t => t.ViewFamily == ViewFamily.ThreeDimensional);
                    view = View3D.CreateIsometric(doc, type.Id);
                    view.IsolateElementsTemporary(ids.Keys.Concat(probeIds).Append(hosts[0].Id).ToList());
                    view.ConvertTemporaryHideIsolateToPermanent();
                });
                var all = ids.Keys.Concat(probeIds).Append(hosts[0].Id).ToList();
                Dictionary<ElementId, int> Export()
                {
                    token.ThrowIfCancellationRequested();
                    var counter = new SubcategoryCounter(all);
                    using var exporter = new CustomExporter(doc, counter); exporter.Export(view);
                    return counter.Counts;
                }
                var visible = Export();
                Check(all.All(id => visible[id] > 0), "Expected every output and source control to render");
                change("Hide Profiles in Ceilings and Floors", () =>
                {
                    foreach (var category in targets.Select(h => h.Category.Id).Distinct())
                    {
                        var style = (GraphicsStyle)doc.GetElement(SurfaceGraphics.Find(doc, category, SurfaceGraphics.Profiles));
                        view.SetCategoryHidden(style.GraphicsStyleCategory.Id, true);
                    }
                });
                var hiddenProfiles = Export();
                Check(profiles.All(p => hiddenProfiles[p.Id] == 0), "Profiles subcategory did not hide all profile geometry: " + string.Join("; ", profiles.Where(p => hiddenProfiles[p.Id] > 0).Select(p => p.Id + "=" + hiddenProfiles[p.Id] + "/" + visible[p.Id] + " styles=" + string.Join(",", p.get_Geometry(new Options()).OfType<Solid>().GroupBy(s => s.GraphicsStyleId).Select(g => g.Key + ":" + g.Count())))));
                Check(plates.All(p => hiddenProfiles[p.Id] > 0) && hiddenProfiles[hosts[0].Id] > 0, "Hiding Profiles affected plates or source ceiling");
                change("Hide Plates", () => view.SetCategoryHidden(((GraphicsStyle)doc.GetElement(plateStyle)).GraphicsStyleCategory.Id, true));
                var hiddenBoth = Export();
                Check(plates.All(p => hiddenBoth[p.Id] == 0) && probeIds.All(id => hiddenBoth[id] == 0), "Plates subcategory did not hide normal/scaled/tessellated geometry");
                Check(hiddenBoth[hosts[0].Id] > 0, "Subcategory visibility hid native source ceilings");
                log.Add($"Verified independent Profiles/Plates visibility on {profiles.Count} profiles and {plates.Count} ceiling-category plates, short-edge fallbacks, shared types and stable IDs.");
            }
            finally { options.UseFamily = oldFamily; options.Plates.CreatePlateGeometry = oldPlates; }
        });
    }

    private sealed class SubcategoryCounter(IEnumerable<ElementId> ids) : IExportContext
    {
        internal Dictionary<ElementId, int> Counts { get; } = ids.Distinct().ToDictionary(id => id, _ => 0);
        private ElementId current = ElementId.InvalidElementId;
        public bool Start() => true;
        public void Finish() { }
        public bool IsCanceled() => false;
        public RenderNodeAction OnViewBegin(ViewNode node) => RenderNodeAction.Proceed;
        public void OnViewEnd(ElementId id) { }
        public RenderNodeAction OnElementBegin(ElementId id) { current = id; return Counts.ContainsKey(id) ? RenderNodeAction.Proceed : RenderNodeAction.Skip; }
        public void OnElementEnd(ElementId id) { }
        public RenderNodeAction OnInstanceBegin(InstanceNode node) => RenderNodeAction.Proceed;
        public void OnInstanceEnd(InstanceNode node) { }
        public RenderNodeAction OnLinkBegin(LinkNode node) => RenderNodeAction.Skip;
        public void OnLinkEnd(LinkNode node) { }
        public RenderNodeAction OnFaceBegin(FaceNode node) => RenderNodeAction.Proceed;
        public void OnFaceEnd(FaceNode node) { }
        public void OnRPC(RPCNode node) { }
        public void OnLight(LightNode node) { }
        public void OnMaterial(MaterialNode node) { }
        public void OnPolymesh(PolymeshTopology node) { if (Counts.ContainsKey(current)) Counts[current]++; }
    }
}
