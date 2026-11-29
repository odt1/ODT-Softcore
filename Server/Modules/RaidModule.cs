using Softcore.Core;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Eft.Common;
using SPTarkov.Server.Core.Models.Enums;
using SPTarkov.Server.Core.Models.Spt.Config;
using SPTarkov.Server.Core.Models.Spt.Tables;

namespace Softcore.Modules;

/// <summary>
/// Raid length, trains, paid co-op extracts and extraction timers: location data only. Raid length is applied by
/// SoftcoreRaidTimeLoad before spawn mods read it; the remaining features are applied by SoftcoreRaidLoad after map
/// mods that edit extracts. The client reads the raid time from EscapeTimeLimit, in whole minutes, and an extract's
/// timer from ExfiltrationTime; the PVE and co-op twins are kept in step for SPT and other mods. Scav raids use the
/// same exits plus the scav extracts of AllExtracts, which SPT adds at raid start (LocationLifecycleService.AdjustExtracts).
/// </summary>
[Injectable]
public sealed class RaidModule(
    SoftcoreState state,
    LocationTable locations,
    LocationConfig locationConfig,
    TemplateTable templates
) : ISoftcoreModule
{
    /// <summary>Raid times of a day or more are placeholders: the hideout (99999) and the developer map (60000).</summary>
    private const double PlaceholderMinutes = 24 * 60;

    public const string DefaultMap = "default";

    public string Name => "Raid";

    public bool IsEnabled(SoftcoreConfig config) => config.Raid.Enabled;

    /// <summary>Applies only the raid length, before bot and spawn mods build their time-based schedules.</summary>
    public void ApplyRaidTime(FeatureRunner run)
    {
        var options = state.Config.Raid;
        state.RaidTimeChanges.Clear();
        run.Feature(
            "Raid time",
            options.RaidTimeMultiplier != 1,
            () => StretchRaids(RaidMaps(), options.RaidTimeMultiplier)
        );
    }

    public void Apply(FeatureRunner run)
    {
        var options = state.Config.Raid;
        var maps = RaidMaps();

        // Sorted before anything changes: paid co-op extracts become TransferItem exits, but stay co-op extracts.
        var cars = ExitsOf(maps, exit => exit.PassageRequirement == RequirementState.TransferItem);
        var coops = ExitsOf(maps, exit => exit.PassageRequirement == RequirementState.ScavCooperation);
        var others = ExitsOf(
                maps,
                exit =>
                    exit.PassageRequirement
                        is not (
                            RequirementState.Train
                            or RequirementState.TransferItem
                            or RequirementState.ScavCooperation
                        )
            )
            .Concat(
                maps.SelectMany(map =>
                    (map.Base.SecretExits ?? []).Select(exit => new MapExit(map, exit))
                )
            )
            .Concat(
                maps.SelectMany(map =>
                    (map.Location.AllExtracts ?? [])
                        .Where(exit => string.Equals(exit.Side, "Scav", StringComparison.OrdinalIgnoreCase))
                        .Select(exit => new MapExit(map, exit))
                )
            )
            .ToList();

        run.Feature(
            "Train schedule",
            options.ScaleTrainSchedule && options.RaidTimeMultiplier != 1,
            () => StretchTrains(maps, run)
        );
        run.Feature(
            "Paid co-op extracts",
            options.PaidCoopExtracts,
            () => PayCoops(maps, coops, run)
        );
        run.Feature(
            "Car extract time",
            options.CarExtractTime is not null,
            () => SetTime(cars, options.CarExtractTime!.Value)
        );
        run.Feature(
            "Co-op extract time",
            options.CoopExtractTime is not null,
            () => SetTime(coops, options.CoopExtractTime!.Value)
        );
        run.Feature(
            "Other extract time",
            options.ExtractTime is not null,
            () => SetTime(others, options.ExtractTime!.Value)
        );
    }

    /// <summary>
    /// Maps a raid can happen on, keyed by their lowercase location id ("bigmap", "sandbox_high"). Night Factory and
    /// Labyrinth count although their data says Enabled false; locked maps and placeholder times don't.
    /// </summary>
    public List<RaidMap> RaidMaps() =>
        locations
            .GetDictionary()
            .Values.Where(location =>
                location?.Base is { Locked: not true, EscapeTimeLimit: > 0 and var minutes } map
                && (minutes < PlaceholderMinutes || state.RaidTimeChanges.ContainsKey(map.Id))
            )
            .Select(location => new RaidMap(location.Base.Id.ToLowerInvariant(), location, location.Base))
            .ToList();

    /// <summary>Whether a data-file map name is a raid map ("bigmap", "woods", "Woods", "RezervBase", ...).</summary>
    public RaidMap? Map(List<RaidMap> maps, string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var key = locations.GetMappedKey(name.Trim().ToLowerInvariant());
        return maps.FirstOrDefault(map =>
            string.Equals(map.Id, name.Trim(), StringComparison.OrdinalIgnoreCase)
            || ReferenceEquals(locations.GetDictionary().GetValueOrDefault(key), map.Location)
        );
    }

    private static List<MapExit> ExitsOf(List<RaidMap> maps, Func<Exit, bool> predicate) =>
        maps.SelectMany(map =>
                (map.Base.Exits ?? []).Where(predicate).Select(exit => new MapExit(map, exit))
            )
            .ToList();

    /// <summary>The raid time, the twins nothing reads and the map screen's average raid time, in whole minutes.</summary>
    private string StretchRaids(List<RaidMap> maps, double multiplier)
    {
        var changes = new List<string>();
        foreach (var map in maps)
        {
            var before = map.Base.EscapeTimeLimit!.Value;
            var after = Minutes(before * multiplier);
            map.Base.EscapeTimeLimit = after;
            if (map.Base.EscapeTimeLimitPVE is > 0 and var pve)
            {
                map.Base.EscapeTimeLimitPVE = Minutes(pve * multiplier);
            }
            if (map.Base.EscapeTimeLimitCoop is > 0 and var coop)
            {
                map.Base.EscapeTimeLimitCoop = Minutes(coop * multiplier);
            }
            if (map.Base.AveragePlayTime is > 0 and var average)
            {
                map.Base.AveragePlayTime = Minutes(average * multiplier);
            }

            state.RaidTimeChanges[map.Id] = new(before, after);
            changes.Add($"{map.Id} {before:0.##} → {after}");
        }

        return $"{changes.Count} maps, minutes: {string.Join(", ", changes)}";
    }

    /// <summary>
    /// MinTime and MaxTime of a train are the window its arrival starts in, in seconds of raid time. After that it
    /// takes SPT's observed arrival delay (90 s) to pull in, waits Count seconds and leaves with its ExfiltrationTime
    /// countdown (RaidTimeAdjustmentService.GetExitAdjustments), all of which has to fit into the raid.
    /// </summary>
    private string StretchTrains(List<RaidMap> maps, FeatureRunner run)
    {
        var delay = locationConfig.ScavRaidTimeSettings.Settings.TrainArrivalDelayObservedSeconds;
        var changes = new List<string>();
        foreach (var map in maps)
        {
            var trains = (map.Base.Exits ?? [])
                .Where(exit => exit.PassageRequirement == RequirementState.Train)
                .ToList();
            if (trains.Count == 0 || !state.RaidTimeChanges.TryGetValue(map.Id, out var timing))
            {
                continue;
            }
            if (map.Base.EscapeTimeLimit != timing.After)
            {
                run.Warn(
                    $"{map.Id}: raid time changed after Softcore's raid-time pass (expected {timing.After:0.##} min, found {map.Base.EscapeTimeLimit:0.##} min); train schedules are left alone"
                );
                continue;
            }

            foreach (var train in trains)
            {
                var departure = delay + (train.Count ?? 0) + (train.ExfiltrationTime ?? 0);
                var latest = timing.After * 60 - departure;
                if (latest < 0)
                {
                    run.Warn(
                        $"{map.Id}: {train.Name} needs {departure:0} s from arriving to leaving, more than the {timing.After} min raid; its schedule is left alone"
                    );
                    continue;
                }

                var min = Math.Round((train.MinTime ?? 0) * timing.Ratio);
                var max = Math.Round((train.MaxTime ?? 0) * timing.Ratio);
                if (max > latest)
                {
                    max = latest;
                    min = Math.Min(min, max);
                }

                changes.Add($"{map.Id} {train.MinTime:0}–{train.MaxTime:0} → {min:0}–{max:0} s");
                train.MinTime = train.MinTimePVE = min;
                train.MaxTime = train.MaxTimePVE = max;
            }
        }

        return changes.Count == 0 ? "no trains" : $"arrival: {string.Join(", ", changes)}";
    }

    /// <summary>
    /// A co-op extract becomes what a car extract is: a TransferItem requirement (the item and count to hand over) on a
    /// shared timer, which starts once someone has paid. The game takes the payment from a single stack
    /// (InteractionContextHelper), after scaling the count with Fence's standing, Charisma and the Mark of the Unknown.
    /// </summary>
    private string PayCoops(List<RaidMap> maps, List<MapExit> coops, FeatureRunner run)
    {
        var payments = Payments(maps, run);
        var paid = new Dictionary<string, int>();
        foreach (var (map, exit) in coops)
        {
            if (
                !payments.TryGetValue(map.Id, out var payment)
                && !payments.TryGetValue(DefaultMap, out payment)
            )
            {
                run.Warn(
                    $"{map.Id}: no co-op extract payment for this map and no \"{DefaultMap}\" one; {exit.Name} still needs a scav"
                );
                continue;
            }

            exit.PassageRequirement = RequirementState.TransferItem;
            exit.ExfiltrationType = ExfiltrationType.SharedTimer;
            exit.Id = payment.Item.ToString();
            exit.Count = exit.CountPVE = payment.Count;
            exit.PlayersCount = exit.PlayersCountPVE = 0;
            exit.RequirementTip = "EXFIL_Item";
            paid[map.Id] = paid.GetValueOrDefault(map.Id) + 1;
        }

        var used = payments
            .Where(pair => pair.Key == DefaultMap || paid.ContainsKey(pair.Key))
            .Select(pair => $"{pair.Key}: {pair.Value.Count} {Refs.ItemName(pair.Value.Item)}");
        var withCoops = coops.Select(exit => exit.Map).Distinct().Count();
        return $"{paid.Values.Sum()} extracts on {paid.Count} of {withCoops} maps ({string.Join(", ", used)})";
    }

    /// <summary>The valid payments of raid.jsonc by map id; the first entry of a map wins.</summary>
    private Dictionary<string, (MongoId Item, int Count)> Payments(List<RaidMap> maps, FeatureRunner run)
    {
        var payments = new Dictionary<string, (MongoId Item, int Count)>(StringComparer.OrdinalIgnoreCase);
        foreach (var (entry, index) in state.Raid.CoopPayments.Select((entry, index) => (entry, index)))
        {
            var context = $"CoopPayments[{index}]";
            var mapId = string.Equals(entry.Map?.Trim(), DefaultMap, StringComparison.OrdinalIgnoreCase)
                ? DefaultMap
                : Map(maps, entry.Map)?.Id;
            if (mapId is null)
            {
                run.Warn($"{context}: unknown map '{entry.Map}'");
                continue;
            }
            if (run.Item(entry.Item, context) is not { } item)
            {
                continue;
            }

            var stack = templates.Items.GetValueOrDefault(item)?.Properties?.StackMaxSize ?? 1;
            if (entry.Count < 1 || entry.Count > stack)
            {
                run.Warn(
                    $"{context}: {entry.Count} {entry.Item} can't be paid; the game takes the payment from one stack, and it holds 1 to {stack}"
                );
                continue;
            }
            if (!payments.TryAdd(mapId, (item, entry.Count)))
            {
                run.Warn($"{context}: a second payment for {mapId}, ignored");
            }
        }

        return payments;
    }

    private static string SetTime(List<MapExit> exits, double seconds)
    {
        foreach (var (_, exit) in exits)
        {
            exit.ExfiltrationTime = exit.ExfiltrationTimePVE = seconds;
        }

        return $"{exits.Count} extracts on {exits.Select(exit => exit.Map).Distinct().Count()} maps";
    }

    private static int Minutes(double value) =>
        Math.Max(1, (int)Math.Round(value, MidpointRounding.AwayFromZero));

    /// <summary>A class, not a record: locations are compared by reference, never field by field.</summary>
    public sealed class RaidMap(string id, Location location, LocationBase locationBase)
    {
        public string Id { get; } = id;
        public Location Location { get; } = location;
        public LocationBase Base { get; } = locationBase;
    }

    private readonly record struct MapExit(RaidMap Map, Exit Exit);
}
