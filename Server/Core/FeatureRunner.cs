using SPTarkov.Common.Models.Logging;
using SPTarkov.Server.Core.Models.Common;
using SPTarkov.Server.Core.Models.Enums.Hideout;

namespace Softcore.Core;

public enum FeatureStatus
{
    Applied,
    Warning,
    Failed,
    Disabled,
}

public sealed record FeatureResult(
    string Module,
    string Feature,
    FeatureStatus Status,
    string? Detail,
    IReadOnlyList<string> Warnings
);

/// <summary>
/// Runs one feature at a time: skips disabled ones, catches exceptions so one broken tweak never stops the rest,
/// and records the outcome for the log and the /softcore page. Data problems inside a feature go through Warn
/// and the resolve helpers, which mark the feature as Warning instead of failing it.
/// </summary>
/// <param name="logger">Null for previews (web pages), which only collect warnings.</param>
public sealed class FeatureRunner(ISptLogger<SoftcoreMod>? logger, bool debug)
{
    private readonly List<FeatureResult> _results = [];
    private List<string>? _warnings;

    public string Module { get; set; } = "";

    public IReadOnlyList<FeatureResult> Results => _results;

    /// <summary>Warnings of the running feature, or of the whole run when used outside Feature (previews).</summary>
    public IReadOnlyList<string> CurrentWarnings => _warnings ?? [];

    /// <summary>Lets helpers that expect a running feature collect warnings outside one (web previews).</summary>
    public void BeginCollecting() => _warnings = [];

    public void Feature(string name, bool enabled, Action apply) =>
        Feature(
            name,
            enabled,
            () =>
            {
                apply();
                return null;
            }
        );

    /// <param name="apply">Returns an optional one-line detail ("47 recipes changed") for the report.</param>
    public void Feature(string name, bool enabled, Func<string?> apply)
    {
        if (!enabled)
        {
            _results.Add(new FeatureResult(Module, name, FeatureStatus.Disabled, null, []));
            return;
        }

        _warnings = [];
        try
        {
            var detail = apply();
            var status = _warnings.Count > 0 ? FeatureStatus.Warning : FeatureStatus.Applied;
            _results.Add(new FeatureResult(Module, name, status, detail, _warnings));
            if (debug)
            {
                logger?.Info(
                    $"[Softcore] {Module}: {name} applied{(detail is null ? "" : $" ({detail})")}"
                );
            }
        }
        catch (Exception exception)
        {
            _results.Add(
                new FeatureResult(Module, name, FeatureStatus.Failed, exception.Message, _warnings)
            );
            logger?.Warning(
                $"[Softcore] {Module}: {name} failed, skipped: {exception.Message}",
                exception
            );
        }
        finally
        {
            _warnings = null;
        }
    }

    /// <summary>Records a data problem for the running feature and logs it.</summary>
    public void Warn(string message)
    {
        logger?.Warning($"[Softcore] {Module}: {message}");
        _warnings?.Add(message);
    }

    public MongoId? Item(string? text, string context)
    {
        if (Refs.TryItem(text, out var id))
        {
            return id;
        }

        Warn($"{context}: unknown item '{text}'");
        return null;
    }

    public MongoId? Class(string? text, string context)
    {
        if (Refs.TryClass(text, out var id))
        {
            return id;
        }

        Warn($"{context}: unknown base class '{text}'");
        return null;
    }

    public MongoId? Trader(string? text, string context)
    {
        if (Refs.TryTrader(text, out var id))
        {
            return id;
        }

        Warn($"{context}: unknown trader '{text}'");
        return null;
    }

    public HideoutAreas? Area(string? text, string context)
    {
        if (Refs.TryArea(text, out var area))
        {
            return area;
        }

        Warn($"{context}: unknown hideout area '{text}'");
        return null;
    }

    /// <summary>Resolves a list of item names, warning about and dropping the unknown ones.</summary>
    public HashSet<MongoId> Items(IEnumerable<string> texts, string context) =>
        texts.Select(text => Item(text, context)).OfType<MongoId>().ToHashSet();

    public HashSet<MongoId> Classes(IEnumerable<string> texts, string context) =>
        texts.Select(text => Class(text, context)).OfType<MongoId>().ToHashSet();
}
