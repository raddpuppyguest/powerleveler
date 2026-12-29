# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

A Dalamud plugin for FINAL FANTASY XIV (originally the `PowerLeveler` template, repurposed here). It follows a
configured player via vnavmesh and mirrors that player's target onto the local player's own target (target-assist),
including a sprint mirror. There is no standalone business logic to unit test — correctness has to be judged by
reading the game/IPC integration code and, ideally, by loading the plugin in-game.

## Build

- Requires the .NET 8 SDK (CI uses .NET 10 SDK) and a Dalamud dev install.
- Dalamud must be present at the default XIVLauncher dev hooks path, or `DALAMUD_HOME` must point at it, before the
  project will resolve its Dalamud/ImGui/FFXIVClientStructs references.
- Build: `dotnet build --configuration Release` (or open `PowerLeveler.slnx` in Visual Studio/Rider). Debug output
  goes to `PowerLeveler/bin/x64/Debug/PowerLeveler.dll`, Release to `PowerLeveler/bin/x64/Release/PowerLeveler/`.
- There is no test suite; CI (`.github/workflows/pr-build.yml`) only downloads a Dalamud distrib and runs
  `dotnet build` against it.
- To actually exercise behavior, load the built DLL as a Dev Plugin in-game (`/xlsettings` → Experimental → Dev
  Plugin Locations, then `/xlplugins` → Dev Tools → Installed Dev Plugins) and drive it with `/powerleveler`.

## Architecture

- `Plugin.cs` is the composition root: it resolves Dalamud `[PluginService]` statics (`ClientState`, `Framework`,
  `ObjectTable`, `TargetManager`, etc.), owns the `Configuration`, constructs `VnavmeshIpc` and `FollowManager`, and
  wires the two ImGui windows (`MainWindow` for the main toggle/target UI, `ConfigWindow` for settings) into a
  `WindowSystem`. `Dispose()` must unwind every subscription made in the constructor (UI builder events, command
  handler, framework update hook) — when adding new services/hooks here, add the matching teardown.
- `FollowManager` is the only place with per-frame logic, hooked via `Framework.Update`. Each tick it: resolves the
  follow target from `Configuration.FollowTargetId` via `ObjectTable.SearchById`, bails out to `StopMovement()` if
  disabled/missing/invalid (never fights vnavmesh with a stale destination), optionally mirrors the target's current
  target onto `TargetManager.Target` (only when the target's target is flagged `InCombat`, so idle mousing-over isn't
  copied), mirrors the Sprint status/action, and otherwise calls `vnavmesh.PathfindAndMoveTo` on a throttled interval
  (`MoveRecalcInterval`, 500ms) once outside `FollowDistance`.
- `IPC/VnavmeshIpc.cs` wraps the vnavmesh (puni.sh) `ICallGateSubscriber` IPC surface. vnavmesh may not be installed,
  so every call swallows `IpcError` and degrades to a safe default (`false`/no-op) rather than throwing. Any new
  vnavmesh call added here must follow the same defensive pattern.
- `Configuration.cs` is the serialized, persisted plugin config (`IPluginConfiguration`); `Save()` calls
  `Plugin.PluginInterface.SavePluginConfig(this)`. `FollowTargetName` is kept alongside `FollowTargetId` purely so the
  UI can show a label across relogs when the actual game object isn't resolvable.
- `Windows/MainWindow.cs` and `Windows/ConfigWindow.cs` are pure ImGui draw methods reading/writing `Configuration`
  directly and calling `Save()` on every change — there is no separate view-model layer.
- `PowerLeveler.csproj` uses the `Dalamud.NET.Sdk`; plugin metadata (name, description, tags, repo URL) lives in the
  `<PropertyGroup>` there and is what Dalamud reads for the Plugin Installer listing.
