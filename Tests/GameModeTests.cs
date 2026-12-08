using System.Numerics;

namespace BlockCircuit;

/// <summary>Creative, survival and adventure rules, health, and their persistence.</summary>
static class GameModeTests
{
    public static void Run()
    {
        int count = 0;
        void Check(bool condition, string name)
        {
            if (!condition) throw new InvalidOperationException("FAIL: " + name);
            Console.WriteLine("PASS: " + name);
            count++;
        }
        Cell floor = new(5, 1, 5), above = new(5, 2, 5);
        World Make(GameMode mode)
        {
            var made = new World(false) { Mode = mode };
            for (int x = 0; x < 12; x++) for (int z = 0; z < 12; z++) made.Set(new(x, 1, z), Block.Stone);
            made.ClearHistory();
            return made;
        }

        var world = Make(GameMode.Creative);
        Array.Clear(world.Inventory);
        Check(world.Place(above, Block.Glass) && world.Mine(above) && world.Inventory.All(n => n == 0),
            "creative builds without owning blocks and collects nothing");
        world = Make(GameMode.Survival);
        Array.Clear(world.Inventory);
        Check(!world.Place(above, Block.Stone) && world.Mine(floor) && world.Inventory[(int)Block.Stone] == 1 &&
              world.Place(above, Block.Stone) && world.Inventory[(int)Block.Stone] == 0,
            "survival places only what was gathered");
        world = Make(GameMode.Adventure);
        Check(!world.Place(above, Block.Stone) && !world.Mine(floor) && world.Get(floor) == Block.Stone,
            "adventure can neither break nor place blocks");
        Check(!world.CanFly && world.HasHealth && Make(GameMode.Creative).CanFly && !Make(GameMode.Creative).HasHealth && new World(false) is { Mode: GameMode.Sandbox, CanFly: true, InfiniteBlocks: false, HasHealth: false },
            "flight and health follow the mode, and the default keeps the earlier sandbox rules");

        var bag = new PlayerInventory(GameRegistries.Default.Items);
        bag.TryAdd(new(new("blockcircuit:stone"), 5));
        Check(bag.Grant(new("blockcircuit:glass"), 0) && bag.Slots[0]!.Id == new ContentId("blockcircuit:glass") &&
              bag.Available(new("blockcircuit:stone")) == 5, "creative picking keeps the stack it displaces");

        world = Make(GameMode.Survival);
        int Fall(float height)
        {
            var body = new PlayerBody { Position = new(5.5f, 2 + height, 5.5f) };
            var vitals = new Vitals();
            for (int tick = 0; tick < 100; tick++) vitals.Tick(world, Step(body));
            return Vitals.MaximumHealth - vitals.Health;
        }
        PlayerBody Step(PlayerBody body)
        {
            body.Step(world, Vector3.Zero, PhysicsProfile.WalkSpeed, false, 0, .05f);
            return body;
        }
        // Health starts to regenerate within the observed ticks, so allow that one point.
        Check(Fall(3) == 0 && Fall(8) is 4 or 5, "falls beyond three blocks hurt one point per block");

        world.Set(new(5, 2, 5), Block.Water);
        world.Set(new(5, 3, 5), Block.Water);
        world.Set(new(5, 4, 5), Block.Water);
        Check(Fall(10) == 0, "landing in water prevents fall damage");
        var diver = new PlayerBody { Position = new(5.5f, 2, 5.5f) };
        var breath = new Vitals();
        for (int tick = 0; tick < Vitals.MaximumAir; tick++) breath.Tick(world, Step(diver));
        bool held = breath.Health == Vitals.MaximumHealth;
        bool died = false;
        for (int tick = 0; tick < 400 && !died; tick++) died = breath.Tick(world, Step(diver));
        Check(held && died, "breath lasts fifteen seconds and then drowning kills");

        string directory = Path.Combine(Path.GetTempPath(), "blockcircuit-mode-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var library = new WorldLibrary(directory);
            var created = library.Create("Modes", 5, mode: GameMode.Survival);
            created.World.PlayerHealth = 7;
            created.World.Save(library.GetSavePath(created.Entry.Id), created.World.Spawn(), 0, 0);
            var opened = library.Open(created.Entry.Id).World;
            Check(opened.Mode == GameMode.Survival && opened.PlayerHealth == 7 && opened.Inventory.All(n => n == 0),
                "a survival world starts empty and keeps its mode and health across saves");
        }
        finally { Directory.Delete(directory, recursive: true); }
        Console.WriteLine($"Game mode tests passed: {count}");
    }
}
