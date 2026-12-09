# 20 TPS physics and input — Phase 01

Targets C# / .NET 10. The pre-expansion structure and measurements of Phase 00 are kept in [architecture.md](architecture.md) and the [baseline](baseline/2026-11-04/README.md).

## Time and input contract

The default speed of GameClock and the real Game loop is 20 TPS, exactly 50 ms apart. The internal accumulated time is a double, and physics callbacks receive a fixed float 0.05. Render FPS is chosen from 30 / 60 / 120 / 144 / 240 / unlimited. Input frame time is capped at 250 ms and catch-up at 8 ticks; discarded time is recorded in DroppedSeconds. At the default 20 TPS, 250 ms is 5 ticks. Menus and loading reset the accumulated time and input.

CaptureInput updates mouse yaw / pitch on every render frame. SimulationInput stores the latest movement / held state and a jump press that is kept until the next tick. A brief press-and-release is still consumed once, and holding the key jumps again after landing. A flight gesture queues ToggleFlight and applies it at the start of the next SimulationTick; two queued toggles cancel out. Placing, levers, undo and redo keep the existing action queue.

The eye position and avatar of rendering interpolate previousFeet / currentFeet with clock.Alpha. View rotation is applied immediately each frame. Interpolation has at most one tick of position delay and adds no camera-rotation latency.

## Units and movement profile

PhysicsProfile defines the blocks-per-second API and the 20 Hz constants in one place. The reference version is Minecraft Java 1.21.1. We cross-checked [Mojang's note on the default 20 TPS](https://www.minecraft.net/en-us/article/minecraft-java-edition-1-20-3), the [Fabric Yarn 1.21.1 constants](https://maven.fabricmc.net/docs/yarn-1.21.1%2Bbuild.3/constant-values.html) and the [friction context of the NeoForge 1.21.1 LivingEntity patch](https://raw.githubusercontent.com/neoforged/NeoForge/1.21.1/patches/net/minecraft/world/entity/LivingEntity.java.patch).

| Item | Adopted value | Basis / verification |
|---|---|---|
| Gravity | 0.08 block/tick² = 32 block/s² | Yarn LivingEntity.GRAVITY, unit conversion |
| Initial jump speed | 0.42 block/tick = 8.4 block/s | BlockCircuit profile; verified against an independent numeric trajectory |
| Vertical damping | 0.98/tick | BlockCircuit profile; verified with free-fall / jump trajectories |
| Air horizontal damping | 0.91/tick | horizontal factor in the NeoForge source context |
| Default ground damping | 0.6 × 0.91 = 0.546/tick | computed from Yarn DEFAULT_FRICTION and the factor above |
| Base acceleration | 0.098 block/tick | BlockCircuit profile |
| Normal walking | about 4.31718 block/s | 0.098/(1−0.546)×20; checked as the real steady speed |
| Sprint / sneak | 1.3× / 0.3× walking | about 5.61233 / 1.29515 block/s, checked as real speeds |
| Air acceleration | 0.02 block/tick reference | scaled by the input speed ratio |
| Held-jump retry | 0.5 s | prevents re-setting the jump every tick under a low ceiling |

Default gravity and ground friction were confirmed from the primary sources above. Jump strength, vertical damping and input acceleration are profile values explicitly adopted and tested in this engine; it is not claimed to match the full Java 1.21.1 physics bit for bit. The existing collision half-width 0.29, height 1.75, sneaking height 1.5 and the finite world boundary are kept. Per-material slipperiness and automatic stair climbing are left for later control-feel work.

## Feel

- A sprint jump adds 0.2 block/tick along the movement direction.
- Flight has inertia. It converges to about 10.9 block/s horizontally (2× sprint) and 7.5 block/s vertically, with damping 0.91 horizontally and 0.6/tick vertically. Descending with Shift ends flight when you touch the floor.
- Hitting a wall cancels sprinting.
- Holding right-click places every 0.2 s. Levers and crafting tables react only to a new click.
- Holding left-click while breaking a block mines the next one after 5 ticks. Releasing the button clears the wait.
- Walking bob, a 1.15× sprint field of view, the sneaking eye-height transition, the first-person hand and swing, and mining cracks are display-only (`ViewMotion`). Aiming and physics never read these values.
- Ctrl+S while W is held does not save, because it overlaps with going backward during a Ctrl sprint.

The vertical calculation order of a normal tick is move → remove velocity on collision → gravity → damping.

    position.Y += velocity.Y * 0.05
    velocity.Y = (velocity.Y - 32 * 0.05) * 0.98

On normal ground the input direction is normalized, horizontal speed is accelerated, then movement / damping is applied. When input is released the inertia remains and friction stops you. A collided axis zeroes its horizontal momentum. A teleport clears earlier momentum. A flight toggle keeps the horizontal speed and moves the vertical speed between the flight lift and the fall speed. Sneaking ground movement keeps cliffs and edges safe with the existing support-surface check.

The game always passes 50 ms. If tools or old checks use a longer dt it is split into at most 8 steps and swept collision is kept. For an arbitrarily large dt it does not guarantee the same trajectory as real 50 ms ticks; that path is a compatibility path that prevents wall tunnelling and infinite loops.

## Verification and measurement

The existing 229 checks and the new 20 TPS checks run in Debug / Release. The new checks cover cumulative tick counts over 30 s at 30 / 60 / 144 / 240 FPS, irregular frames, catch-up / pause, per-tick trajectories, jump input between ticks, flight toggles, gravity / friction / speed, and collision / cliffs. The spatial verdict of the existing cliff test is kept and only the observation time needed to fall off after acceleration was extended.

    ./scripts/validate.ps1 -Configuration Debug -OutputDirectory artifacts/phase01-debug
    ./scripts/validate.ps1 -Configuration Release -OutputDirectory artifacts/phase01-release -Benchmarks -Graphics

Verification builds are separated in artifacts/build/<Configuration> to avoid the apphost lock of a running development game. Checks use temporary save files, and graphics modes never save the user's worlds or settings. Remote Linux CI and shipped-build results are not part of this phase's local results.

--physics-benchmark records the CPU time and the current thread's managed allocation for 100,000 ticks of walking / sprinting / wall collision / jumping / sneaking after 10,000 warm-up ticks. The timing includes check / instrumentation cost. P95 / P99 are observations of a single physics call and not render frame times. The final result is in the [Phase 01 validation record](validation/phase01/README.md).

Real play in Phase 04 moves to negative coordinates and beyond 40 blocks within the streaming range, and treats unloaded terrain as a collision boundary. The flight foot height limit is 255, and the limit of 36 in the old finite-world check path is kept for compatibility checks. See [streaming.md](streaming.md) for the details of the limits.

## Water

Water is a block that does not flow. It does not collide, aiming rays pass through it, and it cannot be mined or held as an item. Blocks other than wires and levers can be placed in a water cell, and sand and gravel sink to the bottom. Water does not flow into a dug cell.

When the feet are in water you are swimming: horizontal speed is halved, you sink slowly, and Space makes you rise. Pressing Space against a bank climbs onto it. There is no drowning.
