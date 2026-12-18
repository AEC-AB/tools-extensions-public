using CreateCeilingProfiles;

namespace CeilingProfilesIntegrationTests;

public sealed partial class RegressionCommand
{
    private static IExtensionResult RunParameterCopyTests(IRevitExtensionContext context, CancellationToken token)
    {
        var ui = context.UIApplication.ActiveUIDocument; var doc = ui.Document;
        var selection = ui.Selection.GetElementIds();
        using var group = new TransactionGroup(doc, "Parameter copy regression"); group.Start();
        try
        {
            Ceiling ceiling;
            using (var t = new Transaction(doc, "Create parameter ceiling fixture"))
            {
                t.Start();
                var level = new FilteredElementCollector(doc).OfClass(typeof(Level)).Cast<Level>().First();
                var original = new FilteredElementCollector(doc).OfClass(typeof(CeilingType)).Cast<CeilingType>().First(c => c.GetCompoundStructure() != null);
                var type = (CeilingType)original.Duplicate("Parameter regression ceiling");
                var material = (Material)doc.GetElement(Material.Create(doc, "Parameter regression grid"));
                using var pattern = new FillPattern("Parameter regression grid", FillPatternTarget.Model, FillPatternHostOrientation.ToHost, 0, 2, 2);
                material.SurfaceForegroundPatternId = FillPatternElement.Create(doc, pattern).Id;
                var structure = type.GetCompoundStructure();
                for (var i = 0; i < structure.LayerCount; i++) structure.SetMaterialId(i, material.Id);
                type.SetCompoundStructure(structure);
                ceiling = Ceiling.Create(doc, new[] { Rectangle(1000, 1000, 1012, 1012) }, type.Id, level.Id);
                ceiling.get_Parameter(BuiltInParameter.CEILING_HEIGHTABOVELEVEL_PARAM).Set(10);
                ceiling.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS).Set("COPY-A");
                t.Commit();
            }
            var options = new CreateCeilingProfilesArgs { Mode = SelectMode.Preselected,
                ParametersToCopy = new() { ((int)BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS).ToString() },
                Plates = new() { CreatePlateGeometry = true } };
            var command = new CreateCeilingProfilesCommand();
            string Run()
            {
                ui.Selection.SetElementIds(new[] { ceiling.Id });
                var result = command.Run(context, options, token);
                Check(result.Result == ExecutionResult.Succeeded, result.AsText()!);
                return result.AsText()!;
            }
            List<DirectShape> Outputs() => new FilteredElementCollector(doc).OfClass(typeof(DirectShape)).Cast<DirectShape>()
                .Where(s => s.ApplicationDataId == ceiling.Id.ToString()).ToList();
            Run(); var output = Outputs();
            Check(output.Any(s => s.ApplicationId == "COWI.SurfacePlate"), "Fixture produced no plates");
            void Values(string expected) => Check(output.All(s => s.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS).AsString() == expected),
                "Ceiling comments were not copied to every profile and plate: " + expected);
            Values("COPY-A");
            var ids = output.Select(s => s.UniqueId).ToHashSet();
            var volumes = output.ToDictionary(s => s.UniqueId, s => s.ApplicationId == "COWI.SurfacePlate" ? PlateVolume(s) : Volume(s));
            foreach (var value in new[] { "COPY-B", "" })
            {
                using (var t = new Transaction(doc, "Change ceiling comments"))
                { t.Start(); ceiling.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS).Set(value); t.Commit(); }
                var changed = Run(); Values(value);
                Check(changed.Contains("| Geometry unchanged | 1 |") && changed.Contains("| Parameters updated | 1 |"), "Parameter-only edit rebuilt profile or was missed");
                Check(ids.SetEquals(Outputs().Select(s => s.UniqueId)), "Parameter update replaced IDs");
                Check(output.All(s => Math.Abs(volumes[s.UniqueId] - (s.ApplicationId == "COWI.SurfacePlate" ? PlateVolume(s) : Volume(s))) < 1e-8), "Parameter update altered geometry");
                var modifications = new HashSet<ElementId>();
                EventHandler<Autodesk.Revit.DB.Events.DocumentChangedEventArgs> handler = (_, e) =>
                { if (e.GetDocument().Equals(doc)) modifications.UnionWith(e.GetModifiedElementIds()); };
                context.UIApplication.Application.DocumentChanged += handler;
                string repeated;
                try { repeated = Run(); } finally { context.UIApplication.Application.DocumentChanged -= handler; }
                Check(repeated.Contains("| Parameters updated | 0 |") && repeated.Contains("| DirectShape plates updated | 0 |"), "Unchanged values reported updates");
                Check(!output.Any(s => modifications.Contains(s.Id)), "Unchanged rerun modified generated elements");
            }
            var plate = output.First(s => s.ApplicationId == "COWI.SurfacePlate");
            using (var t = new Transaction(doc, "Change one plate comment"))
            { t.Start(); plate.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS).Set("MANUAL-EDIT"); t.Commit(); }
            options.ParametersToCopy.Clear();
            Run();
            Check(plate.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS).AsString() == "MANUAL-EDIT", "Unconfigured parameter was overwritten");
            options.ParametersToCopy.Add(((int)BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS).ToString());
            var repair = Run(); Values("");
            Check(repair.Contains("| Parameters updated | 0 |") && repair.Contains("| DirectShape plates updated | 1 |"), "Single-plate parameter repair was not committed independently");
            var originalCeiling = ceiling;
            Ceiling other;
            using (var t = new Transaction(doc, "Two ceiling type values"))
            {
                t.Start();
                var firstType = (CeilingType)doc.GetElement(ceiling.GetTypeId());
                firstType.get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_COMMENTS).Set("TYPE-A");
                var secondType = (CeilingType)firstType.Duplicate("Second parameter regression ceiling");
                secondType.get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_COMMENTS).Set("TYPE-B");
                other = Ceiling.Create(doc, new[] { Rectangle(1020, 1000, 1032, 1012) }, secondType.Id, ceiling.LevelId);
                other.get_Parameter(BuiltInParameter.CEILING_HEIGHTABOVELEVEL_PARAM).Set(10);
                t.Commit();
            }
            // Use the visible parameter name, then its built-in identifier.
            options.ParametersToCopy = new() { doc.GetElement(ceiling.GetTypeId()).get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_COMMENTS).Definition.Name };
            Run();
            void TypeValues(IEnumerable<DirectShape> shapes, string expected) => Check(shapes.All(s =>
                (doc.GetElement(s.GetTypeId()).get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_COMMENTS)?.AsString() ?? "") == expected), "Type parameter copy failed: " + expected);
            TypeValues(output, "TYPE-A");
            ceiling = other; Run(); var secondOutputs = Outputs(); TypeValues(secondOutputs, "TYPE-B"); TypeValues(output, "TYPE-A");
            ceiling = originalCeiling;
            options.ParametersToCopy = new() { ((int)BuiltInParameter.ALL_MODEL_TYPE_COMMENTS).ToString() };
            using (var t = new Transaction(doc, "Edit ceiling type value"))
            { t.Start(); doc.GetElement(ceiling.GetTypeId()).get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_COMMENTS).Set("TYPE-C"); t.Commit(); }
            Run(); TypeValues(output, "TYPE-C"); TypeValues(secondOutputs, "TYPE-B");
            Check(ids.SetEquals(Outputs().Select(s => s.UniqueId)), "Type parameter update replaced output IDs");
            Check(output.All(s => Math.Abs(volumes[s.UniqueId] - (s.ApplicationId == "COWI.SurfacePlate" ? PlateVolume(s) : Volume(s))) < 1e-8), "Type parameter update changed geometry");
            var typesBefore = new FilteredElementCollector(doc).OfClass(typeof(DirectShapeType)).Select(t => t.UniqueId).ToHashSet();
            var typeModifications = new HashSet<ElementId>();
            EventHandler<Autodesk.Revit.DB.Events.DocumentChangedEventArgs> typeHandler = (_, e) =>
            { if (e.GetDocument().Equals(doc)) { typeModifications.UnionWith(e.GetModifiedElementIds()); typeModifications.UnionWith(e.GetAddedElementIds()); } };
            context.UIApplication.Application.DocumentChanged += typeHandler;
            string noTypeChanges;
            try { noTypeChanges = Run(); } finally { context.UIApplication.Application.DocumentChanged -= typeHandler; }
            Check(noTypeChanges.Contains("| Parameters updated | 0 |") && noTypeChanges.Contains("| DirectShape plates updated | 0 |"), "Type parameters did not settle to no-op");
            Check(typesBefore.SetEquals(new FilteredElementCollector(doc).OfClass(typeof(DirectShapeType)).Select(t => t.UniqueId)), "No-op recreated types");
            Check(!typeModifications.Any(id => doc.GetElement(id) is DirectShape || doc.GetElement(id) is DirectShapeType), "No-op modified output or types");
            using (var t = new Transaction(doc, "Equal ceiling type values"))
            { t.Start(); doc.GetElement(other.GetTypeId()).get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_COMMENTS).Set("TYPE-C"); t.Commit(); }
            ceiling = other; Run(); TypeValues(secondOutputs, "TYPE-C");
            Check(secondOutputs.All(s => output.Any(o => o.GetTypeId() == s.GetTypeId())), "Equal geometry and type values failed to share output types");
            ceiling = originalCeiling;
            using (var t = new Transaction(doc, "Clear ceiling type value"))
            { t.Start(); doc.GetElement(ceiling.GetTypeId()).get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_COMMENTS).Set(""); t.Commit(); }
            Run(); TypeValues(output, ""); TypeValues(secondOutputs, "TYPE-C");
            ceiling = other; options.ParametersToCopy.Clear();
            var disabledTypeCopy = Run(); TypeValues(secondOutputs, "TYPE-C");
            Check(disabledTypeCopy.Contains("| DirectShape plates updated | 0 |"), "Removing the copy selection changed plate types");
            var collected = new CreateCeilingProfilesArgs.ParametersToCopyAutoFillCollector().Get(context.UIApplication, options);
            Check(collected.ContainsKey(((int)BuiltInParameter.ALL_MODEL_TYPE_COMMENTS).ToString()), "Type parameter absent from collector");
            return Result.Text.Succeeded($"PASS instance values created/changed/cleared on 1 profile and {output.Count - 1} plates. PASS type parameters by name and ID, two ceiling types with different values, no cross-host overwrite, stable output IDs/geometry, type collector, and zero output/type changes on identical reruns. All model changes rolled back.");
        }
        catch (Exception ex) { return Result.Text.Failed(ex.ToString()); }
        finally { group.RollBack(); ui.Selection.SetElementIds(selection); }
    }
}
