using System.Reflection;
using System.Text.Json;
using SPTarkov.Common.Models.Logging;
using SPTarkov.DI.Annotations;
using SPTarkov.Server.Core.Helpers.Server;
using SPTarkov.Server.Core.Utils;

namespace Softcore.Core;

/// <summary>
/// Finds, reads and writes config.jsonc and data/*.jsonc.
/// Files live next to the dll, unless a Debug build left softcore.devpath there: then they are read from and
/// written to the project folder it names, so web edits land in the repository.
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
    public const string ScavCaseFile = "data/scavcase.jsonc";
    public const string ItemsFile = "data/items.jsonc";

    private const string DevPathFile = "softcore.devpath";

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
        [ScavCaseFile] = "Scav case data (ScavCase section of config.jsonc).",
        [ItemsFile] =
            "Item data (Miscellaneous section, Progression.BiggerStash and Progression.BiggerSecureContainers).",
    };

    private readonly JsonUtil _jsonUtil;
    private readonly ISptLogger<SoftcoreFiles> _logger;
    private readonly JsonSerializerOptions _readOptions;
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

        ModFolder = modHelper.GetAbsolutePathToModFolder(Assembly.GetExecutingAssembly());
        Root = ModFolder;

        var devPathFile = Path.Combine(ModFolder, DevPathFile);
        if (File.Exists(devPathFile))
        {
            var devRoot = File.ReadAllText(devPathFile).Trim();
            if (Directory.Exists(devRoot))
            {
                Root = devRoot;
                IsDevLink = true;
            }
            else
            {
                _logger.Warning(
                    $"[Softcore] {DevPathFile} points to missing folder '{devRoot}', using the mod folder."
                );
            }
        }
    }

    /// <summary>Folder the dll was loaded from.</summary>
    public string ModFolder { get; }

    /// <summary>Folder config.jsonc and data/ are read from and written to.</summary>
    public string Root { get; }

    /// <summary>True when Root is the project folder of a Debug build.</summary>
    public bool IsDevLink { get; }

    public string PathOf(string relativePath) => Path.Combine(Root, relativePath);

    /// <summary>Options files are read with (SPT's, plus trailing commas); also used to copy and compare drafts.</summary>
    public JsonSerializerOptions JsonOptions => _readOptions;

    /// <summary>Last write time of a file, or null when it doesn't exist.</summary>
    public DateTime? LastWrite(string relativePath)
    {
        var path = PathOf(relativePath);
        return File.Exists(path) ? File.GetLastWriteTimeUtc(path) : null;
    }

    /// <summary>A deep copy through JSON, which is also how the editor tells whether two values differ.</summary>
    public T Clone<T>(T value) =>
        JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, _readOptions), _readOptions)!;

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
        state.ScavCase = Load<ScavCaseData>(ScavCaseFile, state.LoadWarnings);
        state.Items = Load<ItemData>(ItemsFile, state.LoadWarnings);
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
