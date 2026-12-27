# TinySweet UnityGame (Unity 6.0 LTS URP 3D)

Minimal runnable Unity 6.0 LTS (`6000.0.85f2`) URP 3D client shell consuming `TinySweet.Sim` (`Core.dll`, `netstandard2.1`).

## Scene & Script Inventory

- **Enabled Startup Scene**: `Assets/Scenes/SampleScene.unity` (index `0` in `ProjectSettings/EditorBuildSettings.asset`)
  - `Main Camera` (`UniversalAdditionalCameraData` + `ThirdPersonCamera`)
  - `Directional Light` & `Global Volume` (`Assets/Settings/SampleSceneProfile.asset`)
  - `WorldEnvironment`: `Ground` (`90m x 90m` URP Lit floor with `BoxCollider`), `CentralPlaza`, and `SettlementMarkers` (`Settlement_00_第七避难所` .. `Settlement_11_金合欢营`)
  - `Player`: `CharacterController` + placeholder 3D character rig (`Body`, `Head`, `Visor`, `Backpack`) + `ThirdPersonController`
  - `TinySweetBootstrap`: `SocietyRuntime` + `SettlementOverviewHud`
- **Runtime Scripts (`Assets/Scripts/`)**:
  - `SocietyRuntime.cs` — creates deterministic `World.Create(7301)`, aggregates all 12 settlement summaries & activity counts, tracks nearest/selected settlement marker, exposes simulation advance and save/load round-trip helpers.
  - `SettlementMarker.cs` — 3D marker metadata & highlight pulse via `MaterialPropertyBlock`.
  - `ThirdPersonController.cs` — `CharacterController` grounded movement (`UnityEngine.InputSystem` `Keyboard.current`, camera-relative WASD/Arrows + Shift sprint).
  - `ThirdPersonCamera.cs` — smooth follow orbit camera (`UnityEngine.InputSystem` right-mouse drag + `Q`/`E` yaw, clamped pitch, scroll wheel zoom).
  - `SettlementOverviewHud.cs` — lightweight IMGUI overlay showing day/time, population `1000`, active URP asset, all 12 settlements, and live details for the nearby/selected settlement (requests OS CJK fonts via `Font.CreateDynamicFontFromOSFont` with default font fallback).
- **Editor Scripts (`Assets/Editor/`)**:
  - `SceneBuilder.cs` — `Tools/TinySweet/Rebuild Startup Scene` (idempotently builds URP Lit materials under `Assets/Materials/` and saves `Assets/Scenes/SampleScene.unity`).
  - `CoreSmoke.cs` — `-executeMethod TinySweet.UnityGame.Editor.CoreSmoke.Run` automated Edit Mode + Play Mode batchmode smoke test.
- **URP Settings (`Assets/Settings/` & `ProjectSettings/`)**:
  - `PC_RPAsset.asset` (`UniversalRenderPipelineAsset`) assigned in both `GraphicsSettings.asset` and `QualitySettings.asset` (`PC` quality level active on Standalone).
  - `activeInputHandler: 1` (New Input System, `com.unity.inputsystem 1.20.0`).

## Controls (Play Mode)

- `W A S D` / `Arrow Keys`: Move relative to camera heading
- `Left / Right Shift`: Sprint
- `Right Mouse Drag` or `Q / E`: Orbit camera yaw (right-drag also adjusts clamped pitch)
- `Mouse Scroll Wheel`: Zoom camera distance (`4m`–`18m`)
- `Tab`: Toggle the 12-settlement overview list
- `T` / `Shift + T`: Advance `Core` simulation by `+10` / `+60` minutes

## Reproducible Core DLL Import (D: Drive Only)

Binary managed DLLs in `Assets/Plugins/` (`/Assets/Plugins/*.dll`, `*.dll.meta`, `*.pdb`) are intentionally gitignored; `Assets/Plugins/.gitkeep` preserves the directory. Run `tools/Import-Core.ps1` before opening Unity to build `Core/Core.csproj` (`Release`, `netstandard2.1`) and copy the exact required runtime DLLs:

```powershell
# From the repository root (or pass -CoreProject / -UnityProject explicitly)
.\UnityGame\tools\Import-Core.ps1
```

Exact DLLs imported into `Assets/Plugins/`:
1. `Core.dll` (`netstandard2.1`, Release)
2. `System.Text.Json.dll` (`8.0.6`, `lib/netstandard2.0`)
3. `System.Text.Encodings.Web.dll` (`8.0.0`, `lib/netstandard2.0`)
4. `Microsoft.Bcl.AsyncInterfaces.dll` (`8.0.0`, `lib/netstandard2.1`)
5. `System.Runtime.CompilerServices.Unsafe.dll` (`6.0.0`, `lib/netstandard2.0`)

Unity 6.0 LTS already supplies `System.Buffers`, `System.Memory`, `System.Numerics.Vectors`, and `System.Threading.Tasks.Extensions` in its `.NET Standard 2.1` shims, so those are intentionally not duplicated.

## Batchmode Verification (`6000.0.85f2`)

```powershell
# Set D:-drive caches (keep LOCALAPPDATA/APPDATA unchanged for Unity licensing)
$work = "D:\TinySweet-worktrees\TinySweet\unitygame-core-lts\.work\unity"
$env:TEMP = "$work\temp"; $env:TMP = "$work\temp"; $env:TMPDIR = "$work\temp"
$env:UPM_CACHE_ROOT = "$work\upm"; $env:UPM_NPM_CACHE_PATH = "$work\upm\npm"
$env:UPM_CACHE_PATH = "$work\upm\cache"; $env:UPM_GIT_LFS_CACHE_PATH = "$work\upm\lfs"
$env:UPM_LOG_FILE = "$work\logs\upm.log"; $env:BEE_CACHE_DIRECTORY = "$work\bee"

& "D:\Unity\Editors\6000.0.85f2\Editor\Unity.exe" -batchmode -nographics `
  -projectPath "D:\TinySweet\UnityGame" `
  -executeMethod TinySweet.UnityGame.Editor.CoreSmoke.Run `
  -logFile "$work\logs\unity-core-smoke.log"
```

## Verification Scope

### Verified (Unity `6000.0.85f2` `-batchmode -nographics`)
- Zero C# compiler errors (`error CS`), zero missing script GUIDs, zero missing/error shaders on `Assets/Scenes/SampleScene.unity`.
- Active URP pipeline asset (`PC_RPAsset`, `UniversalRenderPipelineAsset`) in both Edit Mode and Play Mode.
- `Core.dll` loaded as `.NETStandard,Version=v2.1` with SHA-256 matching `Core/bin/Release/netstandard2.1/Core.dll`.
- `World.Create(7301)`: all 12 settlements (`0..11`) populated, total `1000` residents, fixed neighbors `Id 1..6` (`林岚/许禾/周衡/程露/沈青/陈叔`) in settlement `0` (`第七避难所`).
- Play Mode startup: `SocietyRuntime`, `SettlementOverviewHud`, `ThirdPersonController` (`CharacterController`), `ThirdPersonCamera`, and 12 `SettlementMarker` instances initialized with `activeInputHandler: 1` and zero exceptions; simulated third-person walk updates nearby settlement highlight (`第七避难所` -> `白桦港`).
- Simulation advance (`420 -> 480 -> 490`) and `Saves.Save` / `Saves.Load` / `Saves.Digest` round-trip verified in both Edit Mode and Play Mode.

### Unverified
- Interactive GUI Editor / Game View rendering, visual HUD layout & CJK OS font glyph appearance, and manual keyboard/mouse playtest.
- Standalone Player build (Windows/macOS/Linux), IL2CPP scripting backend, and managed code stripping (`link.xml` / reflection preservation for `System.Text.Json`).
- GPU rendering performance, lighting/post-processing visuals, and frame-time profiling.
