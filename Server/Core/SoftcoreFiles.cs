using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Utils;

namespace Softcore.Core;

/// <summary>
/// Reads and writes config.jsonc and data/*.jsonc in the mod's own folder, next to the dll.
/// </summary>
[Injectable(InjectionType.Singleton)]
public sealed class SoftcoreFiles
{
    public const string ConfigFile = "config.jsonc";
    public const string PricesFile = "data/prices.jsonc";
    public const string FleaFile = "data/flea.jsonc";
    public const string TradersFile = "data/traders.jsonc";
    public const string CraftsFile = "data/crafts.jsonc";
    public const string RecipesFile = "data/recipes.jsonc";
    public const string CultistFile = "data/cultist.jsonc";
    public const string ScavCaseFile = "data/scavcase.jsonc";
    public const string ItemsFile = "data/items.jsonc";
    public const string RaidFile = "data/raid.jsonc";

    /// <summary>First line of each data file; the web editor writes it back on save.</summary>
    private static readonly Dictionary<string, string> Headers = new()
    {
        [PricesFile] = "Handbook price overrides (Economy.HandbookPriceFixes).",
        [FleaFile] = "Flea market lists (Flea section of config.jsonc).",
        [TradersFile] = "Trader data (Traders section of config.jsonc).",
        [CraftsFile] =
            "Changes to vanilla recipes (Crafting.CraftChanges). See README for the order operations run in.",
        [RecipesFile] =
            "Recipes Softcore adds (Crafting.NewRecipes; group \"containers\" belongs to Progression.ProgressiveSecureContainers).",
        [CultistFile] =
            "Cultist circle direct rewards Softcore changes, removes or adds (Hideout.CultistRecipes). See README.",
        [ScavCaseFile] = "Scav case data (ScavCase section of config.jsonc).",
        [ItemsFile] =
            "Item data (Miscellaneous section, Progression.BiggerStash and Progression.BiggerSecureContainers).",
        [RaidFile] = "Raid data (Raid section of config.jsonc).",
    };

    private readonly JsonUtil _jsonUtil;
    private readonly ISptLogger<SoftcoreFiles> _logger;
    private readonly JsonSerializerOptions _readOptions;
    private readonly JsonSerializerOptions _cloneOptions;
    private readonly Lock _writeLock = new();

    public SoftcoreFiles(ModHelper modHelper, JsonUtil jsonUtil, ISptLogger<SoftcoreFiles> logger)
    {
        _jsonUtil = jsonUtil;
        _logger = logger;

        // SPT's options (converters, comments) plus trailing commas, which hand-edited JSONC tends to have.
        _readOptions = new JsonSerializerOptions(JsonUtil.JsonSerializerOptionsNoIndent!)
        {
            AllowTrailingCommas = true,
        };
        // SPT's options leave nulls out when writing, so a copy would get a property's C# default instead of an
        // explicit null: a nullable setting with a non-null default (ExamineTime 0.2) could never be saved as vanilla.
        _cloneOptions = new JsonSerializerOptions(_readOptions)
        {
            DefaultIgnoreCondition = JsonIgnoreCondition.Never,
        };

        Root = modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());
    }

    /// <summary>The folder the dll was loaded from; config.jsonc and data/ are read from and written to it.</summary>
    public string Root { get; }

    public string PathOf(string relativePath) => Path.Combine(Root, relativePath);

    /// <summary>Options files are read with (SPT's, plus trailing commas); also used to copy and compare drafts.</summary>
    public JsonSerializerOptions JsonOptions => _readOptions;

    /// <summary>Last write time of a file, or null when it doesn't exist.</summary>
    public DateTime? LastWrite(string relativePath)
    {
        var path = PathOf(relativePath);
        return File.Exists(path) ? File.GetLastWriteTimeUtc(path) : null;
    }

    /// <summary>A deep copy through JSON, which is also how the editor tells whether two values differ. Keeps nulls.</summary>
    public T Clone<T>(T value) =>
        JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, _cloneOptions), _cloneOptions)!;

    public void LoadAll(SoftcoreState state)
    {
        state.LoadWarnings.Clear();
        if (!File.Exists(PathOf(ConfigFile)))
        {
            try
            {
                Save(ConfigFile, new SoftcoreConfig());
                _logger.Info(
                    $"[Softcore] Created {ConfigFile} with the default settings in {Root}."
                );
            }
            catch (Exception exception)
                when (exception is IOException or UnauthorizedAccessException)
            {
                Report(state.LoadWarnings, $"Could not create {ConfigFile}: {exception.Message}");
            }
        }

        state.Config = Load<SoftcoreConfig>(ConfigFile, state.LoadWarnings);
        state.Prices = Load<PriceData>(PricesFile, state.LoadWarnings);
        state.Flea = Load<FleaData>(FleaFile, state.LoadWarnings);
        state.Traders = Load<TraderData>(TradersFile, state.LoadWarnings);
        state.Crafts = Load<CraftData>(CraftsFile, state.LoadWarnings);
        state.Recipes = Load<RecipeData>(RecipesFile, state.LoadWarnings);
        state.Cultist = Load<CultistData>(CultistFile, state.LoadWarnings);
        state.ScavCase = Load<ScavCaseData>(ScavCaseFile, state.LoadWarnings);
        state.Items = Load<ItemData>(ItemsFile, state.LoadWarnings);
        state.Raid = Load<RaidData>(RaidFile, state.LoadWarnings);
    }

    /// <summary>Reads a file; invalid settings disable Softcore, while missing/broken data yields empty data.</summary>
    public T Load<T>(string relativePath, List<string> warnings)
        where T : new()
    {
        var path = PathOf(relativePath);
        try
        {
            var value =
                JsonSerializer.Deserialize<T>(File.ReadAllText(path), _readOptions)
                ?? throw new JsonException("The root object must not be null.");
            if (
                value is SoftcoreConfig config
                && config.ValidationErrors() is { Count: > 0 } errors
            )
            {
                throw new JsonException(string.Join("; ", errors));
            }

            return value;
        }
        catch (Exception exception)
            when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            var fallback = new T();
            var action = "using empty data";
            if (fallback is SoftcoreConfig config)
            {
                config.General.Enabled = false;
                action = "Softcore is disabled; the existing file is unchanged";
            }
            Report(warnings, $"{relativePath} could not be read ({exception.Message}); {action}.");
            return fallback;
        }
    }

    /// <summary>Writes and flushes a complete replacement before atomically replacing the file and its .bak.</summary>
    public void Save<T>(string relativePath, T value)
    {
        // Serialization and validation must succeed before the destination or its backup is touched.
        if (
            value is SoftcoreConfig settings
            && settings.ValidationErrors() is { Count: > 0 } errors
        )
        {
            throw new JsonException(string.Join("; ", errors));
        }
        var text = value is SoftcoreConfig config
            ? ConfigWriter.Write(config, JsonUtil.JsonSerializerOptionsNoIndent!)
            : (
                Headers.TryGetValue(relativePath, out var header)
                    ? $"// {header}{Environment.NewLine}"
                    : ""
            )
                + _jsonUtil.Serialize(value, indented: true)
                + Environment.NewLine;

        lock (_writeLock)
        {
            var path = PathOf(relativePath);
            var directory = Path.GetDirectoryName(path)!;
            Directory.CreateDirectory(directory);
            var temporary = Path.Combine(
                directory,
                $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp"
            );
            try
            {
                using (
                    var stream = new FileStream(
                        temporary,
                        FileMode.CreateNew,
                        FileAccess.Write,
                        FileShare.None
                    )
                )
                {
                    using (
                        var writer = new StreamWriter(
                            stream,
                            new System.Text.UTF8Encoding(false),
                            leaveOpen: true
                        )
                    )
                    {
                        writer.Write(text);
                        writer.Flush();
                    }
                    stream.Flush(flushToDisk: true);
                }

                if (File.Exists(path))
                {
                    File.Replace(temporary, path, path + ".bak");
                }
                else
                {
                    File.Move(temporary, path);
                }
            }
            finally
            {
                if (File.Exists(temporary))
                {
                    File.Delete(temporary);
                }
            }
        }
    }

    private void Report(List<string> warnings, string message)
    {
        warnings.Add(message);
        _logger.Warning($"[Softcore] {message}");
    }
}
