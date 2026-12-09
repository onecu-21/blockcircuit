using BlockCircuit.Api;
using BlockCircuit.Modding;

namespace BlockCircuit;

public static class ModTests
{
    sealed class Throwing : ModInitializer { public void OnInitialize() => throw new InvalidOperationException("boom"); }

    public static void Run(string? exampleDirectory)
    {
        int checks = 0;
        void Check(bool value, string name)
        {
            if (!value) throw new InvalidOperationException("Mod test failed: " + name);
            Console.WriteLine("PASS: " + name);
            checks++;
        }

        var metadata = ModLoader.ParseMetadata("""{"schemaVersion":1,"id":"demo","version":"1.2.0","entrypoints":{"main":["A"]},"depends":{"blockcircuit":">=0.6"}}""");
        Check(metadata is { Id: "demo", Name: "demo", Environment: "*" } && metadata.Main.Single() == "A", "fabric.mod.json is read");
        Check(ModLoader.Satisfies("1.2.0", ">=1.0 <2") && ModLoader.Satisfies("1.2.0-beta", "1.2.0") && !ModLoader.Satisfies("1.2.0", ">1.2"),
            "version predicates are compared by number");

        ModCandidate Mod(string id, string depends, params string[] main) => new(
            ModLoader.ParseMetadata("{\"schemaVersion\":1,\"id\":\"" + id + "\",\"version\":\"1.0.0\",\"depends\":{" + depends + "}}") with { Main = main },
            typeof(ModTests).Assembly, new Dictionary<string, byte[]>());
        var result = ModLoader.Initialize([Mod("later", "\"earlier\":\"*\""), Mod("earlier", ""), Mod("orphan", "\"absent\":\"*\""),
            Mod("broken", "", typeof(Throwing).FullName!), Mod("needsbroken", "\"nothing\":\"*\"")]);
        Check(result.Loaded.Select(m => m.Id).SequenceEqual(["earlier", "later"]), "dependencies load first");
        Check(result.Problems.Count == 3 && result.Problems.Any(p => p.StartsWith("orphan:")) && result.Problems.Any(p => p.StartsWith("broken:")),
            "a missing dependency or a failing mod is reported without stopping the others");
        bool refused = false;
        try { Registry.Register(Registries.ITEM, Identifier.Of("demo", "late"), ItemSettings.Create()); }
        catch (InvalidOperationException) { refused = true; }
        Check(refused, "content cannot be registered after initialization");

        if (exampleDirectory is null) { Console.WriteLine($"Mod tests passed: {checks} (no example mod given)"); return; }
        var mods = ModLoader.Load(exampleDirectory);
        foreach (var problem in mods.Problems) Console.WriteLine(problem);
        Check(mods.Problems.Count == 0 && mods.Loaded.Single().Id == "ruby", "the example mod DLL loads");
        var registries = mods.Registries;
        var block = registries.Blocks.GetBlock(new("ruby:ruby_block"));
        var button = registries.Blocks.GetBlock(new("ruby:ruby_button"));
        Check((int)block == BlockCatalog.Count && registries.Blocks.GetInfo(block).Name == "Ruby Block" &&
              registries.Items.TryGetRuntimeId(new("ruby:ruby"), out _), "its blocks and items are registered");
        Check(RecipeBook.LoadDefault(registries.Items).Count == RecipeBook.LoadDefault(GameRegistries.Default.Items).Count + 2,
            "its data-pack recipes join the recipe book");
        Check(MultiplayerContent.Fingerprint(registries) != MultiplayerContent.Fingerprint(GameRegistries.Default),
            "modded and unmodded games do not connect to each other");

        var world = new World(false, registries: registries);
        var pos = new Cell(5, 5, 5);
        world.Set(pos, button);
        Check(world.Toggle(pos) && world.Get(new(5, 6, 5)) == block, "using the button runs the mod's callback");

        int ticks = 0, broken = 0;
        ServerTickEvents.END_SERVER_TICK.Register(_ => ticks++);
        bool allow = false;
        PlayerBlockBreakEvents.BEFORE.Register((_, _, _) => allow);
        PlayerBlockBreakEvents.AFTER.Register((_, _, _) => broken++);
        world.Tick();
        bool kept = !world.Mine(pos);
        allow = true;
        Check(ticks == 1 && kept && world.Mine(pos) && broken == 1, "tick and block break events fire, and BEFORE can cancel");
        ServerTickEvents.END_SERVER_TICK.Register(_ => throw new InvalidOperationException("bad listener"));
        var reports = new List<string>();
        ModLoader.Report = reports.Add;
        world.Tick();
        world.Tick();
        Check(ticks == 3 && reports.Count == 1, "a failing listener is disabled and the game keeps running");

        var save = Path.Combine(Path.GetTempPath(), "blockcircuit-mod-test-" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            world.Save(save, new(5, 10, 5), 0, 0);
            var without = new World(false);
            without.Load(save);
            without.Save(save, new(5, 10, 5), 0, 0);
            var again = new World(false, registries: registries);
            again.Load(save);
            Check(again.Get(new(5, 6, 5)) == block, "removing a mod and adding it back keeps its blocks");
        }
        finally
        {
            foreach (var file in Directory.GetFiles(Path.GetTempPath(), Path.GetFileName(save) + "*"))
                File.Delete(file);
        }
        Console.WriteLine($"Mod tests passed: {checks}");
    }
}
