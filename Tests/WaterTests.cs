using System.Numerics;

namespace BlockCircuit;

/// <summary>Still water: not solid, not an item, replaceable, and swimmable.</summary>
static class WaterTests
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

        var world = Pool(out var water);
        Check(!world.Solid(water) && !world.Mine(water) && !world.Place(new(12, 5, 12), Block.Water),
            "water is not solid and can be neither mined nor placed");
        var hit = world.Raycast(new Vector3(water.X + .5f, 6.5f, water.Z + .5f), -Vector3.UnitY, 8);
        Check(hit is { } found && found.Hit.Y == 1, "aiming passes through water to the block below");
        Check(!world.Place(water, Block.Wire) && world.Place(water, Block.Stone) && world.Get(water) == Block.Stone &&
              world.Undo() && world.Get(water) == Block.Water, "solid blocks replace water, wires cannot, and undo restores it");

        world.Set(new(8, 6, 8), Block.Sand);
        for (int tick = 0; tick < 100; tick++) world.Tick();
        Check(world.Get(new(8, 2, 8)) == Block.Sand && world.Get(new(8, 3, 8)) == Block.Water,
            "sand sinks through water and settles on the bottom");

        world = Pool(out _);
        var body = new PlayerBody { Position = new(10.5f, 2, 10.5f) };
        for (int tick = 0; tick < 5; tick++) body.Step(world, default, PhysicsProfile.WalkSpeed, false, 0, .05f);
        float resting = body.Position.Y;
        for (int tick = 0; tick < 10; tick++) body.Step(world, default, PhysicsProfile.WalkSpeed, true, 0, .05f);
        Check(body.Swimming && body.Position.Y > resting + 1, "holding jump rises through water");

        // The bank top is one block above the water surface.
        for (int tick = 0; tick < 100; tick++) body.Step(world, Vector3.UnitX, PhysicsProfile.WalkSpeed, true, 0, .05f);
        Check(body.Position.X > 13 && body.Position.Y >= 5 && !body.Swimming, "swimming against a bank climbs out of the pool");

        var older = World.CreateStreaming(2026);
        older.GenerationVersion = StreamingTerrainGenerator.PreviousVersion;
        string directory = Path.Combine(Path.GetTempPath(), "blockcircuit-water-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string path = Path.Combine(directory, "world.json");
            older.Set(new(1, 5, 1), Block.Water);
            older.Save(path, older.Spawn(), 0, 0);
            var loaded = World.CreateStreaming(1);
            loaded.Load(path);
            Check(loaded.GenerationVersion == StreamingTerrainGenerator.PreviousVersion && loaded.Spawn().Y < 11,
                "an earlier world keeps its terrain generator and spawn height");
        }
        finally { Directory.Delete(directory, recursive: true); }
        Console.WriteLine($"Water tests passed: {count}");
    }

    // A three-deep pool from x/z 6 to 12 with a floor at y 1 and banks reaching y 4.
    static World Pool(out Cell water)
    {
        var world = new World(false);
        for (int x = 4; x <= 20; x++)
        for (int z = 4; z <= 16; z++)
        {
            world.Set(new(x, 1, z), Block.Stone);
            bool pool = x is >= 6 and <= 12 && z is >= 6 and <= 12;
            for (int y = 2; y <= 4; y++) world.Set(new(x, y, z), pool ? y <= 3 ? Block.Water : Block.Air : Block.Stone);
        }
        water = new(9, 3, 9);
        world.ClearHistory();
        return world;
    }
}
