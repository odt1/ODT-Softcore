using System.Text.Json;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common.Tables;

namespace Softcore.Core;

/// <summary>
/// BSG's flea blacklist: the items vanilla EFT keeps off the flea market (CanSellOnRagfair false). It is read from
/// SPT's own copy of the game data, not from the loaded database, because a mod that unlocks the flea may have
/// changed the flags by the time Softcore runs. 3.11 kept a hardcoded copy from 3.10.2, which went stale with
/// every patch (353 items; 4.1 has 719).
/// </summary>
public static class BsgFleaBlacklist
{
    /// <summary>Where the server loads its database from; the server runs with SPT_Runtime as working directory.</summary>
    public static readonly string VanillaItemsPath = System.IO.Path.Combine(
        "SPT_Data",
        "database",
        "templates",
        "items.json"
    );

    /// <param name="Items">Vanilla flea-banned items plus unsellable mod items, for barter and Fence filters.</param>
    /// <param name="VanillaBanned">Only BSG's bans from the vanilla data, for hardening generated flea offers.</param>
    /// <param name="Unlocked">Vanilla flea-banned items that are already sellable when Softcore loads.</param>
    public sealed record Result(HashSet<MongoId> Items, HashSet<MongoId> VanillaBanned, List<MongoId> Unlocked);

    /// <summary>Null if the vanilla items.json is missing.</summary>
    public static Result? Load(Dictionary<MongoId, TemplateItem> items, string? vanillaItemsPath = null)
    {
        vanillaItemsPath ??= VanillaItemsPath;
        if (!File.Exists(vanillaItemsPath))
        {
            return null;
        }

        var (vanillaItems, vanillaBanned) = ReadVanilla(vanillaItemsPath);
        var banned = new HashSet<MongoId>(vanillaBanned);
        var unlocked = vanillaBanned
            .Where(id => items.GetValueOrDefault(id)?.Properties?.CanSellOnRagfair == true)
            .ToList();

        foreach (var item in items.Values)
        {
            if (
                item.Type == "Item"
                && !vanillaItems.Contains(item.Id)
                && item.Properties?.CanSellOnRagfair != true
            )
            {
                banned.Add(item.Id);
            }
        }

        return new Result(banned, vanillaBanned, unlocked);
    }

    /// <summary>Items in the database as loaded, for when SPT's items.json can't be read.</summary>
    public static HashSet<MongoId> FromDatabase(Dictionary<MongoId, TemplateItem> items) =>
        items
            .Values.Where(item => item.Type == "Item" && item.Properties?.CanSellOnRagfair != true)
            .Select(item => item.Id)
            .ToHashSet();

    private static (HashSet<MongoId> Items, HashSet<MongoId> Banned) ReadVanilla(string path)
    {
        var all = new HashSet<MongoId>();
        var banned = new HashSet<MongoId>();
        using var stream = File.OpenRead(path);
        using var document = JsonDocument.Parse(
            stream,
            new JsonDocumentOptions
            {
                AllowTrailingCommas = true,
                CommentHandling = JsonCommentHandling.Skip,
            }
        );

        foreach (var entry in document.RootElement.EnumerateObject())
        {
            var template = entry.Value;
            if (
                !MongoId.IsValidMongoId(entry.Name)
                || !template.TryGetProperty("_type", out var type)
                || type.GetString() != "Item"
            )
            {
                continue;
            }

            var id = new MongoId(entry.Name);
            all.Add(id);
            var sellable =
                template.TryGetProperty("_props", out var properties)
                && properties.TryGetProperty("CanSellOnRagfair", out var flag)
                && flag.ValueKind == JsonValueKind.True;
            if (!sellable)
            {
                banned.Add(id);
            }
        }

        return (all, banned);
    }
}
