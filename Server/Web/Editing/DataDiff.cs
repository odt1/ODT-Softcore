using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Softcore.Core;

namespace Softcore.Web.Editing;

/// <summary>Describes how a data file draft differs from the saved file, one line per top-level field.</summary>
internal static class DataDiff
{
    /// <summary>Fields that identify a list entry, in order of preference.</summary>
    private static readonly string[] KeyNames = ["Recipe", "Id", "Item", "Trader"];

    private const int MaxNames = 6;

    public static IEnumerable<DraftChange> Changes<T>(
        string file,
        T saved,
        T draft,
        JsonSerializerOptions options,
        SoftcoreWeb web
    )
    {
        foreach (var property in ConfigWriter.PropertiesOf(typeof(T)))
        {
            var before = JsonSerializer.SerializeToNode(property.GetValue(saved), property.PropertyType, options);
            var after = JsonSerializer.SerializeToNode(property.GetValue(draft), property.PropertyType, options);
            if (JsonNode.DeepEquals(before, after))
            {
                continue;
            }

            var label =
                property.GetCustomAttribute<SettingAttribute>()?.Label
                ?? SettingsCatalog.Humanize(property.Name);
            yield return new DraftChange(file, label, null, Describe(before, after, web));
        }
    }

    private static string Describe(JsonNode? before, JsonNode? after, SoftcoreWeb web)
    {
        if (before is JsonArray oldList && after is JsonArray newList)
        {
            return DescribeLists(oldList, newList, web);
        }

        if (before is JsonObject oldObject && after is JsonObject newObject)
        {
            var names = oldObject
                .Select(member => member.Key)
                .Union(newObject.Select(member => member.Key))
                .Where(name => !JsonNode.DeepEquals(oldObject[name], newObject[name]));
            return "changed " + string.Join(", ", names.Select(SettingsCatalog.Humanize));
        }

        return $"{before?.ToJsonString() ?? "none"} → {after?.ToJsonString() ?? "none"}";
    }

    private static string DescribeLists(JsonArray oldList, JsonArray newList, SoftcoreWeb web)
    {
        var all = oldList.Concat(newList).ToList();
        var key = KeyNames.FirstOrDefault(name =>
            all.All(node => node is JsonObject entry && entry[name] is JsonValue)
            && Unique(oldList, name)
            && Unique(newList, name)
        );

        string KeyOf(JsonNode? node) =>
            key is not null ? node![key]!.ToString()
            : node is JsonValue value ? value.ToString()
            : node?.ToJsonString() ?? "";

        string NameOf(JsonNode? node) =>
            node is JsonObject entry
                ? web.RefLabel((entry["Product"] ?? entry["Item"] ?? entry["Trader"] ?? entry["Id"])?.ToString())
                : web.RefLabel(node?.ToString());

        var oldByKey = oldList.GroupBy(KeyOf).ToDictionary(group => group.Key, group => group.Last());
        var newByKey = newList.GroupBy(KeyOf).ToDictionary(group => group.Key, group => group.Last());
        var added = newByKey.Where(pair => !oldByKey.ContainsKey(pair.Key)).Select(pair => NameOf(pair.Value)).ToList();
        var removed = oldByKey.Where(pair => !newByKey.ContainsKey(pair.Key)).Select(pair => NameOf(pair.Value)).ToList();
        var changed = newByKey
            .Where(pair => oldByKey.TryGetValue(pair.Key, out var old) && !JsonNode.DeepEquals(old, pair.Value))
            .Select(pair => NameOf(pair.Value))
            .ToList();

        var parts = new List<string>();
        Add("added", added);
        Add("removed", removed);
        Add("changed", changed);
        if (parts.Count == 0)
        {
            parts.Add("reordered");
        }

        return string.Join("; ", parts);

        void Add(string verb, List<string> names)
        {
            if (names.Count == 0)
            {
                return;
            }

            var shown = string.Join(", ", names.Take(MaxNames));
            parts.Add(names.Count > MaxNames ? $"{verb} {shown} and {names.Count - MaxNames} more" : $"{verb} {shown}");
        }
    }

    private static bool Unique(JsonArray list, string key) =>
        list.Select(node => node![key]!.ToString()).Distinct().Count() == list.Count;
}
