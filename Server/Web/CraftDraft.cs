using Softcore.Core;
using SPTarkov.Server.Core.Models.Eft.Hideout;
using SPTarkov.Server.Core.Models.Enums.Hideout;

namespace Softcore.Web;

/// <summary>Editable form of a CraftChange: dictionaries become row lists, which Blazor binds more easily.</summary>
public sealed class CraftDraft
{
    public required string Recipe { get; init; }
    public required string Product { get; init; }
    public string? Note { get; set; }
    public int? Count { get; set; }
    public double? Time { get; set; }
    public int? AreaLevel { get; set; }
    public int? AllCounts { get; set; }
    public List<NeedRow> Need { get; } = [];
    public List<SwapRow> Swap { get; } = [];
    public List<RequirementData> Add { get; } = [];
    public bool ReplaceRequirements { get; set; }
    public List<RequirementData> Requirements { get; } = [];

    public static CraftDraft From(HideoutProduction vanilla, CraftChange? change)
    {
        var draft = new CraftDraft
        {
            Recipe = vanilla.Id.ToString(),
            Product = Refs.ItemName(vanilla.EndProduct),
            Note = change?.Note,
            Count = change?.Count,
            Time = change?.Time,
            AreaLevel = change?.AreaLevel,
            AllCounts = change?.AllCounts,
            ReplaceRequirements = change?.Requirements is not null,
        };
        draft.Need.AddRange(
            (change?.Need ?? []).Select(pair => new NeedRow { Item = pair.Key, Count = pair.Value })
        );
        draft.Swap.AddRange(
            (change?.Swap ?? []).Select(pair => new SwapRow { From = pair.Key, To = pair.Value })
        );
        draft.Add.AddRange((change?.Add ?? []).Select(Copy));
        draft.Requirements.AddRange(
            (change?.Requirements ?? ToData(vanilla.Requirements ?? [])).Select(Copy)
        );
        return draft;
    }

    /// <summary>The CraftChange to store, or null when the draft changes nothing.</summary>
    public CraftChange? ToChange()
    {
        var change = new CraftChange
        {
            Recipe = Recipe,
            Product = Product,
            Note = string.IsNullOrWhiteSpace(Note) ? null : Note,
            Count = Count,
            Time = Time,
            AreaLevel = AreaLevel,
            AllCounts = AllCounts,
            Need =
                Need.Count == 0
                    ? null
                    : Need.Where(row => !string.IsNullOrWhiteSpace(row.Item))
                        .GroupBy(row => row.Item!)
                        .ToDictionary(group => group.Key, group => group.Last().Count),
            Swap =
                Swap.Count == 0
                    ? null
                    : Swap.Where(row =>
                            !string.IsNullOrWhiteSpace(row.From)
                            && !string.IsNullOrWhiteSpace(row.To)
                        )
                        .GroupBy(row => row.From!)
                        .ToDictionary(group => group.Key, group => group.Last().To!),
            Add = Add.Count == 0 ? null : Add.Select(Copy).ToList(),
            Requirements = ReplaceRequirements ? Requirements.Select(Copy).ToList() : null,
        };

        var empty =
            change.Note is null
            && change.Count is null
            && change.Time is null
            && change.AreaLevel is null
            && change.AllCounts is null
            && change.Need is null
            && change.Swap is null
            && change.Add is null
            && change.Requirements is null;
        return empty ? null : change;
    }

    private static RequirementData Copy(RequirementData data) =>
        new()
        {
            Item = data.Item,
            Tool = data.Tool,
            Resource = data.Resource,
            Area = data.Area,
            Count = data.Count,
            Level = data.Level,
            Quest = data.Quest,
            Native = data.Native is { } native
                ? native with
                {
                    GameVersions = native.GameVersions is null ? null : [.. native.GameVersions],
                }
                : null,
        };

    /// <summary>Preserves every native field, including resource costs and types without a custom editor.</summary>
    public static List<RequirementData> ToData(IEnumerable<Requirement> requirements) =>
        requirements
            .Select(requirement =>
            {
                var data = new RequirementData
                {
                    Native = requirement with
                    {
                        GameVersions = requirement.GameVersions is null
                            ? null
                            : [.. requirement.GameVersions],
                    },
                };
                switch (requirement.Type)
                {
                    case "Item" when requirement.TemplateId is { } item:
                        data.Item = Refs.ItemName(item);
                        data.Count = requirement.Count;
                        break;
                    case "Tool" when requirement.TemplateId is { } tool:
                        data.Tool = Refs.ItemName(tool);
                        break;
                    case "Resource" when requirement.TemplateId is { } resource:
                        data.Resource = Refs.ItemName(resource);
                        data.Count = requirement.Resource;
                        break;
                    case "Area":
                        data.Area = ((HideoutAreas)(requirement.AreaType ?? 0)).ToString();
                        data.Level = requirement.RequiredLevel;
                        break;
                    case "QuestComplete" when requirement.QuestId is { } quest:
                        data.Quest = quest.ToString();
                        break;
                }
                return data;
            })
            .ToList();
}

public sealed class NeedRow
{
    public string? Item { get; set; }
    public int Count { get; set; } = 1;
}

public sealed class SwapRow
{
    public string? From { get; set; }
    public string? To { get; set; }
}
