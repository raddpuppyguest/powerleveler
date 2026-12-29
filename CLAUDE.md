# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

A Dalamud plugin for FINAL FANTASY XIV (originally the `PowerLeveler` template, repurposed here). It follows a
configured player via the [MappingTheRealm](https://github.com/PunishXIV/MappingTheRealm) (PunishXIV) plugin's IPC
and mirrors that player's target onto the local player's own target (target-assist), including a sprint mirror.
There is no standalone business logic to unit test — correctness has to be judged by reading the game/IPC
integration code and, ideally, by loading the plugin in-game alongside MappingTheRealm 2.0+.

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
  `ObjectTable`, `TargetManager`, etc.), owns the `Configuration`, constructs `MappingTheRealmIpc` and
  `FollowManager`, and wires `MainWindow` into a `WindowSystem`. There is a single window — the Plugin Installer's
  Settings button (`OpenConfigUi`), its main-ui button (`OpenMainUi`), and the `/powerleveler` command all just
  toggle `MainWindow`; there is no separate settings window. `Dispose()` must unwind every subscription made in the
  constructor (UI builder events, command handler, framework update hook) — when adding new services/hooks here,
  add the matching teardown.
- `FollowManager` is the only place with per-frame logic, hooked via `Framework.Update`. Each tick it: resolves the
  follow target from `Configuration.FollowTargetId` via `ObjectTable.SearchById`, bails out to `StopMovement()` if
  disabled/missing/invalid (never fights MappingTheRealm with a stale destination), optionally mirrors the target's
  current target onto `TargetManager.Target` (only when the target's target is flagged `InCombat`, so idle
  mousing-over isn't copied), mirrors the Sprint status/action, and otherwise calls
  `mappingTheRealm.PathfindAndMoveTo` on a throttled interval (`MoveRecalcInterval`, 500ms) once outside
  `FollowDistance`.
- `IPC/MappingTheRealmIpc.cs` wraps the MappingTheRealm (PunishXIV) `ICallGateSubscriber` IPC surface, calling its
  native `MappingTheRealm.*` channels (`IsReady`, `IsPathing`, `Stop`, `MoveTo`) rather than the legacy
  `vnavmesh.*`-prefixed compatibility bridge MappingTheRealm also exposes (that bridge only binds when vnavmesh
  itself isn't loaded, so it isn't usable as a reliable always-on integration point). `MoveTo` is async
  (`ICallGateSubscriber<Vector3, bool, Task>`) and, per MappingTheRealm's own semantics, replacing a still-active
  route by calling it again is expected — so `PathfindAndMoveTo` fires it on every throttled tick without awaiting,
  only observing the task to avoid unobserved-task-exception noise. MappingTheRealm may not be installed, so every
  call swallows `IpcError` and degrades to a safe default (`false`/no-op) rather than throwing. Any new
  MappingTheRealm call added here must follow the same defensive pattern, and must stick to primitive/BCL parameter
  types (`Vector3`, `bool`, etc.) — channels that take MappingTheRealm's own custom types (e.g. `MovementOptions`)
  can't be called safely without a binary reference to its assembly, since Dalamud's IPC matches parameter types by
  exact runtime type, not by structural shape.
- `Configuration.cs` is the serialized, persisted plugin config (`IPluginConfiguration`); `Save()` calls
  `Plugin.PluginInterface.SavePluginConfig(this)`. `FollowTargetName` is kept alongside `FollowTargetId` purely so the
  UI can show a label across relogs when the actual game object isn't resolvable.
- `Windows/MainWindow.cs` is a pure ImGui draw method reading/writing `Configuration` directly and calling `Save()`
  on every change — there is no separate view-model layer.
- `PowerLeveler.csproj` uses the `Dalamud.NET.Sdk`; plugin metadata (name, description, tags, repo URL) lives in the
  `<PropertyGroup>` there and is what Dalamud reads for the Plugin Installer listing.
