using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace CreateCeilingProfiles;

/// <summary>Reads IFC identity/classification/storey relationships; Revit reads the actual geometry.</summary>
internal sealed class IfcCeilingIndex
{
    internal Dictionary<string, string> StoreyByGuid { get; } = new(StringComparer.Ordinal);
    private sealed record Entity(string Type, List<string> Args);

    internal static IfcCeilingIndex Read(string path, CancellationToken token)
    {
        var entities = new Dictionary<int, Entity>();
        var wanted = new HashSet<string> { "IFCCOVERING", "IFCCOVERINGTYPE", "IFCBUILDINGSTOREY", "IFCRELCONTAINEDINSPATIALSTRUCTURE", "IFCRELDEFINESBYTYPE", "IFCRELAGGREGATES", "IFCRELNESTS" };
        using var reader = File.OpenText(path);
        var complete = false;
        foreach (var record in Records(reader, token))
        {
            if (record.Trim().Equals("END-ISO-10303-21", StringComparison.OrdinalIgnoreCase)) { complete = true; continue; }
            var match = Regex.Match(record, @"^\s*#(\d+)\s*=\s*(\w+)\s*\((.*)\)\s*$", RegexOptions.Singleline);
            if (!match.Success) continue;
            var type = match.Groups[2].Value.ToUpperInvariant();
            if (wanted.Contains(type)) entities.Add(int.Parse(match.Groups[1].Value), new Entity(type, Arguments(match.Groups[3].Value)));
        }
        if (!complete) throw new InvalidOperationException("The IFC STEP file is incomplete. Existing output was preserved.");
        var parents = new Dictionary<int, int>();
        var types = new Dictionary<int, int>();
        foreach (var pair in entities)
        {
            token.ThrowIfCancellationRequested();
            var e = pair.Value;
            if (e.Args.Count < 6) continue;
            if (e.Type == "IFCRELCONTAINEDINSPATIALSTRUCTURE" || e.Type == "IFCRELDEFINESBYTYPE")
            {
                var parent = References(e.Args[5]).Single();
                foreach (var id in References(e.Args[4])) (e.Type == "IFCRELDEFINESBYTYPE" ? types : parents)[id] = parent;
            }
            else if (e.Type == "IFCRELAGGREGATES" || e.Type == "IFCRELNESTS")
            {
                var parent = References(e.Args[4]).Single();
                foreach (var id in References(e.Args[5])) if (!parents.ContainsKey(id)) parents.Add(id, parent);
            }
        }
        var result = new IfcCeilingIndex();
        var storeys = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var ceilingIds = new HashSet<int>();
        foreach (var pair in entities.Where(p => p.Value.Type == "IFCCOVERING"))
        {
            var predefined = pair.Value.Args.LastOrDefault();
            if ((predefined == "$" || predefined == ".NOTDEFINED.") && types.TryGetValue(pair.Key, out var typeId) && entities.TryGetValue(typeId, out var type)) predefined = type.Args.LastOrDefault();
            if (predefined == ".CEILING.") ceilingIds.Add(pair.Key);
        }
        foreach (var pair in entities.Where(p => p.Value.Type == "IFCCOVERING"))
        {
            var entity = pair.Value;
            if (!ceilingIds.Contains(pair.Key)) continue;
            // Reference imports include both aggregate geometry and its component elements.
            // Process only the outermost ceiling, otherwise every component is generated twice.
            var ancestor = pair.Key; var ancestors = new HashSet<int>(); var component = false;
            while (parents.TryGetValue(ancestor, out ancestor) && ancestors.Add(ancestor))
                if (ceilingIds.Contains(ancestor)) { component = true; break; }
            if (component) continue;
            var guid = Decode(entity.Args[0]);
            var id = pair.Key; var visited = new HashSet<int>(); string? storey = null;
            while (parents.TryGetValue(id, out id) && visited.Add(id))
                if (entities.TryGetValue(id, out var parent) && parent.Type == "IFCBUILDINGSTOREY") { storey = Decode(parent.Args[2]); break; }
            if (storey == null || string.IsNullOrWhiteSpace(storey)) throw new InvalidOperationException($"IFC ceiling {guid} has no building-storey relationship. Assign it to a storey in the IFC export.");
            if (storeys.TryGetValue(storey, out var previous) && previous != id)
                throw new InvalidOperationException($"Multiple IFC building storeys are named '{storey}'. Give ceiling storeys unique names before assigning DWGs.");
            storeys[storey] = id;
            if (result.StoreyByGuid.ContainsKey(guid)) throw new InvalidOperationException($"Duplicate IFC GlobalId {guid}.");
            result.StoreyByGuid.Add(guid, storey);
        }
        if (result.StoreyByGuid.Count == 0) throw new InvalidOperationException("The IFC has no IfcCovering elements classified as CEILING.");
        return result;
    }

    private static IEnumerable<string> Records(TextReader reader, CancellationToken token)
    {
        var buffer = new StringBuilder(); var quoted = false; var comment = false;
        var count = 0; int value;
        while ((value = reader.Read()) >= 0)
        {
            if ((count++ & 65535) == 0) token.ThrowIfCancellationRequested();
            var c = (char)value;
            if (!quoted && !comment && c == '/' && reader.Peek() == '*') { comment = true; reader.Read(); continue; }
            if (comment) { if (c == '*' && reader.Peek() == '/') { comment = false; reader.Read(); } continue; }
            if (c == '\'')
            {
                buffer.Append(c);
                if (quoted && reader.Peek() == '\'') { buffer.Append((char)reader.Read()); continue; }
                quoted = !quoted; continue;
            }
            if (c == ';' && !quoted) { yield return buffer.ToString(); buffer.Clear(); }
            else buffer.Append(c);
        }
        if (quoted || comment) throw new InvalidOperationException("The IFC STEP text is incomplete.");
    }

    private static List<string> Arguments(string text)
    {
        var result = new List<string>(); var start = 0; var depth = 0; var quoted = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\'') { if (quoted && i + 1 < text.Length && text[i + 1] == '\'') { i++; continue; } quoted = !quoted; }
            if (quoted) continue;
            if (c == '(') depth++; else if (c == ')') depth--;
            else if (c == ',' && depth == 0) { result.Add(text.Substring(start, i - start).Trim()); start = i + 1; }
        }
        result.Add(text.Substring(start).Trim()); return result;
    }

    private static IEnumerable<int> References(string value) => Regex.Matches(value, @"#(\d+)").Cast<Match>().Select(m => int.Parse(m.Groups[1].Value));

    private static string Decode(string value)
    {
        if (value == "$" || value == "*") return string.Empty;
        var text = value.Trim('\'').Replace("''", "'");
        text = Regex.Replace(text, @"\\X([24])\\([0-9A-Fa-f]+)\\X0\\", m =>
        {
            var digits = m.Groups[1].Value == "2" ? 4 : 8; var hex = m.Groups[2].Value; var decoded = new StringBuilder();
            for (var i = 0; i < hex.Length; i += digits)
            {
                var code = Convert.ToInt32(hex.Substring(i, digits), 16);
                decoded.Append(digits == 4 ? ((char)code).ToString() : char.ConvertFromUtf32(code));
            }
            return decoded.ToString();
        });
        text = Regex.Replace(text, @"\\X\\([0-9A-Fa-f]{2})", m => ((char)Convert.ToInt32(m.Groups[1].Value, 16)).ToString());
        text = Regex.Replace(text, @"\\S\\(.)", m => ((char)(m.Groups[1].Value[0] + 128)).ToString());
        return text.Replace(@"\\", @"\");
    }
}
