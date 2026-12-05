# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project state

"Tunis Noir" is a Unity project that is currently an **empty template** (initial commit: "projet Unity vide"). There is no game code yet: `Assets/Script`, `Assets/Prefabs`, `Assets/Models` and `Assets/Materials` are empty folders reserved for future work. The only C# is Unity's template tutorial code under `Assets/TutorialInfo/` (safe to delete). The project owner writes in French.

## Engine & key packages

- Unity **6000.6.12f1** (see `ProjectSettings/ProjectVersion.txt`). Installed at `C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe`; other editor versions also exist on this machine, so use this one explicitly.
- **URP** (`com.unity.render-pipelines.universal`) with two quality tiers: `Assets/Settings/PC_RPAsset` / `PC_Renderer` and `Mobile_RPAsset` / `Mobile_Renderer`. Rendering changes may need to be applied to both.
- **New Input System only** (`activeInputHandler: 1`): the legacy `UnityEngine.Input` API will throw at runtime. Use `UnityEngine.InputSystem`; default actions are in `Assets/InputSystem_Actions.inputactions`.
- uGUI for UI. No test framework package (`com.unity.test-framework`) is installed, so there are no tests yet.

## Building / running

There is no build script. Work is done in the Unity Editor; the only scene in build settings is `Assets/Scenes/SampleScene.unity`. Compile-check / batch build from the command line (the editor must not already have the project open):

```
"C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe" -batchmode -quit -projectPath . -logFile -
```

If the test framework is added later, run tests with `-runTests -testPlatform EditMode|PlayMode -testResults results.xml` (add `-testFilter <name>` for a single test; omit `-quit`).

## Repository conventions

- `*.csproj`, `*.sln`, `*.slnx`, `Library/`, `Temp/`, `Logs/`, `UserSettings/` are generated and git-ignored; do not edit or commit them.
- Every file/folder under `Assets/` needs its `.meta` file committed alongside it. When creating, moving or deleting assets outside the Editor, keep the `.meta` in sync (moving a file without its `.meta` breaks GUID references in scenes/prefabs).
- Scenes, prefabs and `.asset` files are YAML; prefer editing them through the Editor rather than by hand.
