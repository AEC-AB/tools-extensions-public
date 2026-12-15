using RevisionUpdater.Storage;

namespace RevisionUpdater.Updates;

public class RevisionUpdaterUpdateCreator(RevisionUpdaterUpdatesManager updatesManager)
{
    private readonly RevisionUpdaterUpdatesManager _updatesManager = updatesManager;
    public RevisionUpdaterUpdate CreateUpdate(Element element, RevisionUpdaterUpdateArgs args)
    {
        var location = GetLocation(element);
        var parameters = GetParameters(element, args);

        var comments = args.Comments;

        var update = new RevisionUpdaterUpdate
        {
            User = Environment.UserName,
            Date = DateTime.Now,
            Status = args.Status,
            Comments = comments,
            IsRequired = args.IsRequired,
            Parameters = parameters,
            Location = location
        };

        _updatesManager.AddUpdate(element, update);
        return update;
    }

    public StoredLocation GetLocation(Element element)
    {
        var volume = CalculateVolume(element);

        return element.Location switch
        {
            LocationPoint locationPoint => new StoredLocation(locationPoint.Point.X, locationPoint.Point.Y, locationPoint.Point.Z, volume, locationPoint.Rotation),
            LocationCurve locationCurve => CalculateLocation(locationCurve, volume),
            // Elements such as insulation or lining have no point or curve location.
            _ => CalculateLocationFromBoundingBox(element, volume)
        };
    }

    private static StoredLocation CalculateLocationFromBoundingBox(Element element, double volume)
    {
        using var boundingBox = element.get_BoundingBox(null);

        if (boundingBox is null)
            return new StoredLocation(0, 0, 0, volume, 0);

        var center = (boundingBox.Min + boundingBox.Max) / 2;
        return new StoredLocation(center.X, center.Y, center.Z, volume, 0);
    }

    public StoredParameters GetParameters(Element element, RevisionUpdaterUpdateArgs args)
    {
        var storedParameters = new StoredParameters();

        foreach (var parameterDefinition in args.ParameterDefinitions)
        {
            using var parameter = element.get_Parameter(parameterDefinition);

            if (parameter is null)
                continue;

            var value = parameter?.ToValueString();

            if (value is null)
                continue;

            storedParameters.AddParameter(parameterDefinition.Name, value);
        }

        return storedParameters;
    }

    private double CalculateVolume(Element element)
    {
        if (ElementIsMCVoid(element))
            return CalculateVolumeBasedOnParameters(element);

        using var boundingBox = element.get_BoundingBox(null);

        if (boundingBox is null)
            return 0;

        var width = boundingBox.Max.X - boundingBox.Min.X;
        var length = boundingBox.Max.Y - boundingBox.Min.Y;
        var height = boundingBox.Max.Z - boundingBox.Min.Z;
        return width * length * height;
    }

    private double CalculateVolumeBasedOnParameters(Element element)
    {
        var diameterGuid = Guid.Parse("72bf19fb-23b0-4984-84a9-10223489aeda");
        var heightGuid = Guid.Parse("f1a59a56-9530-48a2-85ac-8ac2a7a4837a");
        var lengthGuid = Guid.Parse("521ea72f-ef4c-4b7a-a6ba-9af0f37455ee");
        var widthGuid = Guid.Parse("d6f7a489-4b1d-4d79-b432-efb84d24cfd6");

        using var diameterParameter = element.get_Parameter(diameterGuid);
        using var heightParameter = element.get_Parameter(heightGuid);
        using var lengthParameter = element.get_Parameter(lengthGuid);
        using var widthParameter = element.get_Parameter(widthGuid);

        var diameter = diameterParameter?.AsDouble() ?? 0;

        if (diameter > 0)
            return Math.PI * Math.Pow(diameter / 2, 2) * (lengthParameter?.AsDouble() ?? 0);

        var length = lengthParameter?.AsDouble() ?? 0;
        var width = widthParameter?.AsDouble() ?? 0;
        var height = heightParameter?.AsDouble() ?? 0;

        return length * width * height;
    }

    private bool ElementIsMCVoid(Element element)
    {
        using var familyParameter = element.get_Parameter(BuiltInParameter.ELEM_FAMILY_PARAM);
        if (familyParameter is null)
            return false;

        var familyName = familyParameter.AsValueString();

        if (familyName is null)
            return false;

        if (familyName.StartsWith("MC Void"))
            return true;

        return false;
    }

    private StoredLocation CalculateLocation(LocationCurve locationCurve, double volume)
    {
        var center = locationCurve.Curve.Evaluate(0.5, true);
        var rotation = locationCurve.Curve.GetEndPoint(1).AngleTo(locationCurve.Curve.GetEndPoint(0));
        return new StoredLocation(center.X, center.Y, center.Z, volume, rotation);
    }
}

public record LocationComparisonResult(double? Distance, double? Volume, double? Rotation)
{
    public bool HasChanges => Distance.HasValue || Volume.HasValue || Rotation.HasValue;
}

public record ParameterComparisonResult(Dictionary<string, ParameterCompare> ParameterDifferences)
{
    public bool HasChanges => ParameterDifferences.Any();
}

public record RevisionUpdaterUpdateComparerResults(long ElementId, string ElementUniqueId)
{
    public required bool IsRequired { get; init; }
    public required ParameterComparisonResult ParameterDifferences { get; init; }
    public required LocationComparisonResult LocationDifferences { get; init; }

    public static RevisionUpdaterUpdateComparerResults Empty(long elementId, string elementUniqueId, bool isRequired)
    {
        return new RevisionUpdaterUpdateComparerResults(elementId, elementUniqueId)
        {
            IsRequired = isRequired,
            ParameterDifferences = new ParameterComparisonResult([]),
            LocationDifferences = new LocationComparisonResult(null, null, null)
        };
    }

    public bool HasChanges => ParameterDifferences.HasChanges || LocationDifferences.HasChanges;

}

public record ParameterCompare(string? OldValue, string? NewValue);

public record RevisionUpdaterUpdateArgs
{
    public RevisionUpdaterUpdateArgs(RegisterRevisionUpdaterArgs args, string? status)
    {
        IsRequired = args.RequiredStatusValues.Any(x => x.Equals(status, StringComparison.OrdinalIgnoreCase));
        Status = status ?? "Failed to get status";

        if (IsRequired)
            ParameterDefinitions = [.. args.RequiredParametersToMonitor, .. args.OptionalParametersToMonitor];
        else
            ParameterDefinitions = args.OptionalParametersToMonitor;
    }

    public required string Comments { get; init; }
    public string? Status { get; }
    public bool IsRequired { get; }
    public List<InternalDefinition> ParameterDefinitions { get; }
}

public class RevisionUpdaterUpdatesManager(RevisionUpdaterElementDataStorage storage)
{
    private readonly RevisionUpdaterElementDataStorage _storage = storage;

    public void AddUpdate(Element element, RevisionUpdaterUpdate update)
    {
        var storage = _storage.Get(element) ?? new RevisionUpdaterUpdates(element.UniqueId);
        storage.Updates.Add(update);
        _storage.Set(element, storage);
    }

    public RevisionUpdaterUpdates? Get(Element element)
    {
        return _storage.Get(element);
    }

    internal RevisionUpdaterUpdate? GetLatestUpdate(Element element)
    {
        var updates = Get(element);
        if (updates is null)
            return null;

        return GetLatestUpdate(updates);
    }

    public static RevisionUpdaterUpdate? GetLatestUpdate(RevisionUpdaterUpdates updates)
    {
        return updates.Updates.OrderBy(u => u.Date).LastOrDefault();
    }
}

public class RevisionUpdaterElementDataStorage : JsonElementDataStorageBase<RevisionUpdaterUpdates>
{
    protected override Guid Id { get; } = Guid.Parse("974eee18-3b94-4f33-9442-eec7b8f8a376");
}

public record RevisionUpdaterUpdates(string OwnerUniqueId) : ElementStorageBase(OwnerUniqueId)
{
    public List<RevisionUpdaterUpdate> Updates { get; } = [];
}

public record RevisionUpdaterUpdate
{
    public required string User { get; init; }
    public required string? Status { get; init; }
    public required DateTime Date { get; init; }
    public required string Comments { get; init; }
    public required bool IsRequired { get; init; }
    public required StoredParameters Parameters { get; init; }
    public required StoredLocation Location { get; init; }
}

public class StoredParameters : Dictionary<string, string?>
{
    public void AddParameter(string name, string? value)
    {
        this[name] = value;
    }

    public string? GetParameterValue(string name)
    {
        return TryGetValue(name, out var value) ? value : null;
    }
}

public record StoredLocation(double X, double Y, double Z, double Volume, double Rotation);