using System.IO;
using CreateCeilingProfiles;

namespace CeilingProfilesIntegrationTests;

public sealed partial class RegressionCommand
{
    private static IExtensionResult ExportIfcDwgFixture(IRevitExtensionContext context, Args args, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(args.IfcDwgFolder)) return Result.Text.Failed("Set IfcDwgFolder to a fixture export directory.");
        Directory.CreateDirectory(args.IfcDwgFolder);
        var doc = context.UIApplication.ActiveUIDocument.Document;
        using var group = new TransactionGroup(doc, "Temporary IFC/DWG fixtures"); group.Start();
        try
        {
            var ceilings = new FilteredElementCollector(doc).OfClass(typeof(Ceiling)).Cast<Ceiling>().ToList();
            var plans = new List<ViewPlan>(); View3D view;
            using (var t = new Transaction(doc, "Prepare ceiling export"))
            {
                t.Start();
                // Generated profile/plate outlines must not become the source grid.
                doc.Delete(new FilteredElementCollector(doc).OfClass(typeof(DirectShape)).Select(e => e.Id).ToList());
                var original = doc.GetElement(new ElementId(296934));
                var copy = (Ceiling)doc.GetElement(ElementTransformUtils.CopyElement(doc, original.Id, new XYZ(0, 0, 4000 / 304.8)).Single());
                copy.get_Parameter(BuiltInParameter.LEVEL_PARAM).Set(new ElementId(3176));
                copy.get_Parameter(BuiltInParameter.CEILING_HEIGHTABOVELEVEL_PARAM).Set(original.get_Parameter(BuiltInParameter.CEILING_HEIGHTABOVELEVEL_PARAM).AsDouble());
                ceilings.Add(copy); doc.Regenerate();
                var types = new FilteredElementCollector(doc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>().ToList();
                view = View3D.CreateIsometric(doc, types.First(t => t.ViewFamily == ViewFamily.ThreeDimensional).Id);
                view.IsolateElementsTemporary(ceilings.Select(c => c.Id).ToList()); view.ConvertTemporaryHideIsolateToPermanent();
                foreach (var batch in ceilings.GroupBy(c => c.LevelId))
                {
                    var plan = ViewPlan.Create(doc, types.First(t => t.ViewFamily == ViewFamily.CeilingPlan).Id, batch.Key);
                    plan.Name = "IFC-DWG-" + doc.GetElement(batch.Key).Name;
                    plan.Scale = 1; plan.DetailLevel = ViewDetailLevel.Fine; plan.CropBoxActive = false;
                    var top = batch.Max(c => c.get_BoundingBox(null).Max.Z) - plan.GenLevel.Elevation + 3;
                    using var range = plan.GetViewRange();
                    foreach (var plane in new[] { PlanViewPlane.TopClipPlane, PlanViewPlane.CutPlane, PlanViewPlane.BottomClipPlane, PlanViewPlane.ViewDepthPlane }) range.SetLevelId(plane, batch.Key);
                    range.SetOffset(PlanViewPlane.BottomClipPlane, 0); range.SetOffset(PlanViewPlane.CutPlane, 0.1);
                    range.SetOffset(PlanViewPlane.TopClipPlane, top); range.SetOffset(PlanViewPlane.ViewDepthPlane, top);
                    plan.SetViewRange(range);
                    plan.IsolateElementsTemporary(batch.Select(c => c.Id).ToList()); plan.ConvertTemporaryHideIsolateToPermanent();
                    plans.Add(plan);
                }
                Check(t.Commit() == TransactionStatus.Committed, "Could not prepare export views");
            }
            var nativePatterns = new HatchAnalyzer().Analyze(doc, ceilings.Cast<HostObject>().ToList(), token);
            var patternSummary = string.Join("; ", ceilings.Select(c => c.Id + "=" + nativePatterns[c.Id].Faces.Sum(f => f.ProfileLines.Count) + ":" + nativePatterns[c.Id].Error));
            using (var t = new Transaction(doc, "Export IFC ceilings"))
            {
                t.Start();
                using var options = new IFCExportOptions { FilterViewId = view.Id, FileVersion = IFCVersion.IFC2x3CV2 };
                options.AddOption("ExportInternalRevitPropertySets", "true"); options.AddOption("StoreIFCGUID", "true");
                Check(doc.Export(args.IfcDwgFolder, "Ceilings", options), "IFC export failed"); t.RollBack();
            }
            foreach (var plan in plans)
            {
                token.ThrowIfCancellationRequested();
                using var options = new DWGExportOptions { TargetUnit = ExportUnit.Millimeter, SharedCoords = false, MergedViews = true };
                Check(doc.Export(args.IfcDwgFolder, plan.GenLevel.Name + "_native", new List<ElementId> { plan.Id }, options), "DWG export failed");
                ViewDrafting gridView;
                using (var transaction = new Transaction(doc, "Export explicit grid linework"))
                {
                    transaction.Start();
                    var type = new FilteredElementCollector(doc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>().First(t => t.ViewFamily == ViewFamily.Drafting);
                    gridView = ViewDrafting.Create(doc, type.Id); gridView.Scale = 1;
                    foreach (var ceiling in ceilings.Where(c => c.LevelId == plan.GenLevel.Id))
                        foreach (var line in nativePatterns[ceiling.Id].Faces.SelectMany(f => f.ProfileLines))
                        {
                            var a = line.GetEndPoint(0); var b = line.GetEndPoint(1);
                            doc.Create.NewDetailCurve(gridView, Line.CreateBound(new XYZ(a.X, a.Y, 0), new XYZ(b.X, b.Y, 0)));
                        }
                    Check(transaction.Commit() == TransactionStatus.Committed, "Could not create grid-only export");
                }
                Check(doc.Export(args.IfcDwgFolder, plan.GenLevel.Name, new List<ElementId> { gridView.Id }, options), "Grid-only DWG export failed");
            }
            return Result.Text.Succeeded($"Exported {ceilings.Count} ceilings to IFC and {plans.Count} per-level DWGs in {args.IfcDwgFolder}. All model changes rolled back. Native grid segments: {patternSummary}");
        }
        finally { group.RollBack(); }
    }
}
