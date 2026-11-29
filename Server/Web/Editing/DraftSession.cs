using System.Text.Json;
using System.Text.Json.Nodes;
using Softcore.Core;
using SPTarkov.DI.Annotations;

namespace Softcore.Web.Editing;

public sealed record DraftChange(string File, string What, string? Before, string? After);

/// <summary>
/// One file in the editor: the saved version (as on disk when last loaded or saved), the draft the pages edit, and
/// the version the running server loaded at startup. Differences are found by comparing JSON, so any edit counts,
/// however deep in the object.
/// </summary>
public abstract class DraftFile(string key, string title, string relativePath, string page)
{
    public string Key { get; } = key;
    public string Title { get; } = title;
    public string RelativePath { get; } = relativePath;

    /// <summary>Editor page of this file.</summary>
    public string Page { get; } = page;

    /// <summary>The draft object, for editors that work on any file by reflection.</summary>
    public abstract object Draft { get; }

    public abstract bool IsDirty { get; }

    /// <summary>The saved file differs from what the server loaded at startup.</summary>
    public abstract bool NeedsRestart { get; }

    public abstract IEnumerable<DraftChange> Changes();

    public abstract void Discard();

    /// <summary>Reads the file from disk again, dropping the draft.</summary>
    public abstract void Reload(List<string> warnings);

    /// <summary>Writes the draft, unless the file changed on disk since it was loaded. Returns an error or null.</summary>
    public abstract string? Save();
}

public sealed class DraftFile<T> : DraftFile
    where T : class, new()
{
    private readonly SoftcoreFiles _files;
    private readonly JsonNode? _running;
    private readonly Func<T, T, IEnumerable<DraftChange>> _diff;
    private JsonNode? _savedNode;
    private DateTime? _loadedWrite;

    internal DraftFile(
        string key,
        string title,
        string relativePath,
        string page,
        SoftcoreFiles files,
        T running,
        Func<T, T, IEnumerable<DraftChange>> diff,
        List<string> warnings
    )
        : base(key, title, relativePath, page)
    {
        _files = files;
        _running = Node(running);
        _diff = diff;
        Reload(warnings);
    }

    /// <summary>What the pages edit.</summary>
    public T Value { get; private set; } = new();

    /// <summary>The file as last loaded or saved.</summary>
    public T Saved { get; private set; } = new();

    public override object Draft => Value;

    public override bool IsDirty
    {
        get
        {
            lock (DraftSession.SyncRoot)
            {
                return !JsonNode.DeepEquals(Node(Value), _savedNode);
            }
        }
    }

    public override bool NeedsRestart
    {
        get
        {
            lock (DraftSession.SyncRoot)
            {
                return !JsonNode.DeepEquals(_savedNode, _running);
            }
        }
    }

    public override IEnumerable<DraftChange> Changes()
    {
        lock (DraftSession.SyncRoot)
        {
            return IsDirty ? _diff(Saved, Value).ToList() : [];
        }
    }

    public override void Discard()
    {
        lock (DraftSession.SyncRoot)
        {
            Value = _files.Clone(Saved);
        }
    }

    public override void Reload(List<string> warnings)
    {
        lock (DraftSession.SyncRoot)
        {
            _loadedWrite = _files.LastWrite(RelativePath);
            Saved = _files.Load<T>(RelativePath, warnings);
            _savedNode = Node(Saved);
            Value = _files.Clone(Saved);
        }
    }

    public override string? Save()
    {
        lock (DraftSession.SyncRoot)
        {
            if (!IsDirty)
            {
                return null;
            }
            if (_files.LastWrite(RelativePath) != _loadedWrite)
            {
                return $"{RelativePath} changed on disk after the editor loaded it. Reload it (your edits to it are lost) or save it elsewhere first.";
            }
            try
            {
                // The disk write and saved baseline must describe exactly the same immutable snapshot.
                var snapshot = _files.Clone(Value);
                _files.Save(RelativePath, snapshot);
                _loadedWrite = _files.LastWrite(RelativePath);
                Saved = snapshot;
                _savedNode = Node(snapshot);
                return null;
            }
            catch (Exception exception)
                when (exception
                        is IOException
                            or UnauthorizedAccessException
                            or JsonException
                            or InvalidOperationException
                )
            {
                return $"{RelativePath}: {exception.Message}";
            }
        }
    }

    private JsonNode? Node(T value) => JsonSerializer.SerializeToNode(value, _files.JsonOptions);
}

/// <summary>
/// Everything the web editor has open: config.jsonc and every data file, each with its saved and draft version.
/// One instance for the whole server, so unsaved edits survive page reloads and every tab sees the same drafts;
/// they are lost only when saved, discarded or the server stops. Pages edit the drafts in place and call
/// NotifyChanged; the layout shows the unsaved count and saves or discards everything at once.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class DraftSession
{
    /// <summary>Shared by synchronous editor mutations and save snapshots across Blazor circuits.</summary>
    public static Lock SyncRoot { get; } = new();

    public DraftSession(SoftcoreState state, SoftcoreFiles files, SoftcoreWeb web)
    {
        Config = new DraftFile<SoftcoreConfig>(
            "config",
            "Settings",
            SoftcoreFiles.ConfigFile,
            "/softcore/settings",
            files,
            state.Config,
            ConfigChanges,
            LoadWarnings
        );
        Crafts = Data(
            "crafts",
            "Craft changes",
            SoftcoreFiles.CraftsFile,
            "/softcore/crafts",
            state.Crafts
        );
        Recipes = Data(
            "recipes",
            "New recipes",
            SoftcoreFiles.RecipesFile,
            "/softcore/recipes",
            state.Recipes
        );
        Cultist = new DraftFile<CultistData>(
            "cultist",
            "Cultist recipes",
            SoftcoreFiles.CultistFile,
            "/softcore/cultist",
            files,
            state.Cultist,
            (saved, draft) =>
                CultistDiff.Changes("Cultist recipes", saved, draft, files.JsonOptions, web),
            LoadWarnings
        );
        Prices = Data("prices", "Handbook prices", SoftcoreFiles.PricesFile, null, state.Prices);
        Flea = Data("flea", "Flea lists", SoftcoreFiles.FleaFile, null, state.Flea);
        Traders = Data("traders", "Trader data", SoftcoreFiles.TradersFile, null, state.Traders);
        ScavCase = Data(
            "scavcase",
            "Scav case data",
            SoftcoreFiles.ScavCaseFile,
            null,
            state.ScavCase
        );
        Items = Data("items", "Item data", SoftcoreFiles.ItemsFile, null, state.Items);
        Raid = Data("raid", "Co-op extract payments", SoftcoreFiles.RaidFile, null, state.Raid);
        Files = [Config, Crafts, Recipes, Cultist, Prices, Flea, Traders, ScavCase, Items, Raid];

        DraftFile<T> Data<T>(string key, string title, string path, string? page, T running)
            where T : class, new() =>
            new(
                key,
                title,
                path,
                page ?? $"/softcore/data/{key}",
                files,
                running,
                (saved, draft) => DataDiff.Changes(title, saved, draft, files.JsonOptions, web),
                LoadWarnings
            );
    }

    public DraftFile<SoftcoreConfig> Config { get; }
    public DraftFile<CraftData> Crafts { get; }
    public DraftFile<RecipeData> Recipes { get; }
    public DraftFile<CultistData> Cultist { get; }
    public DraftFile<PriceData> Prices { get; }
    public DraftFile<FleaData> Flea { get; }
    public DraftFile<TraderData> Traders { get; }
    public DraftFile<ScavCaseData> ScavCase { get; }
    public DraftFile<ItemData> Items { get; }
    public DraftFile<RaidData> Raid { get; }

    /// <summary>In navigation order.</summary>
    public IReadOnlyList<DraftFile> Files { get; }

    /// <summary>Problems found while reading the files for the editor.</summary>
    public List<string> LoadWarnings { get; } = [];

    /// <summary>The shipped preset, not the C# fallbacks used to read missing keys.</summary>
    public static SoftcoreConfig Defaults { get; } = ReadShippedDefaults();

    private static SoftcoreConfig ReadShippedDefaults()
    {
        using var stream = typeof(DraftSession).Assembly.GetManifestResourceStream("Softcore.ShippedConfig")
            ?? throw new InvalidOperationException("Missing Softcore.ShippedConfig resource.");
        return JsonSerializer.Deserialize<SoftcoreConfig>(stream, new JsonSerializerOptions
        {
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
        }) ?? throw new JsonException("The shipped settings must not be empty.");
    }

    public DraftFile? File(string? key) =>
        Files.FirstOrDefault(file =>
            string.Equals(file.Key, key, StringComparison.OrdinalIgnoreCase)
        );

    public bool IsDirty => Files.Any(file => file.IsDirty);
    public bool NeedsRestart => Files.Any(file => file.NeedsRestart);

    public IReadOnlyList<DraftChange> Changes() =>
        Files.SelectMany(file => file.Changes()).ToList();

    /// <summary>Raised after any edit, save or discard; the layout and the pages re-render on it.</summary>
    public event Action? Changed;

    public void NotifyChanged() => Changed?.Invoke();

    /// <summary>Saves every changed file. Returns the errors of the files that could not be saved.</summary>
    public IReadOnlyList<string> SaveAll()
    {
        var errors = Files.Select(file => file.Save()).OfType<string>().ToList();
        NotifyChanged();
        return errors;
    }

    public void DiscardAll()
    {
        foreach (var file in Files)
        {
            file.Discard();
        }

        NotifyChanged();
    }

    public void ReloadAll()
    {
        LoadWarnings.Clear();
        foreach (var file in Files)
        {
            file.Reload(LoadWarnings);
        }

        NotifyChanged();
    }

    private static IEnumerable<DraftChange> ConfigChanges(
        SoftcoreConfig saved,
        SoftcoreConfig draft
    ) =>
        SettingsCatalog
            .Fields.Where(field => field.Differs(saved, draft))
            .Select(field => new DraftChange(
                "Settings",
                $"{SettingsCatalog.Section(field.Section)?.Title}: {field.FullLabel}",
                field.Format(field.Get(saved)),
                field.Format(field.Get(draft))
            ));
}
