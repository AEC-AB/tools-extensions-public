using CW.Assistant.Extensions.Revit.Extensions;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace CreateCeilingProfiles;

/// <summary>One host snapshot per run; compare raw values before touching any output parameter.</summary>
internal sealed class CopiedParameters
{
    private readonly Document sourceDocument;
    private readonly List<(string Key, StorageType Storage, object Value)> values = new();

    internal CopiedParameters(Element host, IEnumerable<string> keys)
    {
        sourceDocument = host.Document;
        foreach (var key in keys.Concat(new[] { ((int)BuiltInParameter.PHASE_CREATED).ToString(), ((int)BuiltInParameter.PHASE_DEMOLISHED).ToString() }).Distinct())
        {
            // The service's cached Definition lookup only queries the instance.
            // Resolve instance/type ownership on every lookup instead.
            var p = host.GetParameterByNameOrId(key);
            if (p == null) continue;
            object? value = p.StorageType switch
            {
                StorageType.String => p.AsString() ?? string.Empty,
                StorageType.Integer => p.AsInteger(),
                StorageType.Double => p.AsDouble(),
                StorageType.ElementId => p.AsElementId(),
                _ => null
            };
            if (value != null) values.Add((key, p.StorageType, value));
        }
    }

    internal bool Apply(DirectShape shape)
    {
        var changed = false;
        foreach (var item in values)
        {
            // Element IDs (including phases) are document-local. Never assign a
            // linked document's ID to an unrelated element in the active model.
            if (item.Storage == StorageType.ElementId && !sourceDocument.Equals(shape.Document)) continue;
            var target = shape.GetParameterByNameOrId(item.Key);
            if (target == null || target.IsReadOnly || target.StorageType != item.Storage) continue;
            var written = item.Storage switch
            {
                StorageType.String => (target.AsString() ?? string.Empty) != (string)item.Value && target.Set((string)item.Value),
                StorageType.Integer => target.AsInteger() != (int)item.Value && target.Set((int)item.Value),
                StorageType.Double => target.AsDouble() != (double)item.Value && target.Set((double)item.Value),
                StorageType.ElementId => target.AsElementId() != (ElementId)item.Value && target.Set((ElementId)item.Value),
                _ => false
            };
            changed |= written;
        }
        return changed;
    }

    internal string TypeKey(ElementType type, DirectShape? instance = null)
    {
        var parts = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var item in values)
        {
            if (item.Storage == StorageType.ElementId && !sourceDocument.Equals(type.Document)) continue;
            if (instance?.GetInstanceParameterByNameOrId(item.Key) != null) continue;
            var target = type.GetParameterByNameOrId(item.Key);
            if (target == null || target.IsReadOnly || target.StorageType != item.Storage) continue;
            var id = target.IsShared ? target.GUID.ToString() : target.Id.ToString();
            var value = item.Value is double number ? number.ToString("R", CultureInfo.InvariantCulture)
                : Convert.ToString(item.Value, CultureInfo.InvariantCulture) ?? string.Empty;
            parts[id] = ((int)item.Storage).ToString() + ":" + value;
        }
        if (parts.Count == 0) return string.Empty;
        // Length prefixes avoid ambiguity from parameter values containing separators.
        var text = string.Concat(parts.Select(p => p.Key.Length + ":" + p.Key + p.Value.Length + ":" + p.Value));
        using var hash = SHA256.Create();
        return BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "");
    }
}
