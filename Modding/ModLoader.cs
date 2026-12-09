using System.Reflection;
using System.Runtime.Loader;
using System.Text.Json;
using System.Text.Json.Nodes;
using BlockCircuit.Api;

namespace BlockCircuit.Modding;

public sealed record ModMetadata(string Id, string Version, string Name, string Environment,
    IReadOnlyList<string> Main, IReadOnlyList<string> Client, IReadOnlyDictionary<string, string> Depends);

/// <summary>A mod's metadata, its code and its resources (data/ and assets/ paths).</summary>
public sealed record ModCandidate(ModMetadata Metadata, Assembly Code, IReadOnlyDictionary<string, byte[]> Resources);

public sealed record ModLoadResult(GameRegistries Registries, IReadOnlyList<ModMetadata> Loaded, IReadOnlyList<string> Problems);

/// <summary>Loads DLL mods the way Fabric loads jars: each carries fabric.mod.json and is initialized once.
/// Mods are ordinary code with the player's permissions.</summary>
public static class ModLoader
{
    public const string GameId = "blockcircuit", GameVersion = "0.6.0";
    const int MaximumResourceBytes = 1024 * 1024;
    internal static GameRegistries? Registering { get; private set; }
    static IReadOnlyDictionary<string, byte[]> resources = new Dictionary<string, byte[]>();
    /// <summary>Receives problems from listeners at run time.</summary>
    public static Action<string> Report { get; set; } = Console.Error.WriteLine;

    public static ModLoadResult Load(string directory)
    {
        var candidates = new List<ModCandidate>();
        var problems = new List<string>();
        if (Directory.Exists(directory))
            foreach (var file in Directory.EnumerateFiles(directory, "*.dll").Order(StringComparer.OrdinalIgnoreCase))
            {
                try
                {
                    var code = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(file));
                    var found = ReadResources(code);
                    if (!found.TryGetValue("fabric.mod.json", out var json)) { problems.Add($"{Path.GetFileName(file)}: no fabric.mod.json"); continue; }
                    candidates.Add(new(ParseMetadata(System.Text.Encoding.UTF8.GetString(json).TrimStart('﻿')), code, found));
                }
                catch (Exception error) { problems.Add($"{Path.GetFileName(file)}: {error.Message}"); }
            }
        return Initialize(candidates, problems);
    }

    public static ModLoadResult Initialize(IEnumerable<ModCandidate> candidates, List<string>? problems = null)
    {
        problems ??= [];
        var ordered = Resolve(candidates, problems);
        var loaded = new List<ModMetadata>();
        var registries = GameRegistries.Create(target =>
        {
            Registering = target;
            try
            {
                foreach (var mod in ordered)
                {
                    resources = mod.Resources;
                    try
                    {
                        foreach (var type in mod.Metadata.Main) Entrypoint<ModInitializer>(mod, type).OnInitialize();
                        loaded.Add(mod.Metadata);
                    }
                    catch (Exception error) { problems.Add($"{mod.Metadata.Id}: failed to initialize: {error.Message}"); }
                }
                foreach (var mod in ordered.Where(mod => loaded.Contains(mod.Metadata)))
                {
                    try
                    {
                        foreach (var type in mod.Metadata.Client) Entrypoint<ClientModInitializer>(mod, type).OnInitializeClient();
                    }
                    catch (Exception error) { problems.Add($"{mod.Metadata.Id}: client entrypoint failed: {error.Message}"); }
                }
                foreach (var mod in ordered.Where(mod => loaded.Contains(mod.Metadata))) AddRecipes(target, mod, problems);
            }
            finally
            {
                Registering = null;
                resources = new Dictionary<string, byte[]>();
            }
        });
        return new(registries, loaded, problems);
    }

    internal static byte[]? BlockTexture(ContentId id)
    {
        var parts = id.ToString().Split(':', 2);
        return resources.GetValueOrDefault($"assets/{parts[0]}/textures/block/{parts[1]}.png");
    }

    static T Entrypoint<T>(ModCandidate mod, string typeName)
    {
        var type = mod.Code.GetType(typeName) ?? throw new InvalidOperationException($"Missing entrypoint {typeName}.");
        return Activator.CreateInstance(type) is T entrypoint ? entrypoint
            : throw new InvalidOperationException($"{typeName} does not implement {typeof(T).Name}.");
    }

    static Dictionary<string, byte[]> ReadResources(Assembly code)
    {
        var found = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (var name in code.GetManifestResourceNames())
        {
            using var stream = code.GetManifestResourceStream(name);
            if (stream is null || stream.Length > MaximumResourceBytes) continue;
            var data = new byte[stream.Length];
            stream.ReadExactly(data);
            // MSBuild writes backslashes in logical names on Windows.
            found[name.Replace('\\', '/')] = data;
        }
        return found;
    }

    public static ModMetadata ParseMetadata(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.GetProperty("schemaVersion").GetInt32() != 1) throw new InvalidDataException("Unsupported schemaVersion.");
        string id = root.GetProperty("id").GetString() ?? "";
        if (id.Length is < 2 or > 64 || !char.IsAsciiLetterLower(id[0]) || id.Any(c => !(char.IsAsciiLetterLower(c) || char.IsAsciiDigit(c) || c is '-' or '_')))
            throw new InvalidDataException($"Invalid mod id '{id}'.");
        string version = root.GetProperty("version").GetString() ?? "";
        _ = ParseVersion(version);
        string Text(string key, string fallback) => root.TryGetProperty(key, out var value) ? value.GetString() ?? fallback : fallback;
        List<string> Entrypoints(string key) =>
            root.TryGetProperty("entrypoints", out var all) && all.TryGetProperty(key, out var list)
                ? list.EnumerateArray().Select(entry => entry.GetString() ?? "").ToList() : [];
        var depends = new Dictionary<string, string>(StringComparer.Ordinal);
        if (root.TryGetProperty("depends", out var required))
            foreach (var entry in required.EnumerateObject()) depends[entry.Name] = entry.Value.GetString() ?? "*";
        return new(id, version, Text("name", id), Text("environment", "*"), Entrypoints("main"), Entrypoints("client"), depends);
    }

    static Version ParseVersion(string text)
    {
        // Pre-release and build suffixes are ignored when comparing.
        var core = text.Split('-', '+')[0];
        var parts = core.Split('.');
        if (parts.Length is < 1 or > 3 || !parts.All(part => int.TryParse(part, out int number) && number >= 0))
            throw new InvalidDataException($"Invalid version '{text}'.");
        var numbers = parts.Select(int.Parse).Concat([0, 0]).ToArray();
        return new(numbers[0], numbers[1], numbers[2]);
    }

    /// <summary>Space-separated conditions that must all hold: *, 1.2.3, =, &gt;=, &gt;, &lt;=, &lt;.</summary>
    public static bool Satisfies(string version, string predicate)
    {
        var actual = ParseVersion(version);
        return predicate.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(term =>
        {
            if (term == "*") return true;
            string operation = term.StartsWith(">=") || term.StartsWith("<=") ? term[..2] : term[0] is '>' or '<' or '=' ? term[..1] : "";
            int order = actual.CompareTo(ParseVersion(term[operation.Length..]));
            return operation switch { ">=" => order >= 0, "<=" => order <= 0, ">" => order > 0, "<" => order < 0, _ => order == 0 };
        });
    }

    /// <summary>Orders mods after their dependencies and drops those whose requirements cannot be met.</summary>
    static List<ModCandidate> Resolve(IEnumerable<ModCandidate> candidates, List<string> problems)
    {
        var remaining = new List<ModCandidate>();
        foreach (var mod in candidates.Where(mod => mod.Metadata.Environment != "server").OrderBy(mod => mod.Metadata.Id, StringComparer.Ordinal))
            if (mod.Metadata.Id == GameId || remaining.Any(other => other.Metadata.Id == mod.Metadata.Id))
                problems.Add($"{mod.Metadata.Id}: duplicate mod id");
            else remaining.Add(mod);
        var versions = new Dictionary<string, string> { [GameId] = GameVersion };
        var ordered = new List<ModCandidate>();
        bool Met(KeyValuePair<string, string> need)
        {
            try { return versions.TryGetValue(need.Key, out var have) && Satisfies(have, need.Value); }
            catch (InvalidDataException) { return false; }
        }
        while (remaining.FirstOrDefault(mod => mod.Metadata.Depends.All(Met)) is { } next)
        {
            remaining.Remove(next);
            ordered.Add(next);
            versions[next.Metadata.Id] = next.Metadata.Version;
        }
        foreach (var mod in remaining)
            problems.Add($"{mod.Metadata.Id}: needs {string.Join(", ", mod.Metadata.Depends.Where(need => !Met(need)).Select(need => $"{need.Key} {need.Value}"))}");
        return ordered;
    }

    static void AddRecipes(GameRegistries target, ModCandidate mod, List<string> problems)
    {
        foreach (var (path, data) in mod.Resources.OrderBy(entry => entry.Key, StringComparer.Ordinal))
        {
            var parts = path.Split('/');
            if (parts.Length < 4 || parts[0] != "data" || parts[2] != "recipe" || !path.EndsWith(".json")) continue;
            try
            {
                var id = parts[1] + ":" + string.Join('/', parts[3..])[..^5];
                var recipe = ConvertRecipe(id, System.Text.Encoding.UTF8.GetString(data).TrimStart('﻿'));
                RecipeBook.LoadJson(target.Items, "[" + recipe + "]");
                target.Items.ModRecipes.Add(recipe);
            }
            catch (Exception error) { problems.Add($"{mod.Metadata.Id}: recipe {path}: {error.Message}"); }
        }
    }

    /// <summary>Turns a data-pack crafting recipe into the game's recipe entry.</summary>
    public static string ConvertRecipe(string id, string json)
    {
        var source = JsonNode.Parse(json)?.AsObject() ?? throw new InvalidDataException("Empty recipe.");
        string type = source["type"]?.GetValue<string>() ?? "";
        type = type[(type.IndexOf(':') + 1)..];
        static string Item(JsonNode? node) => node switch
        {
            JsonObject value => value["item"]?.GetValue<string>() ?? throw new InvalidDataException("Ingredient needs an item."),
            JsonValue value => value.GetValue<string>(),
            _ => throw new InvalidDataException("Unsupported ingredient.")
        };
        var result = source["result"]?.AsObject() ?? throw new InvalidDataException("Recipe needs a result.");
        var converted = new JsonObject
        {
            ["id"] = id,
            ["result"] = new JsonObject
            {
                ["item"] = (result["id"] ?? result["item"])?.GetValue<string>(),
                ["count"] = result["count"]?.GetValue<int>() ?? 1
            }
        };
        if (type == "crafting_shapeless")
        {
            converted["type"] = "shapeless";
            converted["ingredients"] = new JsonArray(source["ingredients"]!.AsArray().Select(node => (JsonNode?)JsonValue.Create(Item(node))).ToArray());
        }
        else if (type == "crafting_shaped")
        {
            converted["type"] = "shaped";
            converted["pattern"] = source["pattern"]!.DeepClone();
            var key = new JsonObject();
            foreach (var entry in source["key"]!.AsObject()) key[entry.Key] = Item(entry.Value);
            converted["key"] = key;
        }
        else throw new InvalidDataException($"Unsupported recipe type '{type}'.");
        return converted.ToJsonString();
    }
}
