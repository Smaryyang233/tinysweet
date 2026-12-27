# Model Drop-In Conventions (glTFast `.glb`/`.gltf` & `.fbx`)

## Shelter 07 Architectural Slots (`Assets/Models/Shelter07/`)

Place a `.glb`, `.gltf`, or `.fbx` asset whose filename (without extension) matches a `ModelSlot.slotId`, then run **`TinySweet/Models/Scan & Replace Shelter07 Slots`** in Unity:

| `slotId` | Zone | Description |
|---|---|---|
| `gate_07` | North Blast Gate Zone | 07 号重型闸门 (Heavy concrete/steel blast gate) |
| `kitchen_stall` | East Market Stalls Zone | 市集炊事摊位 (Market food/kitchen stall) |
| `supply_crate` | East Market Stalls Zone | 补给箱堆 (Stacked weathered supply crates) |
| `dorm_bunk_locker` | South Dorm 07-B Zone | 宿舍上下铺与储物柜 (Bunk bed & steel locker unit) |
| `diesel_generator` | Utility Alcove | 柴油发电机组 (Industrial diesel generator set) |
| `concrete_barrier` | North Blast Gate Zone | 防护混凝土路障 (Jersey concrete barrier cluster) |
| `settlement_sign_07` | Main Shelter Hall | 第七避难所标识牌 (Weathered shelter signage) |

## Playable Survivor Characters (`Assets/Models/Characters/`)

1. Drop a Humanoid-rigged `.fbx` or `.glb` character asset into `Assets/Models/Characters/`.
2. For `.fbx`, set **Rig -> Animation Type = Humanoid** in the Model Importer.
3. Select the imported asset in Project View and run **`TinySweet/Models/Apply Selected Character Model To Player`** (or call `ThirdPersonController.AttachCharacterModel(instance)` at runtime).
4. `ThirdPersonController` mounts it under `Player/CharacterModelMount`, binds `Assets/Animations/Survivor_Humanoid.controller` (parameters: `Speed`, `IsCrouching`, `IsGrounded`, `IsSprinting`), and hides the fallback silhouette rig.
