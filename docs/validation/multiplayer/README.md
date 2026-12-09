# IP multiplayer validation

2026-11-05 (Asia/Seoul). Run on Windows / .NET SDK 10.0.403 / runtime 10.0.14. The baseline commit is `365e03b0c95ee660c2ba86004edc3eb1c936c6c7` and the local working branch is `feature/inventory-crafting`. Direct IP connection was added at the user's request to the working tree where Phase 05 is implemented. No commit or push was made; work stopped at staging.

## Results

- **651 checks passed each in Debug / Release**, with 0 build warnings and errors. The existing 588 up to Phase 05 were kept and 63 multiplayer checks over real TCP were added.
- **All 10 Release OpenGL modes passed.** The new multiplayer mode ran a real host Game, a guest Game and another TCP guest together.
- Connection is by direct IP / DNS, port and an optional password, with at most 1 host + 8 guests. The real game integration and performance experiments this time used the host and 2 guests.
- The host approves block placing, mining, circuits, slots, crafting and dropping / picking up. Each guest's belongings, crafting inputs and cursor are managed separately, with saving and reconnecting supported.
- Different columns of interest of the host and guests are loaded, and a column a guest left is saved and unloaded. A late join and a reconnect to a saved far position also become ready only after receiving chunks.
- The personal world and position before joining are preserved and restored on leaving. A guest's temporary replica world is never used as a personal save. While sharing, the world tick continues even in the host menu, and a guest does not independently simulate the world / falling blocks.

The main changes are `Multiplayer/NetworkProtocol.cs`, `NetworkTransport.cs`, `NetworkDtos.cs`, `MultiplayerSession.cs`, `Core/GameMultiplayer.cs`, `Core/MultiplayerSmoke.cs` and `World/NetworkWorld.cs`. The existing game loop, input, inventory gestures, crafting, streaming, save replication and CI / validation commands were wired up too. Follow the [usage and API scope](../../multiplayer.md).

## 63 automated checks

They use real loopback TCP and are never completed with a mock network alone.

| Scope | What was verified |
|---|---|
| Transport | split prefix / body, Unicode and Vector3 round trip, EOF, invalid JSON, duplicate fields, over-length, negative sequence, receive queue / connection limits, cancel and socket close |
| Connection | version, content / recipe fingerprint, password, retrying hello in the same batch after a rejection, rejecting a duplicate personal profile, separating the public ID from the private reconnect ID |
| Authority | late join of two real guests, replication of shared edits and circuits, conflicting placement, duplicate requests, rejection by reach / slot, cumulative movement budget |
| Belongings | slot intents, right-drag distribution, Shift moves, personal 2×2 and real crafting table 3×3, crafting-table access rejection, count preservation summed over dropping / delayed pickup and offline profiles |
| Saving | personal save / host belongings preserved, guest save and reconnect, rejecting a bad profile before loading, rejecting the host Pump from a worker thread |
| Streaming | keeping a guest's columns when the host moves away, saving / unloading changed columns on leaving, restoring a marker on reconnect, budgets of 4 resident columns / 2 loads / 1 integration / 1 unload / 2 captures / 2 transfers |

[Debug detailed log](Debug-multiplayer-tests.log), [Release detailed log](Release-multiplayer-tests.log). The logs of the other seven regression modes are kept as well. The real Game integration check was done in a separate native mode.

## Native game integration

Over 31 frames two guests were connected over real TCP and the other avatars, names and shared blocks were drawn. From the real Game input / gesture path of a guest, placing a block, selecting owned logs, moving a crafting input and crafting planks were sent and the host's confirmation was verified. 2 ticks ran while the host menu was open, and after the guest left, the original personal world object, blocks and inventory were confirmed to be the same.

Host GPU mesh allocation 9 / release 9, guest 9 / 9, and 0 GPU buffers after shutdown. The new dedicated window opens only a temporary loopback session and never reads or overwrites existing user saves. It is a short render / lifetime check and not a measurement of real WAN, long-run stability or sustained FPS. [Raw results](multiplayer-smoke-results.json), [run log](Release-multiplayer-smoke-test.log)

![Another player and shared building](multiplayer-world-preview.png)

![Guest inventory and crafting confirmed](multiplayer-inventory-preview.png)

## Real host + two guests CPU / transfer measurement

A 60 Hz driver and 20 TPS were accumulated over real elapsed time. After 250 ms of preparation, 240 frames of changes and 120 idle frames were measured. CPU time includes the world tick, request submission and host / client Pump, and excludes the wait between frames. It includes no file I/O, GPU or WAN latency.

| Item | Change phase | Idle phase |
|---|---:|---:|
| Real elapsed time | 4.0007003 s | 2.0010972 s |
| Ticks | actual 80 = expected 80 | actual 40 = expected 40 |
| Discarded simulation time | 0 s | 0 s |
| CPU P50 / P95 / P99 | 0.2998 / 3.4273 / 6.4130 ms | 0.1537 / 0.3378 / 0.4839 ms |
| Max CPU time | 36.5987 ms | 0.7629 ms |
| Sent / received bytes summed over both guests | 21,647 / 1,313,731 B | 8,636 / 478,720 B |
| Chunk / state messages | 36 / 140 | 0 / 68 |
| Managed allocation of all threads | 56,393,312 B | 20,476,936 B |

All 18 requests, 10 placings / mining and 8 switch actions, were approved, and the real edit counts and the preservation of the other guest's / host's belongings were verified. The observed maximum chunk transfer was 2 per Pump, and the client receive-queue sample was 2 messages · 15,836 B. Unchanged chunks were resent 0 times in the idle phase. State is sent at a 50 ms period normally and additionally after a command is confirmed. The received / sent amounts in the table include the 4-byte prefix and exclude TCP/IP headers. Background border messages can cross the measurement window. All client and listener sockets were closed. [Raw results](multiplayer-session-benchmark-results.json)

In addition, 4096-cell chunks and acknowledgements were really exchanged 200 times after 20 warm-up runs. All were decoded and compared, with 1,683,000 B of application data in total, P50 3.6538 ms / P95 4.3232 ms / P99 4.6509 ms, max 5.6526 ms and 39,055,000 B of managed allocation on all threads. It includes 1 ms owner-thread polling, JSON and scheduling and is not a measurement of the network RTT alone. [Raw results](multiplayer-benchmark-results.json)

The existing mesh, circuit, physics, storage, streaming, falling and inventory benchmarks passed too. The total memory allocation does not prove resident memory or the absence of leaks.

## Implementation limits and unverified scope

- IPv4 / LAN or a direct TCP path that reaches the host is needed. External PCs, the internet / routers and port-forwarding setups were not measured this time. The program never changes the firewall / router automatically.
- Friend invitations, lobbies, dedicated-server services, TLS and host migration do not exist. Closing the host ends the session. The shared password and personal profile are the access / belongings-restoration boundary of this version.
- Movement is shown on the client, and the host checks cumulative movement, load state and sliding collisions. It is not prediction / reconciliation in which the server physically re-simulates every input, nor a professional anti-cheat. The first mining request can be approved after checking reach / block, and later requests are limited by a cooldown.
- There is no PvP, physical collision between avatars or chat. (Skins were added later.) Player overlap is checked for block placing / falling. General entities and pickup throwing physics are later scope.
- Each guest has a default chunk radius of 2 columns (5×5 columns) and at most 128 stored belongings profiles. The protocol limits 8 MiB frames and a 128-message / 16 MiB queue, and a slow / invalid connection is closed.
- Input handling is limited to a global threshold of 64 messages / about 4 ms per Pump, 8 per guest, repeated crafting of 64 per request, and chunks of 2 per guest / 8 in total. It is not a real-time scheduler that forcibly interrupts the completion time of one command.
- This was verified on local Windows. Headless CI for both OS and a Linux native command were added, but remote CI was not run. No new dependency was added. Phase 06 lighting / day-night and later general entities are not marked as done.

## Reproduction

```powershell
./scripts/validate.ps1 -Configuration Debug -OutputDirectory artifacts/multiplayer-debug
./scripts/validate.ps1 -Configuration Release -OutputDirectory artifacts/multiplayer-release -Benchmarks -Graphics
```

Individual runs: `--multiplayer-tests`, `--multiplayer-benchmark`, `--multiplayer-session-benchmark`, `--multiplayer-smoke-test`. Real play is **F8 → HOST WORLD / JOIN BY IP**. The default TCP port is 25565.
