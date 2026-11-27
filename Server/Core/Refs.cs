using System.Reflection;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Enums.Hideout;

namespace Softcore.Core;

/// <summary>
/// Resolves the names used in data files: ItemTpl, BaseClasses and Traders constant names, or 24-character hex ids.
/// The lookups are built once by reflection over SPT's generated constant classes.
/// </summary>
public static class Refs
{
    private static readonly Dictionary<string, MongoId> ItemsByName = ConstantsOf(typeof(ItemTpl));
    private static readonly Dictionary<string, MongoId> ClassesByName = ConstantsOf(
        typeof(BaseClasses)
    );
    private static readonly Dictionary<string, MongoId> TradersByName = ConstantsOf(
        typeof(Traders)
    );
    private static readonly Dictionary<MongoId, string> NamesByItem = Reverse(ItemsByName);
    private static readonly Dictionary<MongoId, string> NamesByClass = Reverse(ClassesByName);
    private static readonly Dictionary<MongoId, string> NamesByTrader = Reverse(TradersByName);

    public static IReadOnlyDictionary<string, MongoId> ItemNames => ItemsByName;
    public static IReadOnlyDictionary<string, MongoId> ClassNames => ClassesByName;
    public static IReadOnlyDictionary<string, MongoId> TraderNames => TradersByName;

    public static bool TryItem(string? text, out MongoId id) =>
        TryResolve(text, ItemsByName, out id);

    public static bool TryClass(string? text, out MongoId id) =>
        TryResolve(text, ClassesByName, out id);

    public static bool TryTrader(string? text, out MongoId id) =>
        TryResolve(text, TradersByName, out id);

    public static bool TryArea(string? text, out HideoutAreas area) =>
        Enum.TryParse(text, ignoreCase: true, out area)
        && Enum.IsDefined(area)
        && area != HideoutAreas.NotSet;

    /// <summary>The ItemTpl name of an item, or its hex id when it has none (modded items).</summary>
    public static string ItemName(MongoId id) =>
        NamesByItem.TryGetValue(id, out var name) ? name : id.ToString();

    public static string ClassName(MongoId id) =>
        NamesByClass.TryGetValue(id, out var name) ? name : id.ToString();

    public static string TraderName(MongoId id) =>
        NamesByTrader.TryGetValue(id, out var name) ? name : id.ToString();

    private static bool TryResolve(string? text, Dictionary<string, MongoId> names, out MongoId id)
    {
        id = MongoId.Empty();
        if (string.IsNullOrWhiteSpace(text))
        {
            return false;
        }

        var trimmed = text.Trim();
        if (names.TryGetValue(trimmed, out id))
        {
            return true;
        }

        if (MongoId.IsValidMongoId(trimmed))
        {
            id = new MongoId(trimmed);
            return true;
        }

        return false;
    }

    private static Dictionary<string, MongoId> ConstantsOf(Type type) =>
        type.GetFields(BindingFlags.Public | BindingFlags.Static)
            .Where(field => field.FieldType == typeof(MongoId))
            .ToDictionary(
                field => field.Name,
                field => (MongoId)field.GetValue(null)!,
                StringComparer.OrdinalIgnoreCase
            );

    private static Dictionary<MongoId, string> Reverse(Dictionary<string, MongoId> names)
    {
        var reverse = new Dictionary<MongoId, string>();
        foreach (var (name, id) in names)
        {
            reverse.TryAdd(id, name);
        }

        return reverse;
    }
}
