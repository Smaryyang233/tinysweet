# TinySweet UnityGame (v0.6.1 — Unity 6.0 LTS Shelter 07)

Unity 6.0 LTS (`6000.0.85f2`) URP 3D post-apocalyptic wasteland client consuming `TinySweet.Sim` (`Core.dll`, `netstandard2.1`), featuring additive multi-scene streaming across 12 settlements, weathered PBR architectural materials, ACES + SSAO + overcast atmospheric fog, a glTFast `.glb`/`.gltf`/`.fbx` model slot pipeline, and a Humanoid Animator locomotion framework.

## Scene Hierarchy & Additive Streaming Architecture

Registered in `ProjectSettings/EditorBuildSettings.asset`:

| Build Index | Scene Asset | Role |
|---|---|---|
| `0` | `Assets/Scenes/WorldMap_Master.unity` | Persistent open-world wasteland master scene (player, camera, overcast lighting, fog, Global Volume `WastelandProfile`, vast weathered terrain, 12 distant settlement survey beacons, `SettlementStreamer`, `SocietyRuntime`, `SettlementOverviewHud`). |
| `1` | `Assets/Scenes/Settlements/Settlement_00_Shelter07.unity` | Additive sub-scene for Settlement `00`「第七避难所」centered at `(0, 0, 0)` with 5 architectural zones (Main Shelter Hall, North Blast Gate, East Market Stalls, South Dorm 07-B, Utility Alcove) and 7 named `ModelSlot` nodes. |
| *(legacy)* | `Assets/Scenes/SampleScene.unity` | Preserved v0.5 reference scene (excluded from Build Settings). |

### `WorldMapCatalog` & `SettlementStreamer`
- **`Assets/Scripts/WorldMapCatalog.cs`** defines all 12 settlements (`00..11`) matching `Core`'s `World.SettlementNames` with large-map wasteland coordinates (`00 第七避难所` at `(0, 0, 0)`, `01..11` spaced `240m`–`745m` across the wasteland), hysteresis radii (`LoadRadius = 140m`, `UnloadRadius = 185m`), and null-safe future sub-scene asset paths (`01..11` empty until authored).
- **`Assets/Scripts/SettlementStreamer.cs`** streams sub-scenes asynchronously via `SceneManager.LoadSceneAsync(path, LoadSceneMode.Additive)` and `UnloadSceneAsync`, preloads Settlement `00` at origin, skips already-open Editor sub-scenes to avoid double-loading, and ignores unbuilt `01..11` scene paths with zero errors.

## glTFast `.glb`/`.gltf` & `.fbx` Model Slot Pipeline

Package: `com.unity.cloud.gltfast` `6.22.0` (`Packages/manifest.json`).

### Shelter 07 Drop-In Slots (`Assets/Models/Shelter07/`)
Every major architectural prop in `Settlement_00_Shelter07.unity` is wrapped in a `ModelSlot` (`PlaceholderRoot` + `CustomModelRoot`):

| `slotId` | Zone | Description |
|---|---|---|
| `gate_07` | North Blast Gate Zone | 07 号重型闸门 (armored sliding blast bulkhead doors) |
| `kitchen_stall` | East Market Stalls Zone | 市集炊事摊位 (market food & stove counter) |
| `supply_crate` | East Market Stalls Zone | 补给箱堆 (stacked wood & metal supply crates + drum) |
| `dorm_bunk_locker` | South Dorm 07-B Zone | 宿舍上下铺与储物柜 (bunk bed & twin steel lockers) |
| `diesel_generator` | Utility Alcove | 柴油发电机组 (industrial diesel generator skid & fuel drum) |
| `concrete_barrier` | North Blast Gate Zone | 防护混凝土路障 (Jersey concrete barrier) |
| `settlement_sign_07` | Main Shelter Hall | 第七避难所标识牌 (shelter hall steel signage) |

**One-click Editor replacement (`Assets/Editor/ModelSlotTool.cs`)**:
1. Drop `<slotId>.glb`, `<slotId>.gltf`, or `<slotId>.fbx` into `Assets/Models/Shelter07/`.
2. Run **`TinySweet/Models/Scan & Replace Shelter07 Slots`** (or **`Replace Selected Slot With Asset...`** / **`Reset Selected Slot To Placeholder`** / **`Reset All Slots`**).
3. `ModelSlot` fits and aligns the imported asset bottom-center to the placeholder bounds, hides placeholder renderers, and optionally preserves solid placeholder colliders. `ModelSlot.LoadRuntimeGltfAsync(uriOrPath)` also exposes a guarded runtime `GLTFast.GltfImport` loader hook.

## Humanoid Skeletal Animation Framework (`Assets/Animations/Survivor_Humanoid.controller`)

- Reproducibly built by `Assets/Editor/AnimatorBuilder.cs` (`TinySweet/Animations/Rebuild Survivor Humanoid Controller`) with zero-warning looping placeholder clips under `Assets/Animations/Clips/`.
- **Parameters**: `Speed` (`Float`), `IsCrouching` (`Bool`), `IsGrounded` (`Bool`), `IsSprinting` (`Bool`).
- **State Machine**:
  - `Locomotion` 1D BlendTree (`Speed`: Idle `0.0` -> Walk `2.4` -> Run `5.5`)
  - `Crouch` 1D BlendTree (`Speed`: CrouchIdle `0.0` -> CrouchWalk `1.4`)
  - Smooth transitions between `Locomotion` and `Crouch` driven by `IsCrouching` (`0.15s`).
- **Character Drop-In (`Assets/Models/Characters/`)**:
  1. Place a Humanoid `.fbx` or `.glb` survivor character into `Assets/Models/Characters/` (set Rig -> `Humanoid` for `.fbx`).
  2. Select the asset in Project View and run **`TinySweet/Models/Apply Selected Character Model To Player`** (or call `ThirdPersonController.AttachCharacterModel(instance)` at runtime).
  3. Mounts under `Player/CharacterModelMount`, checks `Animator.isHuman`, assigns `Survivor_Humanoid.controller` if unset, hides `FallbackRig`, and keeps the `CharacterController` capsule consistent.

## Realistic Wasteland Rendering (`WastelandProfile`, SSAO, PBR Textures)

- **Post-Processing (`Assets/Settings/WastelandProfile.asset`)**: Assigned to `Global Volume` in `WorldMap_Master.unity` (with `Main Camera` `UniversalAdditionalCameraData.renderPostProcessing = true`):
  - `Tonemapping`: `ACES`
  - `ColorAdjustments`: `postExposure = -0.15`, `contrast = +16`, `saturation = -22`, cool overcast tint
  - `Vignette`: `intensity = 0.32`, `smoothness = 0.45`
  - `Bloom`: `threshold = 1.15`, `intensity = 0.18` (practical tungsten lamps only)
- **SSAO (`Assets/Settings/PC_Renderer.asset`)**: `ScreenSpaceAmbientOcclusion` enabled (`m_Active: 1`, `Intensity = 0.65`, `Radius = 0.45`, `DirectLightingStrength = 0.25`).
- **Atmosphere & Lighting**: `RenderSettings.fog = true` (`ExponentialSquared`, density `0.0085`, cool overcast grey), trilight overcast ambient, cool soft-shadow directional skylight contrasted against warm tungsten practical point lights inside Shelter 07.
- **Procedural Weathered PBR Sets (`Assets/Editor/WastelandTextureGenerator.cs`)**: Deterministic `256x256` seamless PNG Albedo + Normal + Metallic/Smoothness masks under `Assets/Textures/Wasteland/` driving URP Lit materials under `Assets/Materials/Wasteland/` (`Mat_ConcreteWall`, `Mat_ConcreteFloor`, `Mat_ShelterTile`, `Mat_RustedSteel`, `Mat_BlastGate`, `Mat_WastelandGround`, `Mat_WornTarp`, `Mat_AgedWood`, `Mat_HazardCurb`, `Mat_LampEmissive`, plus muted survivor fallback rig materials).

## Controls (Play Mode — New Input System `activeInputHandler: 1`)

- `W A S D` / `Arrow Keys`: Camera-relative movement (`2.4 m/s` walk)
- `Left / Right Shift`: Sprint (`5.5 m/s`)
- `C` (toggle) or `Left / Right Ctrl` (hold): Crouch (`1.4 m/s`, capsule height `1.8m` -> `1.2m`)
- `Right Mouse Drag` or `Q / R`: Orbit camera yaw (right-drag adjusts clamped pitch)
- `Mouse Scroll Wheel`: Zoom camera (`2.4m`–`16m`)
- `E` near the east kitchen counter (x ≈ 10, z ≈ 4) opens the market. Buy parts, repair the stove for 林岚, buy greens and water, cook, wait for the evening market and deliver stew. Use the same page for 许禾's delivery commission, supply orders and sales to 陈叔.
- `E` near the south 07-B entrance (x = −2, z ≈ −9) or bunk enters the room. Click items to store or recover them. Reserve a stew for board or sleep until 07:00 and check the latest 40 ledger entries.
- `Tab` cycles through market, home, residents, journal and the 12 settlements, then closes the panel. Click a tab to switch directly. `Esc` closes the panel and leaves the room. Movement and orbit inputs are suspended while reading.
- Browse all 1,000 residents in pages of 20. Inside Shelter 07, ask about market or distant news, or select one eligible lost item before asking. Only Core journal entries appear in the personal journal. The settlement descriptions and sample rumors from `Assets/StreamingAssets/lore/settlements-12.json` are separate from the simulation.
- `T` / `Shift + T` advance Core by 10 / 60 minutes when panels are closed. Use the time buttons inside a panel.
- `F5` saves the Core world to `Application.persistentDataPath/shelter07.json`. `F9` uses Core's v4 migration and v5 loader with automatic `.bak` recovery. Loading a room save returns to the bunk. The Unity camera and outdoor transform are local presentation state.

## Reproducible Core DLL Import (`Assets/Plugins/TinySweetCore/`, D: Drive Only)

Managed DLLs in `Assets/Plugins/TinySweetCore/` (`/Assets/Plugins/TinySweetCore/*.dll`, `*.dll.meta`, `*.pdb`) are gitignored; `.gitkeep` preserves the directory. Run `tools/Import-Core.ps1` before opening Unity:

```powershell
.\UnityGame\tools\Import-Core.ps1
```

The script builds `Core/Core.csproj` (`Release`, `netstandard2.1`), cleans any stale legacy v0.5 DLLs from `Assets/Plugins/` root, resolves dependency versions from `Core/obj/project.assets.json` (with pinned fallbacks), and copies the exact 5 runtime DLLs into `Assets/Plugins/TinySweetCore/`:
1. `Core.dll` (`netstandard2.1`, Release)
2. `System.Text.Json.dll` (`8.0.6`, `lib/netstandard2.0`)
3. `System.Text.Encodings.Web.dll` (`8.0.0`, `lib/netstandard2.0`)
4. `Microsoft.Bcl.AsyncInterfaces.dll` (`8.0.0`, `lib/netstandard2.1`)
5. `System.Runtime.CompilerServices.Unsafe.dll` (`6.0.0`, `lib/netstandard2.0`)

## Batchmode Rebuild & Verification (`6000.0.85f2`, D: Drive Caches)

```powershell
$work = "D:\TinySweet-worktrees\TinySweet\v061-unity-shelter-gameplay\.work\unity"
$env:TEMP = "$work\temp"; $env:TMP = "$work\temp"; $env:TMPDIR = "$work\temp"
$env:UPM_CACHE_ROOT = "$work\upm"; $env:UPM_NPM_CACHE_PATH = "$work\upm\npm"
$env:UPM_CACHE_PATH = "$work\upm\cache"; $env:UPM_GIT_LFS_CACHE_PATH = "$work\upm\lfs"
$env:UPM_LOG_FILE = "$work\logs\upm.log"; $env:BEE_CACHE_DIRECTORY = "$work\bee"

# Rebuild PBR textures, materials, Animator, WastelandProfile, SSAO, and both scenes
Start-Process -Wait -PassThru -FilePath "D:\Unity\Editors\6000.0.85f2\Editor\Unity.exe" -ArgumentList @(
  "-batchmode","-nographics","-quit",
  "-projectPath","`"D:\TinySweet\UnityGame`"",
  "-executeMethod","TinySweet.UnityGame.Editor.SceneBuilder.BuildAndSaveStartupScene",
  "-logFile","`"$work\logs\unity-scene-build.log`""
)

# Run EditMode + PlayMode smoke verification (writes temp saves under project Temp/TinySweetSmoke-* and deletes in finally)
Start-Process -Wait -PassThru -FilePath "D:\Unity\Editors\6000.0.85f2\Editor\Unity.exe" -ArgumentList @(
  "-batchmode","-nographics",
  "-projectPath","`"D:\TinySweet\UnityGame`"",
  "-executeMethod","TinySweet.UnityGame.Editor.CoreSmoke.Run",
  "-logFile","`"$work\logs\unity-core-smoke.log`""
)
```

## Verification Scope

### Verified (`.NET` + Unity `6000.0.85f2` `-batchmode -nographics`)
- `Core` dual-target build (`net8.0` + `netstandard2.1`, 0 warnings / 0 errors), `Tests` (`net8.0` and `netstandard2.1` compat host: `204 PASS`, identical digest, including `Expedition.Loot` null/wrong-length regression tests), and `Game` build (0 warnings / 0 errors).
- `Assets/Plugins/TinySweetCore/` holds exact 5 DLLs with `Core.dll` SHA-256 matching `Core/bin/Release/netstandard2.1/Core.dll`, and zero leftover DLLs in `Assets/Plugins/` root.
- `com.unity.cloud.gltfast` `6.22.0` resolves via UPM (D: cache), compiles with zero `error CS` / `warning CS`, and `GLTFast.GltfImport` instantiates cleanly.
- `EditorBuildSettings`: index `0` = `WorldMap_Master.unity`, index `1` = `Settlement_00_Shelter07.unity`.
- `SettlementStreamer` additively loads `Settlement_00_Shelter07` in Play Mode (`streamedScenes=2`), exposing all 7 `ModelSlot` nodes (`gate_07`, `kitchen_stall`, `supply_crate`, `dorm_bunk_locker`, `diesel_generator`, `concrete_barrier`, `settlement_sign_07`) with zero missing scripts and zero error shaders.
- `PC_RPAsset` active in EditMode & PlayMode, `ScreenSpaceAmbientOcclusion` active on `PC_Renderer.asset`, `WastelandProfile` active on Global Volume (`Tonemapping=ACES`, desaturated `ColorAdjustments`, `Vignette`, `Bloom`), and `RenderSettings.fog == true`.
- `ThirdPersonController` wired with `CharacterModelMount` and `Survivor_Humanoid.controller` (`Speed`, `IsCrouching`, `IsGrounded`, `IsSprinting`), verified across walk, sprint, crouch (`1.20m`), and stand (`1.80m`) in Play Mode with zero Animator warnings.
- `World.Create(7301)` 12 settlements = `1000` residents, Id `1..6` in settlement `0`, advance (`420 -> 480 -> 490`) and save/load round-trip under project `Temp/TinySweetSmoke-*` cleaned up in `finally`; `SettlementOverviewHud` clean init & `OnDestroy()` lifecycle.

- The streamed Shelter 07 scene binds the kitchen, dorm doorway and bunk via `ShelterInterior`. Play Mode smoke queues keyboard events for E, W, Q, T, F5 and F9, then exercises the same HUD actions as the buttons. It checks proximity, pointer and control restoration, the market loop and six shifts, room fees with and without board, locker access, the 40-entry cap, the resident directory and per-item inquiry isolation, full lore, save digest equality, backup recovery and v4 migration.

### Unverified
- Interactive GUI Editor / Game View visual appearance, lighting/post-processing aesthetics, and shader rendering on a live GPU.
- Importing and visually inspecting real high-poly external `.glb`/`.fbx` architectural assets and real Humanoid character models through `ModelSlotTool`.
- Visual HUD layout & OS CJK font rendering (`Microsoft YaHei UI` / fallback glyphs) and manual keyboard/mouse playtest.
- Standalone Player build (Windows/macOS/Linux), IL2CPP scripting backend, managed code stripping (`link.xml` for `System.Text.Json`), and GPU frame-time profiling.
