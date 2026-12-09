# Running BlockCircuit releases

`client` is the game, `server` is the windowless dedicated server. Both are JIT builds (self-contained, with the .NET runtime included); there are no AOT builds. No separate .NET install is needed. Each download has a `.sha256` file for verification.

## Windows client

Run `BlockCircuit-client-win-x64.msi`. It installs the game with GLFW, shaderc and the VC++ runtime into `Program Files\BlockCircuit` and adds a Start menu shortcut. An installed game checks the latest release on start. If a newer build exists, the title screen shows **Update to build N**; it downloads the MSI, verifies the SHA-256 and runs the installer. Local builds never update themselves. A Vulkan 1.1 capable GPU or driver is required.

## Linux client

Unzip `BlockCircuit-client-linux-x64-jit.zip`, `chmod +x BlockCircuit-client-linux-x64-jit` and run it. The native `.so` files must stay in the same folder. It needs a Vulkan 1.1 driver and `libx11-6 libxrandr2 libxinerama1 libxcursor1 libxi6`.

## Servers

- Windows: run `BlockCircuit-server-win-x64-jit.exe`. `vcruntime140.dll` is provided if your system lacks it.
- Linux: `chmod +x BlockCircuit-server-linux-x64-jit`, then run it. Keep any native `.so` files next to it.

The built-in recipes are embedded in the executable. If `Assets/recipes.json` exists it takes precedence, and the recipes of the server and of the players that join must match.

```sh
export BLOCKCIRCUIT_SERVER_PASSWORD='choose-a-password'
./BlockCircuit-server-linux-x64-jit --bind 0.0.0.0 --port 25565 --world ./data/world.json --seed 2026
```

The default bind address is `127.0.0.1`. To allow outside connections pass `--bind 0.0.0.0` and open TCP port 25565. On Windows set the password in PowerShell with `$env:BLOCKCIRCUIT_SERVER_PASSWORD='...'`. The server takes at most 8 guests, runs at 20 TPS, saves every 60 seconds while running and once more on Ctrl+C or Linux SIGTERM. Keep and back up the whole data folder, including `.chunks` and related files, not just the JSON at the save path. Do not open the same world in the game and the server at the same time. A failed save ends the process with an error. After a forced kill (SIGKILL), changes since the last save may be lost.

The protocol currently has no encryption or account authentication. Use a trusted connection such as a VPN on the internet. `--help` lists the options, and `--run-seconds 2` checks a finite run.

## GitHub Actions

On a push to `main` or a manual run: regression tests → build the executables → self-test the shipped files → GitHub Release. For pull requests to `main` the same checks and builds run, but no release is published. If any build fails, no release is published. The release attaches the MSI, the Linux client ZIP, the server executables, native dependencies, licenses and checksums directly. Actions passes files between jobs with GitHub artifacts.
