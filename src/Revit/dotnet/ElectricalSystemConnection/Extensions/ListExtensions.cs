namespace ElectricalSystemConnection.Extensions;

public static class ListExtensions
{
    public static Dictionary<string, string> ToDictionary(this List<string> list)
    {
        var dictionary = new Dictionary<string, string>();
        foreach (var item in list.Where(item => !dictionary.ContainsKey(item)))
            dictionary.Add(item, item);

        return dictionary;
    }
}