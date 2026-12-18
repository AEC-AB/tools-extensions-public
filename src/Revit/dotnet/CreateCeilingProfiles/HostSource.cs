using Autodesk.Revit.DB.ExtensibleStorage;
using Autodesk.Revit.UI.Selection;

namespace CreateCeilingProfiles;

/// <summary>Identity includes the link instance, never just the linked element ID.</summary>
internal sealed class HostSource(Element host, RevitLinkInstance? link = null, string? ifcFile = null, string? ifcGuid = null)
{
    internal Element Host { get; } = host;
    internal RevitLinkInstance? Link { get; } = link;
    internal string? IfcFile { get; } = ifcFile;
    internal string? IfcGuid { get; } = ifcGuid;
    internal ElementId ProfileCategory => IfcFile == null ? Host.Category.Id : SurfaceGraphics.PlateCategory;
    internal Transform Placement => Link?.GetTotalTransform() ?? Transform.Identity;

    internal CreateCeilingProfiles.Models.HatchAnalyze PlateData(CreateCeilingProfiles.Models.HatchAnalyze world)
    {
        if (Link == null) return world;
        var inverse = Placement.Inverse;
        var local = new CreateCeilingProfiles.Models.HatchAnalyze { Error = world.Error };
        foreach (var face in world.Faces)
            local.Faces.Add(new CreateCeilingProfiles.Models.PatternFace
            {
                Reference = face.Reference, Origin = inverse.OfPoint(face.Origin), Normal = inverse.OfVector(face.Normal),
                Thickness = face.Thickness, MaterialId = face.MaterialId,
                Boundaries = face.Boundaries.Select(l => CurveLoop.CreateViaTransform(l, inverse)).ToList(),
                ProfileLines = face.ProfileLines.Select(c => c.CreateTransformed(inverse)).ToList()
            });
        return local;
    }

    internal ElementId OwnerId => IfcFile != null ? ElementId.InvalidElementId : Link?.Id ?? Host.Id;
    internal string Key => IfcFile != null ? "IFC|" + IfcFile + "|" + IfcGuid : Link == null ? Host.Id.ToString() : Link.UniqueId + "|" + Host.UniqueId;
    private static readonly Guid SchemaId = new("f628ee24-730f-47b2-84f1-a10e49cf4054");
    private static readonly Guid IfcSchemaId = new("35b44bd6-f9e9-4ab9-a755-9472790ae648");

    internal void Store(Element output)
    {
        if (IfcFile != null)
        {
            var ifcSchema = Schema.Lookup(IfcSchemaId);
            if (ifcSchema == null)
            {
                using var builder = new SchemaBuilder(IfcSchemaId);
                builder.SetSchemaName("SurfaceProfileIfcSource"); builder.SetVendorId("COWI");
                builder.AddSimpleField("File", typeof(string)); builder.AddSimpleField("GlobalId", typeof(string));
                ifcSchema = builder.Finish();
            }
            var data = new Entity(ifcSchema);
            data.Set("File", IfcFile); data.Set("GlobalId", IfcGuid!); output.SetEntity(data);
            return;
        }
        if (Link == null) return;
        var schema = Schema.Lookup(SchemaId);
        if (schema == null)
        {
            using var builder = new SchemaBuilder(SchemaId);
            builder.SetSchemaName("SurfaceProfileLinkedSource"); builder.SetVendorId("COWI");
            builder.AddSimpleField("Link", typeof(string)); builder.AddSimpleField("Host", typeof(string));
            schema = builder.Finish();
        }
        var entity = new Entity(schema);
        entity.Set("Link", Link.UniqueId); entity.Set("Host", Host.UniqueId); output.SetEntity(entity);
    }

    internal static string KeyOf(Element output, ElementId localHost)
    {
        var ifc = IfcIdentity(output);
        if (ifc != null) return "IFC|" + ifc.Value.File + "|" + ifc.Value.GlobalId;
        var schema = Schema.Lookup(SchemaId);
        var entity = schema == null ? null : output.GetEntity(schema);
        return entity?.IsValid() == true ? entity.Get<string>("Link") + "|" + entity.Get<string>("Host") : localHost.ToString();
    }

    internal static bool IsMissing(Element output, ElementId localHost)
    {
        // Only a successfully read IFC can prove that one of its sources was deleted.
        if (IfcIdentity(output) != null) return false;
        var doc = output.Document;
        var schema = Schema.Lookup(SchemaId);
        var entity = schema == null ? null : output.GetEntity(schema);
        if (entity?.IsValid() != true) return doc.GetElement(localHost) == null;
        if (doc.GetElement(entity.Get<string>("Link")) is not RevitLinkInstance link) return true;
        // An unloaded link is unknown, not deleted: preserve its generated output.
        var linkedDoc = link.GetLinkDocument();
        return linkedDoc != null && linkedDoc.GetElement(entity.Get<string>("Host")) == null;
    }

    internal static (string File, string GlobalId)? IfcIdentity(Element output)
    {
        var schema = Schema.Lookup(IfcSchemaId);
        var entity = schema == null ? null : output.GetEntity(schema);
        return entity?.IsValid() == true ? (entity.Get<string>("File"), entity.Get<string>("GlobalId")) : null;
    }

    internal static List<HostSource> Select(UIDocument ui, CreateCeilingProfilesArgs args)
    {
        var doc = ui.Document;
        var result = new List<HostSource>();
        if (args.Mode == SelectMode.ByFilter)
        {
            if (args.Filter == null || args.Filter.Count == 0) throw new InvalidOperationException("Configure a ceiling/floor filter first.");
            var links = new FilteredElementCollector(doc).OfClass(typeof(RevitLinkInstance)).Cast<RevitLinkInstance>().ToList();
            foreach (var pair in args.Filter)
                foreach (var host in pair.Value.WhereElementIsNotElementType().OfType<HostObject>().Where(h => h is Ceiling || h is Floor))
                {
                    if (pair.Key.Equals(doc)) result.Add(new HostSource(host));
                    else foreach (var link in links.Where(l => l.GetLinkDocument()?.Equals(pair.Key) == true)) result.Add(new HostSource(host, link));
                }
        }
        else if (args.Mode == SelectMode.SelectLinkedElements)
        {
            foreach (var reference in ui.Selection.PickObjects(ObjectType.LinkedElement, new LinkedHostFilter(doc), "Select linked ceilings or floors"))
            {
                var link = (RevitLinkInstance)doc.GetElement(reference.ElementId);
                if (link.GetLinkDocument()?.GetElement(reference.LinkedElementId) is HostObject host) result.Add(new HostSource(host, link));
            }
        }
        else
        {
            var ids = args.Mode switch
            {
                SelectMode.SelectElements => ui.Selection.PickObjects(ObjectType.Element, new HostObjectSelectionFilter()).Select(r => r.ElementId),
                SelectMode.Preselected => ui.Selection.GetElementIds(),
                _ => throw new InvalidOperationException("Unsupported selection mode.")
            };
            result.AddRange(ids.Select(doc.GetElement).OfType<HostObject>().Where(h => h is Ceiling || h is Floor).Select(h => new HostSource(h)));
        }
        return result.GroupBy(s => s.Key).Select(g => g.First()).ToList();
    }

    private sealed class LinkedHostFilter(Document doc) : ISelectionFilter
    {
        public bool AllowElement(Element element) => element is RevitLinkInstance;
        public bool AllowReference(Reference reference, XYZ point) =>
            (doc.GetElement(reference.ElementId) as RevitLinkInstance)?.GetLinkDocument()?.GetElement(reference.LinkedElementId) is Ceiling or Floor;
    }
}
