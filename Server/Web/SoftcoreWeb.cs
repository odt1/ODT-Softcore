using Softcore.Core;
using Softcore.Modules;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Enums.Hideout;
using SPTarkov.Server.Core.Models.Spt.Tables;
using SPTarkov.Server.Core.Services.Locales;
using SPTarkov.Server.Core.Utils.Cloners;

namespace Softcore.Web;

/// <summary>Something a picker offers: its data-file reference (constant name or hex id) and English name.</summary>
public sealed record RefOption(string Ref, string Name, string ShortName = "")
{
    public string Label => Name == Ref || Name.Length == 0 ? Ref : $"{Name} ({Ref})";
}

/// <summary>Read-only helpers for the Softcore pages: names and search for references, requirement text, recipe previews.</summary>
[Injectable(InjectionType.Singleton)]
public sealed class SoftcoreWeb(
    SoftcoreState state,
    SoftcoreFiles files,
    TemplateTable templates,
    HideoutTable hideout,
    LocaleService localeService,
    ICloner cloner,
    RaidModule raid
)
{
    private readonly Dictionary<
        RefKind,
        (List<RefOption> List, Dictionary<string, RefOption> ByRef)
    > _options = [];
    private readonly Lock _lock = new();
    private static readonly System.Text.RegularExpressions.Regex RichText = new(
        "</?(color|b|i|size|u|s|mark)(=[^>]*)?>"
    );

    public SoftcoreState State => state;
    public SoftcoreFiles Files => files;

    /// <summary>Recipes as the running server has them (vanilla plus Softcore's changes at startup).</summary>
    public IReadOnlyList<HideoutProduction> LiveRecipes => hideout.Production.Recipes ?? [];

    public IReadOnlyList<RefOption> Options(RefKind kind) => Lookup(kind).List;

    /// <summary>The option a reference names; hex ids of known constants resolve too.</summary>
    public RefOption? Find(RefKind kind, string? reference)
    {
        if (string.IsNullOrWhiteSpace(reference))
        {
            return null;
        }

        var byRef = Lookup(kind).ByRef;
        if (byRef.TryGetValue(reference.Trim(), out var option))
        {
            return option;
        }

        var normalized = kind switch
        {
            RefKind.Item when Refs.TryItem(reference, out var id) => Refs.ItemName(id),
            RefKind.Class when Refs.TryClass(reference, out var id) => Refs.ClassName(id),
            RefKind.Trader when Refs.TryTrader(reference, out var id) => Refs.TraderName(id),
            _ => null,
        };
        return normalized is not null ? byRef.GetValueOrDefault(normalized) : null;
    }

    public string Label(RefKind kind, string? reference) =>
        Find(kind, reference)?.Label ?? reference ?? "";

    /// <summary>Short display name of an item, class or trader reference, for change summaries.</summary>
    public string RefLabel(string? reference) =>
        (
            Find(RefKind.Item, reference)
            ?? Find(RefKind.Class, reference)
            ?? Find(RefKind.Trader, reference)
        )
            is { } option
            ? (option.ShortName.Length > 0 ? option.ShortName : option.Name)
            : reference ?? "";

    public IEnumerable<RefOption> Search(RefKind kind, string? text, int max = 50)
    {
        var options = Lookup(kind).List;
        if (string.IsNullOrWhiteSpace(text))
        {
            return options.Take(max);
        }

        var terms = text.Trim();
        return options
            .Where(option =>
                option.Name.Contains(terms, StringComparison.OrdinalIgnoreCase)
                || option.ShortName.Contains(terms, StringComparison.OrdinalIgnoreCase)
                || option.Ref.Contains(terms, StringComparison.OrdinalIgnoreCase)
            )
            .Take(max);
    }

    public string ItemLabel(string? reference) => Label(RefKind.Item, reference);

    public string ItemLabelOf(MongoId? id) =>
        id is { } value ? ItemLabel(Refs.ItemName(value)) : "";

    /// <summary>English name only, for tables.</summary>
    public string ItemNameOf(MongoId? id) =>
        id is { } value ? Find(RefKind.Item, Refs.ItemName(value))?.Name ?? value.ToString() : "";

    public string QuestName(MongoId? id) =>
        id is { } value && templates.Quests.TryGetValue(value, out var quest)
            ? quest.QuestName ?? value.ToString()
            : $"{id}";

    public string Describe(Requirement requirement) =>
        requirement.Type switch
        {
            "Item" => $"{ItemLabelOf(requirement.TemplateId)} x{requirement.Count}",
            "Tool" => $"Tool: {ItemLabelOf(requirement.TemplateId)}",
            "Area" =>
                $"Area: {(HideoutAreas)(requirement.AreaType ?? -1)} level {requirement.RequiredLevel}",
            "QuestComplete" => $"Quest: {QuestName(requirement.QuestId)}",
            _ => $"{requirement.Type}: {ItemLabelOf(requirement.TemplateId)}",
        };

    public static string FormatTime(double? seconds)
    {
        var span = TimeSpan.FromSeconds(seconds ?? 0);
        return span.TotalHours >= 1 ? $"{(int)span.TotalHours}h {span.Minutes:00}m"
            : span.TotalMinutes >= 1 ? $"{span.Minutes}m {span.Seconds:00}s"
            : $"{span.Seconds}s";
    }

    /// <summary>
    /// What a craft change does to the vanilla recipe, computed on a copy. Hideout speed settings are not included
    /// (they apply on top at startup), so times here are before Hideout.CraftSpeed.
    /// </summary>
    public (HideoutProduction Recipe, IReadOnlyList<string> Warnings) Preview(
        HideoutProduction vanilla,
        CraftChange change
    )
    {
        var copy = cloner.Clone(vanilla)!;
        var run = new FeatureRunner(null, false);
        run.BeginCollecting();
        CraftingModule.Apply(copy, change, templates, run, "preview");
        return (copy, run.CurrentWarnings);
    }

    /// <summary>A new recipe as the server would build it, with the warnings building it produces.</summary>
    public (HideoutProduction? Recipe, IReadOnlyList<string> Warnings) Preview(NewRecipe recipe)
    {
        var run = new FeatureRunner(null, false);
        run.BeginCollecting();
        var built = Db.BuildRecipe(recipe, templates, run);
        return (built, run.CurrentWarnings);
    }

    private (List<RefOption> List, Dictionary<string, RefOption> ByRef) Lookup(RefKind kind)
    {
        lock (_lock)
        {
            if (!_options.TryGetValue(kind, out var lookup))
            {
                var list = Build(kind)
                    .OrderBy(option => option.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                var byRef = new Dictionary<string, RefOption>(StringComparer.OrdinalIgnoreCase);
                foreach (var option in list)
                {
                    byRef.TryAdd(option.Ref, option);
                }

                lookup = (list, byRef);
                _options[kind] = lookup;
            }

            return lookup;
        }
    }

    private IEnumerable<RefOption> Build(RefKind kind)
    {
        var locale = localeService.GetLocaleDb("en");
        // Some mods put Unity rich text into names ("<color=#FFFFFF>☆ RGlasses</color>"); show the plain name.
        string? Text(string key) =>
            locale.TryGetValue(key, out var text) && !string.IsNullOrWhiteSpace(text)
                ? RichText.Replace(text, "").Trim()
                : null;

        return kind switch
        {
            RefKind.Item => templates
                .Items.Values.Where(item => item.Type == "Item")
                .Select(item => new RefOption(
                    Refs.ItemName(item.Id),
                    Text($"{item.Id} Name") ?? item.Name ?? item.Id.ToString(),
                    Text($"{item.Id} ShortName") ?? ""
                )),
            RefKind.Class => Refs.ClassNames.Select(pair => new RefOption(
                pair.Key,
                Text($"{pair.Value} Name")
                    ?? templates.Items.GetValueOrDefault(pair.Value)?.Name
                    ?? pair.Key
            )),
            RefKind.Trader => Refs.TraderNames.Select(pair => new RefOption(
                pair.Key,
                Text($"{pair.Value} Nickname") ?? pair.Key
            )),
            RefKind.Area => Enum.GetNames<HideoutAreas>()
                .Where(name => name != nameof(HideoutAreas.NotSet))
                .Select(name => new RefOption(name, name)),
            RefKind.HandbookCategory => templates.Handbook.Categories.Select(category =>
            {
                var parent = category.ParentId is { } parentId ? Text(parentId.ToString()) : null;
                return new RefOption(
                    category.Id.ToString(),
                    Text(category.Id.ToString()) ?? category.Id.ToString(),
                    parent ?? ""
                );
            }),
            RefKind.Quest => templates.Quests.Values.Select(quest => new RefOption(
                quest.Id.ToString(),
                Text($"{quest.Id} name") ?? quest.QuestName ?? quest.Id.ToString()
            )),
            RefKind.Map => raid.RaidMaps()
                .Select(map => new RefOption(
                    map.Id,
                    Text($"{map.Base.IdField} Name") ?? map.Base.Name ?? map.Id
                ))
                .Prepend(new RefOption(RaidModule.DefaultMap, "Every other map")),
            _ => [],
        };
    }
}
