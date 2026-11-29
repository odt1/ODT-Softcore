using System.Text.Json;
using Softcore.Core;

namespace Softcore.Web.Editing;

/// <summary>One review line per cultist recipe whose entry differs between the saved file and the draft.</summary>
internal static class CultistDiff
{
    public static IEnumerable<DraftChange> Changes(
        string file,
        CultistData saved,
        CultistData draft,
        JsonSerializerOptions options,
        SoftcoreWeb web
    )
    {
        var before = Keyed(saved);
        var after = Keyed(draft);
        foreach (var key in before.Keys.Union(after.Keys))
        {
            var old = before.GetValueOrDefault(key);
            var now = after.GetValueOrDefault(key);
            if (JsonSerializer.Serialize(old, options) == JsonSerializer.Serialize(now, options))
            {
                continue;
            }

            var entry = now ?? old!;
            var title = entry.Original is { } original
                ? $"{Items(original.Sacrifice, web)} → {Items(original.Reward, web)}"
                : $"new: {Items(entry.Sacrifice, web)} → {Items(entry.Reward, web)}";
            yield return new DraftChange(file, title, Describe(old, web), Describe(now, web));
        }
    }

    /// <summary>Entries by what they change (their Original, in order of appearance), added ones by position.</summary>
    private static Dictionary<string, CultistEntry> Keyed(CultistData data)
    {
        var result = new Dictionary<string, CultistEntry>();
        var added = 0;
        foreach (var entry in data.Recipes)
        {
            var key = entry.Original is { } original
                ? $"{string.Join(",", original.Sacrifice.Order(StringComparer.OrdinalIgnoreCase))}>{string.Join(",", original.Reward.Order(StringComparer.OrdinalIgnoreCase))}"
                : $"added {added++}";
            var unique = key;
            for (var repeat = 2; result.ContainsKey(unique); repeat++)
            {
                unique = $"{key} #{repeat}";
            }

            result[unique] = entry;
        }

        return result;
    }

    private static string? Describe(CultistEntry? entry, SoftcoreWeb web)
    {
        if (entry is null)
        {
            return null;
        }

        if (entry.Original is not null && entry.Remove is true)
        {
            return "removed";
        }

        var parts = new List<string>();
        if (entry.Sacrifice is { } sacrifice)
        {
            parts.Add($"sacrifice {Items(sacrifice, web)}");
        }

        if (entry.Reward is { } reward)
        {
            parts.Add($"reward {Items(reward, web)}");
        }

        if (entry.Time is { } time)
        {
            parts.Add(SoftcoreWeb.FormatTime(time));
        }

        if (entry.Repeatable is { } repeatable)
        {
            parts.Add(repeatable ? "repeatable" : "one-time");
        }

        if (entry.Note is { } note)
        {
            parts.Add($"note \"{note}\"");
        }

        return parts.Count == 0 ? "as found" : string.Join("; ", parts);
    }

    /// <summary>"Name ×2 + Name" from data-file references, with full English names (short ones repeat: Labrys, Gamma).</summary>
    public static string Items(IEnumerable<string>? references, SoftcoreWeb web) =>
        references is null
            ? "?"
            : string.Join(
                " + ",
                references
                    .GroupBy(reference => reference, StringComparer.OrdinalIgnoreCase)
                    .Select(group =>
                    {
                        var name = string.IsNullOrWhiteSpace(group.Key)
                            ? "(no item)"
                            : web.Find(RefKind.Item, group.Key)?.Name ?? group.Key;
                        return group.Count() > 1 ? $"{name} ×{group.Count()}" : name;
                    })
            );
}
