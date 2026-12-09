# Direct-IP multiplayer

A direct connection feature for the same version, added on top of the Phase 05 inventory and crafting. It uses .NET 10 TCP with no external library. The host owns the saving and simulation of the current world, and guests show a separate replica of the world.

## Hosting and joining

1. The host opens the world to share and presses **F8**.
2. Enter a name, a port (default **25565**) and, if needed, a shared password, and choose **HOST**.
3. A guest enters the host IP or DNS name, the same port and password and a name in the title **Multiplayer** or in a personal world's **F8**, and chooses **JOIN BY IP**. Joining from the title does not require opening a personal world first.
4. To test with a second launch on the same PC use `127.0.0.1` as the address. If different PCs are on the same LAN use the host PC's LAN address.
5. To end joining choose **LEAVE** in F8. When the host quits, the guest connection ends too.

A name is printable ASCII of at most 24 characters. Hosting keeps the current world, and before joining, the existing personal world is saved and flushed. The personal world is not changed until the connection and initial sync complete. On failure or cancel the personal world stays as it is, and after joining from a personal world and then using LEAVE the original world object, position and view are restored. If you joined from the title, you return to the title after LEAVE or when the connection ends. Back / Esc during connecting cancels the pending request, and when the host connection drops the reason is shown in the title's connection panel. Disconnect in the Esc menu returns to the title and saves the original personal world first if there was one. A guest's replica world is never used for personal saving. Follow the [start-up UX flow and validation](startup-ux.md).

While joined, saving / loading the personal world and creating a new world are blocked. The host can save, but loading / switching to a new world while sharing is blocked. The Esc or F8 screens do not stop the shared simulation. An inventory window stops your own movement, while the host's 20 TPS world calculation continues.

A TCP path that reaches the host PC is required. For internet access the user must configure that port in the network / router. The program does not change firewall or router settings. Friend invitations, lobbies, account services, NAT relays and TLS were not implemented. (A basic windowless dedicated server was added later; see [RELEASE-RUNNING.md](RELEASE-RUNNING.md).) The shared password is an access restriction of this version and does not replace an encrypted authentication system.

## Synchronization and authority

On connect the protocol version and the registered content / recipe fingerprint are compared. A client that does not match is rejected before the world is replaced. The TCP receive / send tasks handle only bytes and JSON, and real world, inventory and circuit changes and GPU work are done on the existing owner thread.

A guest's block placing, mining and lever actions are sent to the host as commands. The host checks position, reach, load state, items / slots and counts, and sends the result. Slot moves, splits, drags, Shift moves, crafting and dropping are also sent as intents rather than as replacement inventory JSON. A monotonically increasing request number prevents a command that was already processed from running twice.

Each player has their own inventory, crafting input and cursor and never changes another player's belongings. The host's player records are saved under a hash of the personal connection profile. The client profile is kept in the local `multiplayer-profile.json` and separated from the public avatar ID. A new profile receives the starting materials of the old sandbox, and reconnecting with the same profile restores the belongings the host saved. At most 128 profiles are kept per world.

The shared world sends per-chunk data and an explicit deleted state, so a player who joins late also receives modified blocks. Player position / view, circuit power, falling blocks and dropped pickups are updated. A client never independently finalizes gravity, crafting or chunk saving. Player movement is shown on the client and the host limits the finite range, movement speed and collisions. It is not complete server physics prediction / reconciliation or a professional anti-cheat system.

Streaming takes the host's surroundings and the guests' positions of interest into account. A guest's load radius is limited to the smaller of the host radius and a radius of 2 chunks (at most 5×5 columns). The budgets for generating, integrating and saving new columns and for GPU upload keep the existing streaming contract.

## Network resource limits

The wire format is a 4-byte big-endian JSON body length followed by UTF-8 `{Type,Sequence,Data}`.

| Item | Limit / behavior |
|---|---|
| One frame | at most 8 MiB; the body is allocated after the length is checked |
| Send / receive queue per connection | at most 128 messages and 16 MiB each |
| Simultaneous connections | up to 8 guests besides the host; extra connections are refused |
| Connect wait | at most 10 s, with cancellation |
| Invalid input | incomplete / duplicate fields, invalid JSON, negative numbers and over-long values are rejected and that connection is closed |
| Slow connection | the connection is closed when the queue budget is exceeded; the world thread never waits to send |
| Shutdown | socket closing, cancellation and completion of background tasks are observed |

Even if a TCP message arrives in several pieces, only complete frames are published. If a client resends a past command, inventory or world changes are not applied again. Ownership of saving and replication is divided so a failed connection never overwrites an existing personal save.

## Checks and measurements

`--multiplayer-tests` uses real loopback TCP and host / guest sessions with no external service. It checks frame splitting, Unicode / Vector3, invalid frames, queue / connection limits, cancel / discard, initial and late joins of the host and two guests, approving and rejecting changes, duplicate requests, inventory separation, reconnecting and save preservation. It also covers server-verified 3×3 crafting and crafting-table access, retrying after an invalid handshake in a single batch, the cumulative movement budget of consecutive small position packets, and saving, unloading and reconnecting of columns remote players are interested in.

`--multiplayer-benchmark` actually exchanges 4096-cell chunks and acknowledgements 200 times after 20 warm-up runs and verifies the data on both sides. It reports loopback elapsed time and managed allocation including JSON, task scheduling and 1 ms owner polling. Do not read it as WAN latency, real play FPS, or GPU / resident memory measurements.

The validation record and the local / unverified scope follow the separate result report. Do not claim that different PCs / routers on the internet or remote CI were verified from local loopback results alone.

Undo / redo is supported in single-player. In multiplayer it is not used so that it cannot conflict with other guests' edits and counts, and the existing edit history is cleared when a session switches.

## Skins

A guest can optionally include their skin PNG (64×64 or 64×32, at most 48 KB) in `hello`. The host checks the PNG header and size and passes it to the other players once each in a `skin` message. Skins are not saved in the world.

## Chat and commands

Press **T** (or **/**) in the game to open the chat box, **Enter** to send, **Esc** to cancel, and **Up / Down** to recall earlier lines. Plain text is relayed to everyone as `<Name> text`. A line that starts with `/` is a command. Guests send the line to the host, which runs it and answers only that guest; chat is limited to 256 characters (control characters are dropped) and to one line every 0.4 s per guest.

| Command | Who | What it does |
|---|---|---|
| `/help`, `/list` | everyone | Lists the commands the sender may use, or the players online. |
| `/say <text>` | everyone | Broadcasts a message (the same as plain chat from a guest; shown as `[Name]` for the host and `[Server]` for the console). |
| `/spawn` | everyone | Sends yourself to the world spawn. |
| `/spawn <player>` | host / console | Sends another player to spawn. |
| `/tp [player] <x y z>` or `/tp [player] <player>` | host / console | Teleports a player to coordinates or to another player. |
| `/give [player] <item> [count]` | host / console | Adds items (`stone`, `blockcircuit:stone`, or the display name with `_` or spaces); count 1-9999. The player's bag must have room. |
| `/kick <player>` | host / console | Disconnects a guest with the reason "Kicked by the host." |
| `/stop` | host / console | Stops hosting (in the game) or saves and stops a dedicated server. |

The host and the dedicated-server console have full authority; guests can use only `/help`, `/list`, `/say` and `/spawn` for themselves, so a shared password never grants cheating. A player is the host's own character when `[player]` is left out, and the console must always name a player. Names that contain spaces work. In a singleplayer world the same commands run locally (`/tp` and `/give` act on you).

The **dedicated server** reads commands from its standard input, with or without the leading slash (`list`, `say hello`, `tp Amy 10 64 10`, `give Amy stone 64`, `kick Amy`, `stop`), and prints chat and replies to its console. Under systemd, send them with a FIFO or run the server in a terminal multiplexer; Ctrl+C / SIGTERM still saves and stops.

The wire protocol version is now **3** (a `chat` message in both directions), so a client and a server must come from the same release.
