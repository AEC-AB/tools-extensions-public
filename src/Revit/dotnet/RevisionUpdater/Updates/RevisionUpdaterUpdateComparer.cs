namespace RevisionUpdater.Updates;

public class RevisionUpdaterUpdateComparer(RevisionUpdaterUpdatesManager updatesManager, RevisionUpdaterUpdateCreator updateCreator)
{
    private readonly RevisionUpdaterUpdatesManager _updatesManager = updatesManager;
    private readonly RevisionUpdaterUpdateCreator _updateCreator = updateCreator;

    public RevisionUpdaterUpdateComparerResults Preview(Element element, RevisionUpdaterUpdateArgs args)
    {
        var location = _updateCreator.GetLocation(element);
        var parameters = _updateCreator.GetParameters(element, args);
        return Compare(element, new RevisionUpdaterUpdate
        {
            User = Environment.UserName,
            Date = DateTime.Now,
            Status = args.Status,
            Comments = args.Comments ?? string.Empty,
            Parameters = parameters,
            IsRequired = args.IsRequired,
            Location = location
        });
    }

    public RevisionUpdaterUpdateComparerResults Compare(Element element, RevisionUpdaterUpdate update)
    {
        var lastUpdate = _updatesManager.GetLatestUpdate(element);

        if (lastUpdate is null)
            return RevisionUpdaterUpdateComparerResults.Empty(element.Id.ToLong(), element.UniqueId, update.IsRequired);

        var location = CompareLocation(element, update.Location, lastUpdate.Location);
        var parameters = CompareParameters(element, update.Parameters, lastUpdate.Parameters);

        return new RevisionUpdaterUpdateComparerResults(element.Id.ToLong(), element.UniqueId)
        {
            IsRequired = update.IsRequired,
            ParameterDifferences = parameters,
            LocationDifferences = location
        };
    }

    public static LocationComparisonResult CompareLocation(Element element, StoredLocation newLocation, StoredLocation oldLocation)
    {
        var distance = CompareDistance(element, newLocation, oldLocation);
        var volume = CompareVolume(element, newLocation.Volume, oldLocation.Volume);
        var rotation = CompareRotation(element, newLocation, oldLocation);
        return new LocationComparisonResult(distance, volume, rotation);
    }

    private static double? CompareRotation(Element element, StoredLocation newLocation, StoredLocation oldLocation)
    {
        var rotation = newLocation.Rotation - oldLocation.Rotation;
        return rotation > 0.01 ? rotation : null;
    }

    private static double? CompareDistance(Element element, StoredLocation newLocation, StoredLocation oldLocation)
    {
        var distance = Math.Sqrt(Math.Pow(newLocation.X - oldLocation.X, 2) +
                                 Math.Pow(newLocation.Y - oldLocation.Y, 2) +
                                 Math.Pow(newLocation.Z - oldLocation.Z, 2));
        return distance > 0.01 ? distance : null;
    }

    private static double? CompareVolume(Element element, double newVolume, double oldVolume)
    {
        var volumeDifference = Math.Abs(newVolume - oldVolume);
        return volumeDifference > 0.01 ? volumeDifference : null;
    }

    public static ParameterComparisonResult CompareParameters(Element element, StoredParameters newParameters, StoredParameters oldParameters)
    {
        var result = new Dictionary<string, ParameterCompare>();
        foreach (var parameter in newParameters)
        {
            var lastValue = oldParameters.GetParameterValue(parameter.Key);

            if (lastValue is null && string.IsNullOrEmpty(parameter.Value))
                continue;

            if (lastValue != parameter.Value)
                result.Add(parameter.Key, new ParameterCompare(lastValue, parameter.Value));
        }
        return new ParameterComparisonResult(result);
    }
}