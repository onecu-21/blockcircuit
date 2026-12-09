# Graphics and natural terrain

> Historical note: this file was written when the game rendered with OpenGL (raylib) and the world was a finite 40×28×40 area. The renderer is now Vulkan and terrain streams without a fixed boundary; the shading and terrain-generation ideas below still describe the current design. See [docs/streaming.md](docs/streaming.md) and [docs/architecture.md](docs/architecture.md) for the current structure.

## Screen

- The face normal of each cube is derived from screen-space derivatives of the world position, and shading follows the sun direction.
- Warm direct light and cool ambient light are combined, and the brightness of glowing lamps and decor is kept.
- Fog blends into the horizon color with view distance. The sky follows the camera's look up and down, and the sun is drawn in the same light direction.
- The existing texture atlas, greedy merging and GPU buffer cache are kept. Wires and levers use the existing separate geometry rendering.
- There are no shadow maps or global illumination. Glass uses the existing per-chunk sorting, so overlapping transparent faces have ordering limits.

## Terrain

The natural terrain uses seed-based smooth value noise implemented without any external library.

1. The large height variation comes from several normalized octaves of fBm.
2. A separate noise warps the sample coordinates (domain warping).
3. A ridge pattern and a low-frequency mountain strength are combined to separate plains from mountains.
4. Elevation, surrounding slope and humidity choose grass, stone, snow, sand and moss surfaces.
5. The intersection of two 3D noises and a low-frequency spatial pattern make underground passages and rooms.
6. Oak, birch and spruce are planted according to ground slope and humidity, keeping spacing between trees.

Bedrock, cave ceilings, the start position and the support of the example circuit are protected, and the area around the start is smoothly flattened. Water, rivers and erosion simulation were not part of this version (water and lakes were added later). The world size at the time was 40×28×40.

## Seed and saving

The game's default natural terrain seed is 2026. `new World(seed: 2026, legacyTerrain: false)` creates natural terrain, while `new World()` keeps the old generation for regression checks.

Optional `Seed` and `TerrainVersion` metadata were added to the v2 save; the actual block snapshot is the source of truth. Existing v1/v2 files load as they are. Creating a new world with F6 backed up the current session separately and then replaced the save atomically, keeping the in-memory world if it failed.

## Verification

Along with the existing block, chunk, circuit and physics checks, tests cover seed reproducibility, seeds at both ends of the integer range, bedrock, cave ceilings, tree support, the start position, circuits, save metadata and the new-world backup. GitHub Actions builds and runs the headless checks on Linux and Windows, and runs native graphics checks under Xvfb on Linux.

`--terrain-smoke-test` renders natural terrain for 30 frames and saves `terrain-preview.png`; it never reads or modifies a player's save.

At the time of writing, 189 headless checks on each of Windows and Linux and 9 integrated gameplay checks on a real GPU passed. In the GPU check, 118 of 125 frames were still frames with no mesh rebuild or upload, and all GPU buffers were released at shutdown.

## References

- [Red Blob Games: Making maps with noise functions](https://www.redblobgames.com/maps/terrain-from-noise/) — multi-frequency noise, ridges, surface and vegetation distribution.
- [FastNoiseLite documentation](https://github.com/Auburn/FastNoiseLite/wiki/Documentation) — seeds, fBm octaves and amplitude, domain warping.
- [raylib fog shader example](https://github.com/raysan5/raylib/blob/master/examples/shaders/resources/shaders/glsl330/fog.fs) — distance-based fog and surface color blending.

Design concepts from these sources were used; no FastNoiseLite code was included and no package dependency was added.
