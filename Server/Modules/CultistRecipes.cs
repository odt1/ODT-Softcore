using Softcore.Core;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;
using SPTarkov.Server.Core.Models.Spt.Config;

namespace Softcore.Modules;

/// <summary>What one cultist circle direct reward becomes: the record as found, the entry of data/cultist.jsonc that applies to it, and the result.</summary>
public sealed class CultistRow
{
    /// <summary>Position in the table as found; null for added recipes and for entries that match nothing.</summary>
    public int? FoundIndex { get; init; }

    public DirectRewardSettings? Found { get; init; }

    public CultistEntry? Entry { get; init; }

    /// <summary>What the circle gets: null when the entry removes the record, is invalid or matches nothing.</summary>
    public DirectRewardSettings? Result { get; init; }

    public List<string> Warnings { get; } = [];

    public bool IsAdded => Found is null && Entry?.Original is null;

    /// <summary>An entry whose Original matches no direct reward (SPT or another mod changed it, or a typo).</summary>
    public bool IsOrphan => Found is null && Entry?.Original is not null;

    public bool IsRemoved => Found is not null && Result is null;
}

/// <summary>
/// Hideout → Cultist recipes: data/cultist.jsonc applied to SPT's cultist circle direct rewards. SPT reads that list on
/// every sacrifice (CircleOfCultistService.StartSacrifice), so the edits need no particular load order; Hideout runs
/// them right before Cultist circle speed so the written times get the speed-up. The web editor previews with Plan.
/// </summary>
public static class CultistRecipes
{
    /// <summary>Replaces the contents of SPT's list with the planned result. Returns the report detail.</summary>
    public static string Apply(
        List<DirectRewardSettings> table,
        CultistData data,
        IReadOnlyDictionary<MongoId, TemplateItem> items,
        FeatureRunner run
    )
    {
        var rows = Plan(table, data, items);
        foreach (var warning in rows.SelectMany(row => row.Warnings))
        {
            run.Warn(warning);
        }

        var changed = rows.Count(row =>
            row.Found is not null
            && row.Result is not null
            && !ReferenceEquals(row.Found, row.Result)
        );
        var removed = rows.Count(row => row.IsRemoved);
        var added = rows.Count(row => row.IsAdded && row.Result is not null);
        var result = rows.Select(row => row.Result).OfType<DirectRewardSettings>().ToList();
        table.Clear();
        table.AddRange(result);
        return $"{changed} changed, {removed} removed, {added} added; {table.Count} direct rewards";
    }

    /// <summary>
    /// One row per record as found, in order, then one per added recipe, then one per entry that matches nothing.
    /// Each entry with an Original takes the first record with that sacrifice and reward that no earlier entry took.
    /// An entry with an unknown item or a missing value is skipped as a whole: its record stays as it was.
    /// </summary>
    public static List<CultistRow> Plan(
        IReadOnlyList<DirectRewardSettings> found,
        CultistData data,
        IReadOnlyDictionary<MongoId, TemplateItem> items
    )
    {
        var claimed = new CultistEntry?[found.Count];
        var added = new List<CultistEntry>();
        var orphans = new List<CultistRow>();
        foreach (var entry in data.Recipes)
        {
            if (entry.Original is not { } original)
            {
                added.Add(entry);
                continue;
            }

            var problems = new List<string>();
            var sacrifice = Resolve(original.Sacrifice, items, problems);
            var reward = Resolve(original.Reward, items, problems);
            var context =
                $"cultist recipe {Describe(original.Sacrifice)} → {Describe(original.Reward)}";
            var index = -1;
            var taken = false;
            if (problems.Count == 0)
            {
                for (var candidate = 0; candidate < found.Count; candidate++)
                {
                    if (
                        !Same(found[candidate].RequiredItems, sacrifice!)
                        || !Same(found[candidate].Reward, reward!)
                    )
                    {
                        continue;
                    }

                    if (claimed[candidate] is null)
                    {
                        index = candidate;
                        break;
                    }

                    taken = true;
                }
            }

            if (index >= 0)
            {
                claimed[index] = entry;
                continue;
            }

            var orphan = new CultistRow { Entry = entry };
            orphan.Warnings.Add(
                problems.Count > 0 ? $"{context}: Original has {string.Join(", ", problems)}"
                : taken
                    ? $"{context}: an earlier entry already changes the only matching direct reward"
                : $"{context}: no direct reward with this sacrifice and reward, nothing changed"
            );
            orphans.Add(orphan);
        }

        var rows = new List<CultistRow>();
        for (var index = 0; index < found.Count; index++)
        {
            if (claimed[index] is not { } entry)
            {
                rows.Add(
                    new CultistRow
                    {
                        FoundIndex = index,
                        Found = found[index],
                        Result = found[index],
                    }
                );
                continue;
            }

            var warnings = new List<string>();
            var result = entry.Remove is true
                ? null
                : Build(found[index], entry, items, warnings) ?? found[index];
            var row = new CultistRow
            {
                FoundIndex = index,
                Found = found[index],
                Entry = entry,
                Result = result,
            };
            row.Warnings.AddRange(warnings);
            rows.Add(row);
        }

        foreach (var entry in added)
        {
            var warnings = new List<string>();
            var row = new CultistRow
            {
                Entry = entry,
                Result = Build(null, entry, items, warnings),
            };
            row.Warnings.AddRange(warnings);
            rows.Add(row);
        }

        rows.AddRange(orphans);
        return rows;
    }

    /// <summary>The record an entry makes, or null (with a warning) when it can't be built.</summary>
    private static DirectRewardSettings? Build(
        DirectRewardSettings? found,
        CultistEntry entry,
        IReadOnlyDictionary<MongoId, TemplateItem> items,
        List<string> warnings
    )
    {
        var context = found is null
            ? $"added cultist recipe {Describe(entry.Sacrifice)} → {Describe(entry.Reward)}"
            : $"cultist recipe {Describe(entry.Original!.Sacrifice)} → {Describe(entry.Original.Reward)}";
        var problems = new List<string>();
        var sacrifice = entry.Sacrifice is { } sacrificeRefs
            ? Resolve(sacrificeRefs, items, problems)
            : found?.RequiredItems.ToList();
        var reward = entry.Reward is { } rewardRefs
            ? Resolve(rewardRefs, items, problems)
            : found?.Reward.ToList();
        var time = entry.Time ?? found?.CraftTimeSeconds;
        // Resolve returns null only for unknown items, which it has already reported.
        if (sacrifice?.Count == 0 || (entry.Sacrifice is null && sacrifice is null))
        {
            problems.Add("no sacrifice");
        }

        if (reward?.Count == 0 || (entry.Reward is null && reward is null))
        {
            problems.Add("no reward");
        }

        if (time is null)
        {
            problems.Add("no Time");
        }
        else if (time < 0)
        {
            problems.Add($"a negative Time ({time})");
        }

        if (problems.Count > 0)
        {
            warnings.Add(
                $"{context}: {string.Join(", ", problems)}; {(found is null ? "not added" : "left unchanged")}"
            );
            return null;
        }

        return new DirectRewardSettings
        {
            RequiredItems = sacrifice!,
            Reward = reward!,
            CraftTimeSeconds = time!.Value,
            Repeatable = entry.Repeatable ?? found?.Repeatable ?? false,
        };
    }

    /// <summary>Same items, ignoring order (SPT sorts the sacrifice before comparing).</summary>
    public static bool Same(IEnumerable<MongoId> left, IEnumerable<MongoId> right) =>
        left.Select(id => id.ToString())
            .Order(StringComparer.Ordinal)
            .SequenceEqual(right.Select(id => id.ToString()).Order(StringComparer.Ordinal));

    /// <summary>Item ids of the references, or null when one is unknown (named in problems).</summary>
    private static List<MongoId>? Resolve(
        IEnumerable<string> references,
        IReadOnlyDictionary<MongoId, TemplateItem> items,
        List<string> problems
    )
    {
        var ids = new List<MongoId>();
        var unknown = new List<string>();
        var blank = false;
        foreach (var reference in references)
        {
            if (string.IsNullOrWhiteSpace(reference))
            {
                blank = true;
            }
            else if (Refs.TryItem(reference, out var id) && items.ContainsKey(id))
            {
                ids.Add(id);
            }
            else
            {
                unknown.Add($"'{reference}'");
            }
        }

        if (unknown.Count > 0)
        {
            problems.Add($"unknown item {string.Join(", ", unknown)}");
        }

        if (blank)
        {
            problems.Add("an item left empty");
        }

        return unknown.Count > 0 || blank ? null : ids;
    }

    private static string Describe(IEnumerable<string>? references) =>
        references is null ? "(as found)" : $"[{string.Join(", ", references)}]";
}
