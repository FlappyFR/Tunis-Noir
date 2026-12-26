# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project state

"Tunis Noir" is a realistic third-person game: driving with vehicle damage, pedestrians, weapons and health. Code is in `Assets/Script`, by domain (`Characters`, `Core`, `Glass`, `Interface`, `Traffic`, `Vehicles`, `Weapons`, `Editor`); assets sit in the matching folders (`Assets/Characters`, `Assets/Vehicles`, `Assets/Weapons`...). The remaining template C# is Unity's template tutorial code under `Assets/TutorialInfo/` (safe to delete). The project owner writes in French.

## Engine & key packages

- Unity **6000.6.12f1** (see `ProjectSettings/ProjectVersion.txt`). Installed at `C:\Program Files\Unity\Hub\Editor\6000.6.12f1\Editor\Unity.exe`; other editor versions also exist on this machine, so use this one explicitly.
- **URP** (`com.unity.render-pipelines.universal`) with two quality tiers: `Assets/Settings/PC_RPAsset` / `PC_Renderer` and `Mobile_RPAsset` / `Mobile_Renderer`. Rendering changes may need to be applied to both.
- **New Input System only** (`activeInputHandler: 1`): the legacy `UnityEngine.Input` API will throw at runtime. Use `UnityEngine.InputSystem`; default actions are in `Assets/Settings/InputSystem_Actions.inputactions`.
- uGUI for UI. No test framework package (`com.unity.test-framework`) is installed, so formula and health tests are an editor menu instead: **Tunis Noir > Vérifier les armes et la santé** (`Assets/Script/Editor/TestsArmesEtSante.cs`).

## Weapons and health

- A weapon is a `FicheArme` asset (nine 0-100 notes, magazine, sounds distance) plus a prefab with `ModeleArme`. Every gameplay value is computed by `ConversionStats`; nothing weapon-specific belongs in code. Shared settings: `Assets/Resources/Reglages/ReglagesTir` and `ReglagesSante`.
- Player input is read only by `CommandesArmes`, which gives orders to `InventaireArmes`, `ArmeAFeu`, `PostureTir` and `RoueDesArmes`. `TenueArme` (arm IK) and `AffichageArmes` only display.
- `Sante` is shared by the player, pedestrians, dummies and vehicles; it receives final damage and knows nothing about UI (`BarreDeVie` and `EffetsSante` listen to its events).
- Domain reload is disabled on Play: reset statics with `RuntimeInitializeOnLoadMethod(SubsystemRegistration)`.
- `Assets/Scenes/StandDeTir.unity` is the test range (dummies at 5, 20 and 60 m).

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
