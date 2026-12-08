namespace BlockCircuit;

/// <summary>Terrain version 3: broad plains and forests, rare large mountains, lakes, deserts and ore veins.</summary>
public static partial class StreamingTerrainGenerator
{
    public const int SeaLevel = 21;
    /// <summary>Surface height of the flat spawn clearing.</summary>
    public const int SpawnHeight = 24;

    static double SpawnDistance(int x, int z) => Math.Max(Math.Abs(x - 20.5) - 5.5, Math.Abs(z - 21d) - 5);
    static double Smooth(double value)
    {
        double t = Math.Clamp(value, 0, 1);
        return t * t * (3 - 2 * t);
    }
    // A long ramp from the clearing into natural ground avoids walls around spawn.
    static double SpawnBlend3(int x, int z) => Smooth(SpawnDistance(x, z) / 48);

    sealed partial class Field
    {
        int Height3(int x, int z)
        {
            double wx = x + warp.Fractal2(x * .006 + 7, z * .006 - 4, 2) * 24;
            double wz = z + warp.Fractal2(x * .006 - 19, z * .006 + 23, 2) * 24;
            double continent = land.Fractal2(wx * .0065, wz * .0065, 3);
            double hills = land.Fractal2(wx * .022 + 13, wz * .022 - 7, 3);
            double mountain = Smooth((climate.Fractal2(wx * .0045 - 51, wz * .0045 + 63, 2) - .14) / .36);
            double ridge = 1 - Math.Abs(land.Fractal2(wx * .012 + 41, wz * .012 - 29, 3));
            double natural = 25 + continent * 13 + hills * (4 + mountain * 4) + mountain * ridge * ridge * ridge * 30;
            return Math.Clamp((int)Math.Round(SpawnHeight + (natural - SpawnHeight) * SpawnBlend3(x, z)), 8, 58);
        }

        bool Desert(int x, int z) => climate.Fractal2(x * .0045 + 130, z * .0045 - 77, 2) > .3;

        Block Surface3(int x, int z, int height)
        {
            if (SpawnBlend3(x, z) == 0) return Block.Grass;
            if (height <= SeaLevel + 1)
            {
                // Small ragged gravel patches; large flat patches read as rectangles through the water.
                return height < SeaLevel - 2 && climate.Fractal2(x * .13 + 5, z * .13 - 9, 3) > .3 ? Block.Gravel : Block.Sand;
            }
            double jitter = land.Noise2(x * .09, z * .09) * 3;
            if (height + jitter >= 49) return Block.Snow;
            if (height + jitter >= 42) return Block.Stone;
            return Desert(x, z) ? Block.Sand : Block.Grass;
        }

        Block TerrainBlock3(int x, int y, int z, int height, Block surface)
        {
            if (y is < MinimumY or > MaximumY) return Block.Air;
            if (y > height) return y <= SeaLevel ? Block.Water : Block.Air;
            if (y == MinimumY) return Block.Bedrock;
            if (y == height) return surface;
            if (y >= height - 3)
                return surface switch
                {
                    // Sandstone under sand keeps generated beaches and deserts from collapsing into caves.
                    Block.Sand => Block.Sandstone,
                    Block.Snow or Block.Stone or Block.Gravel => Block.Stone,
                    _ => Block.Dirt
                };
            // Lake beds keep a thick roof so still water never hangs next to a cave.
            int roof = height <= SeaLevel + 3 ? Math.Min(height, SeaLevel) - 8 : height - 4;
            if (y >= 3 && y <= roof && SpawnBlend3(x, z) > .05 &&
                Math.Abs(caves.Noise3(x * .09, y * .15, z * .09)) < .11 &&
                Math.Abs(caveDetail.Noise3(x * .1 + 13, y * .13 - 7, z * .1 + 5)) < .27)
                return Block.Air;
            Block? ore = OreVein(x, y, z);
            if (ore is not null) return ore.Value;
            double strata = land.Noise3(x * .07, y * .12, z * .07);
            return y <= 8 ? Block.Deepslate : strata > .45 ? Block.Granite :
                strata < -.45 ? Block.Andesite : strata > .25 && y < 16 ? Block.Tuff : Block.Stone;
        }

        // Each 4x4x4 cell may hold one small vein that never leaves it, so no neighbor lookup is needed.
        Block? OreVein(int x, int y, int z)
        {
            int gx = x >> 2, gy = y >> 2, gz = z >> 2;
            if (land.Unit(gx, gy, gz, 71) >= .22) return null;
            int dx = (x & 3) - 1 - (land.Unit(gx, gy, gz, 72) < .5 ? 0 : 1);
            int dy = (y & 3) - 1 - (land.Unit(gx, gy, gz, 73) < .5 ? 0 : 1);
            int dz = (z & 3) - 1 - (land.Unit(gx, gy, gz, 74) < .5 ? 0 : 1);
            if (dx * dx + dy * dy + dz * dz > 2 || land.Unit(x, y, z, 75) >= .6) return null;
            double kind = land.Unit(gx, gy, gz, 76);
            if (kind < .38) return Block.Coal;
            if (kind < .56) return Block.CopperOre;
            if (kind < .76) return Block.Iron;
            if (y > 24) return Block.Coal;
            if (kind < .82) return Block.LapisOre;
            if (kind < .90) return Block.RedstoneOre;
            if (kind < .95) return Block.GoldOre;
            if (y > 12) return Block.Iron;
            return kind < .98 ? Block.DiamondOre : Block.EmeraldOre;
        }

        // Forests and open plains come from a wide moisture field.
        double TreeDensity(int x, int z) => climate.Fractal2(x * .008 - 211, z * .008 + 97, 2) > .05 ? .72 : .05;
    }
}
