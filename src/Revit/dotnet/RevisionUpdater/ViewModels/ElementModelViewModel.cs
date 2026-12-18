using RevisionUpdater.Updates;

namespace RevisionUpdater.ViewModels;

public class ElementModelViewModel(long id, string name, string levelName, RevisionUpdaterUpdateComparerResultsViewModel compare)
{
    public long Id { get; } = id;
    public string Name { get; } = name;
    public string LevelName { get; } = levelName;
    public RevisionUpdaterUpdateComparerResultsViewModel Compare { get; } = compare;
}

public class RevisionUpdaterUpdateComparerResultsViewModel(RevisionUpdaterUpdateComparerResults compare)
{
    public string? Distance { get; set; }
    public string? Volume { get; set; }
    public string? Rotation { get; set; }
    public bool IsRequired { get; } = compare.IsRequired;
    public bool HasLocationChanges { get; } = compare.LocationDifferences.HasChanges;

    public Dictionary<string, ParameterCompare> ParameterDifferences { get; } = compare.ParameterDifferences.ParameterDifferences;
    public bool HasParameterChanges { get; } = compare.ParameterDifferences.HasChanges;
}

public static class RevisionUpdaterUpdateComparerResultsExtensions
{
    private static FormatValueOptions _options = new() { AppendUnitSymbol = true };

    public static RevisionUpdaterUpdateComparerResultsViewModel ToViewModel(this RevisionUpdaterUpdateComparerResults compare, Units units)
    {
        return new RevisionUpdaterUpdateComparerResultsViewModel(compare)
        {
            Distance = compare.LocationDifferences.ToDistanceString(units),
            Volume = compare.LocationDifferences.ToVolumeString(units),
            Rotation = compare.LocationDifferences.ToRotationString(units)
        };
    }

    public static string? ToDistanceString(this LocationComparisonResult location, Units units)
    {
        if (location.Distance is not { } distance)
            return null;

        return UnitFormatUtils.Format(units, SpecTypeId.Length, distance, false, _options);
    }

    public static string? ToVolumeString(this LocationComparisonResult location, Units units)
    {
        if (location.Volume is not { } volume)
            return null;

        return UnitFormatUtils.Format(units, SpecTypeId.Volume, volume, false, _options);
    }

    public static string? ToRotationString(this LocationComparisonResult location, Units units)
    {
        if (location.Rotation is not { } rotation)
            return null;

        return UnitFormatUtils.Format(units, SpecTypeId.Angle, rotation, false, _options);
    }
}