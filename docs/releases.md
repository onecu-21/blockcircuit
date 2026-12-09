# Branches and automatic releases

Development happens on **Developing** and releases come from **main**. `main` stays the GitHub default branch; branch names are case-sensitive.

| Event | Build, check, package | GitHub Release |
|---|---|---|
| Push to Developing | runs | not published |
| Push to main | runs | published after the Linux and Windows checks pass |
| PR to main / Developing | runs | not published |
| Manual Actions run | runs | not published |

The commit pushed to `main` is what gets released. If a build, check or package step fails, nothing is released. Branch protection and approval policy are separate settings that this file does not configure.

## Workflow

Develop on Developing and open a PR to main; merging the PR updates main and releases automatically. To merge locally from a committed state:

```powershell
git switch main
git pull --ff-only origin main
git merge Developing
git push origin main
git switch Developing
```

## Release assets

The tag and title come from the workflow run number: for example tag `main-32-1` and title `BlockCircuit main build 32` (run number 32, attempt 1). It is an automatic build number, separate from any semantic version. The assembly version of CI builds is `0.1.<run number>` (shown as `v0.1.<run number>`), which is also the version of the MSI and what the in-game updater compares.

- `BlockCircuit-client-win-x64.msi` (+ `.sha256`): Windows installer with the single-file client, GLFW, shaderc and the VC++ runtime.
- `BlockCircuit-client-linux-x64-jit.zip` and the loose files it contains (+ `.sha256`).
- `BlockCircuit-server-win-x64-jit.exe`, `BlockCircuit-server-linux-x64-jit` (+ `.sha256`): dedicated servers.
- `LICENSE.txt`, third-party license texts and `RUNNING.md`.

Each matrix job (Linux and Windows, client and server) publishes a single-file self-contained executable, deletes the `Assets` folder next to it and runs the headless test suites against it, which proves that the embedded recipes and fonts work. The Linux client also runs the graphics smoke tests under Xvfb with software Vulkan and the validation layer. The server starts, saves and reloads a world. Only when every job succeeds does the release job publish, and it skips publishing if a newer commit already exists on `main`.

## Local verification

Do the same publish locally:

```powershell
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=false -p:DebugType=None -o dist/publish
```

To build the installer, install WiX (`dotnet tool install --global wix --version 5.0.2`) and run `wix build Installer/BlockCircuit.wxs -d Version=0.1.1 -d SourceDir=dist/publish -arch x64 -o BlockCircuit-client-win-x64.msi` after copying `vcruntime140.dll` into `dist/publish`.

`package.py` and `scripts/package-release.ps1` are older local helpers that make a source ZIP and a Windows ZIP from the committed `HEAD`; the CI release no longer uses them.
