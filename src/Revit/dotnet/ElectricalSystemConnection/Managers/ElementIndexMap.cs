namespace ElectricalSystemConnection.Managers;

internal class ElementIndexMap(string indexFormat) : Dictionary<ElementId, int>
{
    public string GetNextIndex(bool fillIndexGaps)
    {
        if (fillIndexGaps)
            return GetFirstAvailableNumberOrNextAfterMax();

        var max = Values.Any() ? Values.Max() : 0;
        return (max + 1).ToString(indexFormat);
    }

    string GetFirstAvailableNumberOrNextAfterMax()
    {
        var min = Values.Any() ? Values.Min() : 1;
        var max = Values.Any() ? Values.Max() : 1;

        for (var i = min; i <= max + 1; i++)
        {
            if (!Values.Contains(i))
                return i.ToString(indexFormat);
        }

        throw new InvalidOperationException("Could not find next index");
    }

    public bool AnyDuplicates()
    {
        return Values.GroupBy(x => x).Any(g => g.Count() > 1);
    }

    public List<IGrouping<int, KeyValuePair<ElementId, int>>> GetDuplicateIndexes()
    {
        return this.GroupBy(x => x.Value).Where(g => g.Count() > 1).ToList();
    }
}