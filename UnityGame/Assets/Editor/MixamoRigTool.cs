using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TinySweet.UnityGame.Editor
{
    /// <summary>
    /// One-click importer for Adobe Mixamo rigged Humanoid character + animation FBX clips.
    /// Drop rigged character FBX + Idle/Walk/Run/Crouch/Jump FBX files into Assets/Models/Characters/Mixamo/
    /// and click TinySweet -> Models -> Auto-Setup Mixamo Humanoid Character & Animations.
    /// </summary>
    public static class MixamoRigTool
    {
        public const string MixamoFolder = "Assets/Models/Characters/Mixamo";
        public const string ControllerPath = "Assets/Animations/Survivor_Humanoid.controller";

        [MenuItem("TinySweet/Models/Auto-Setup Mixamo Humanoid Character & Animations")]
        public static void AutoSetupMixamoHumanoid()
        {
            if (!AssetDatabase.IsValidFolder(MixamoFolder))
            {
                Directory.CreateDirectory(Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, MixamoFolder));
                AssetDatabase.Refresh();
                EditorUtility.DisplayDialog(
                    "Mixamo Setup",
                    $"Created folder {MixamoFolder}.\n\nDrop your Mixamo rigged character .fbx (e.g. survivor_player_rigged.fbx) and animation .fbx files (Idle, Walking, Running, Crouch, Jump) into that folder, then run this menu item again.",
                    "OK");
                return;
            }

            string[] fbxGuids = AssetDatabase.FindAssets("t:Model", new[] { MixamoFolder });
            List<string> fbxPaths = fbxGuids
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => p.EndsWith(".fbx", StringComparison.OrdinalIgnoreCase))
                .Distinct()
                .ToList();

            if (fbxPaths.Count == 0)
            {
                EditorUtility.DisplayDialog(
                    "Mixamo Setup",
                    $"No .fbx files found in {MixamoFolder}.\nPlease copy your Mixamo rigged character and animation .fbx files there first.",
                    "OK");
                return;
            }

            // 1. Identify the main character FBX (prefer filename containing survivor/character/rigged/tpose, else largest file)
            string characterPath = fbxPaths.FirstOrDefault(p =>
            {
                string n = Path.GetFileNameWithoutExtension(p).ToLowerInvariant();
                return n.Contains("survivor") || n.Contains("rigged") || n.Contains("character") || n.Contains("tpose");
            }) ?? fbxPaths.OrderByDescending(p => new FileInfo(Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, p)).Length).First();

            // 2. Configure character FBX as Humanoid with its own Avatar
            if (AssetImporter.GetAtPath(characterPath) is ModelImporter charImporter)
            {
                charImporter.animationType = ModelImporterAnimationType.Human;
                charImporter.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                charImporter.SaveAndReimport();
            }

            Avatar humanAvatar = AssetDatabase.LoadAllAssetsAtPath(characterPath).OfType<Avatar>().FirstOrDefault(a => a != null && a.isHuman);
            if (humanAvatar == null)
            {
                Debug.LogWarning($"MixamoRigTool: Could not find a valid Humanoid Avatar on '{characterPath}'. Check Rig tab -> Humanoid -> Configure.");
            }

            // 3. Configure every animation FBX as Humanoid sharing the character Avatar, with looping & pose bake
            var clips = new Dictionary<string, AnimationClip>(StringComparer.OrdinalIgnoreCase);
            foreach (string path in fbxPaths)
            {
                string nameLower = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
                bool isJump = nameLower.Contains("jump");
                bool isLoop = !isJump;

                if (AssetImporter.GetAtPath(path) is ModelImporter animImporter)
                {
                    animImporter.animationType = ModelImporterAnimationType.Human;
                    if (humanAvatar != null && path != characterPath)
                    {
                        animImporter.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                        animImporter.sourceAvatar = humanAvatar;
                    }

                    ModelImporterClipAnimation[] clipAnims = animImporter.clipAnimations;
                    if (clipAnims == null || clipAnims.Length == 0)
                    {
                        clipAnims = animImporter.defaultClipAnimations;
                    }

                    if (clipAnims != null && clipAnims.Length > 0)
                    {
                        for (int i = 0; i < clipAnims.Length; i++)
                        {
                            clipAnims[i].loopTime = isLoop;
                            clipAnims[i].loopPose = isLoop; // Blend start & end frames seamlessly so loops never pop
                            clipAnims[i].lockRootRotation = true;
                            clipAnims[i].keepOriginalOrientation = true;
                            clipAnims[i].lockRootHeightY = !isJump;
                            clipAnims[i].keepOriginalPositionY = true;
                            clipAnims[i].lockRootPositionXZ = true;
                            clipAnims[i].keepOriginalPositionXZ = true;
                        }
                        animImporter.clipAnimations = clipAnims;
                    }
                    animImporter.SaveAndReimport();
                }

                AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path)
                    .OfType<AnimationClip>()
                    .FirstOrDefault(c => c != null && !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase));

                if (clip != null)
                {
                    if (nameLower.Contains("crouch") && (nameLower.Contains("walk") || nameLower.Contains("move")))
                        clips["crouch_walk"] = clip;
                    else if (nameLower.Contains("crouch"))
                        clips["crouch_idle"] = clip;
                    else if (nameLower.Contains("run") || nameLower.Contains("sprint"))
                        clips["run"] = clip;
                    else if (nameLower.Contains("walk"))
                        clips["walk"] = clip;
                    else if (nameLower.Contains("jump"))
                        clips["jump"] = clip;
                    else if (nameLower.Contains("idle") || nameLower.Contains("breath") || nameLower.Contains("stand"))
                        clips["idle"] = clip;
                }
            }

            // 4. Rebuild Survivor_Humanoid.controller with a smooth 1D BlendTree for Locomotion + Crouch + Jump
            AnimatorController controller = RebuildHumanoidController(clips);

            // 5. Open WorldMap_Master.unity, mount the rigged character on Player, assign controller & URP material
            if (File.Exists(Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, SceneBuilder.StartupScenePath)))
            {
                var masterScene = EditorSceneManager.OpenScene(SceneBuilder.StartupScenePath, OpenSceneMode.Single);
                GameObject charPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(characterPath);
                ThirdPersonController tpc = UnityEngine.Object.FindFirstObjectByType<ThirdPersonController>();
                if (charPrefab != null && tpc != null)
                {
                    Selection.activeObject = charPrefab;
                    ModelSlotTool.ApplySelectedCharacterModelToPlayer();
                    if (tpc.BoundAnimator != null && controller != null)
                    {
                        tpc.BoundAnimator.runtimeAnimatorController = controller;
                        if (humanAvatar != null) tpc.BoundAnimator.avatar = humanAvatar;
                        tpc.BoundAnimator.applyRootMotion = false;
                        EditorUtility.SetDirty(tpc.BoundAnimator);
                    }
                    if (tpc.CharacterModelMount != null)
                    {
                        ModelSlotTool.EnsureUrpMaterials(tpc.CharacterModelMount.gameObject, "survivor_player");
                    }
                    EditorUtility.SetDirty(tpc);
                }
                EditorSceneManager.SaveScene(masterScene);
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"MixamoRigTool: Done! Character='{characterPath}', Avatar='{(humanAvatar != null ? humanAvatar.name : "NULL")}', Clips wired: {string.Join(", ", clips.Keys)}");
            if (!Application.isBatchMode)
            {
                EditorUtility.DisplayDialog(
                    "Mixamo Humanoid Ready",
                    $"已自动完成骨骼与动画配置！\n\n角色模型：{Path.GetFileName(characterPath)}\n已接入动作：{(clips.Count > 0 ? string.Join(", ", clips.Keys) : "暂无动作文件")}\n\n现在直接点顶部 ▶ Play 即可体验真骨骼走路！",
                    "太棒了");
            }
        }

        private static AnimatorController RebuildHumanoidController(Dictionary<string, AnimationClip> clips)
        {
            string dir = Path.GetDirectoryName(ControllerPath);
            if (!string.IsNullOrEmpty(dir) && !AssetDatabase.IsValidFolder(dir))
            {
                Directory.CreateDirectory(Path.Combine(Directory.GetParent(Application.dataPath)!.FullName, dir));
                AssetDatabase.Refresh();
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsCrouching", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsSprinting", AnimatorControllerParameterType.Bool);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            // Standing Locomotion Blend Tree (Idle 0 -> Walk 2.6 -> Run 5.6) with Foot IK
            AnimatorState locoState = sm.AddState("Locomotion", new Vector3(260, 40, 0));
            locoState.iKOnFeet = true;
            sm.defaultState = locoState;
            var locoTree = new BlendTree { name = "StandingLocomotion", blendType = BlendTreeType.Simple1D, blendParameter = "Speed", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(locoTree, controller);
            locoState.motion = locoTree;

            clips.TryGetValue("idle", out var idleClip);
            clips.TryGetValue("walk", out var walkClip);
            clips.TryGetValue("run", out var runClip);
            clips.TryGetValue("crouch_idle", out var crouchIdleClip);
            clips.TryGetValue("crouch_walk", out var crouchWalkClip);
            clips.TryGetValue("jump", out var jumpClip);

            if (idleClip != null) locoTree.AddChild(idleClip, 0f);
            if (walkClip != null) locoTree.AddChild(walkClip, 2.6f);
            if (runClip != null) locoTree.AddChild(runClip, 5.6f);
            else if (walkClip != null) locoTree.AddChild(walkClip, 5.6f);

            // Crouch Blend Tree with Foot IK
            AnimatorState crouchState = sm.AddState("Crouch", new Vector3(260, 160, 0));
            crouchState.iKOnFeet = true;
            var crouchTree = new BlendTree { name = "CrouchLocomotion", blendType = BlendTreeType.Simple1D, blendParameter = "Speed", useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(crouchTree, controller);
            crouchState.motion = crouchTree;
            if (crouchIdleClip != null) crouchTree.AddChild(crouchIdleClip, 0f);
            else if (idleClip != null) crouchTree.AddChild(idleClip, 0f);
            if (crouchWalkClip != null) crouchTree.AddChild(crouchWalkClip, 1.4f);
            else if (walkClip != null) crouchTree.AddChild(walkClip, 1.4f);

            var toCrouch = locoState.AddTransition(crouchState);
            toCrouch.hasExitTime = false;
            toCrouch.duration = 0.15f;
            toCrouch.AddCondition(AnimatorConditionMode.If, 0f, "IsCrouching");

            var fromCrouch = crouchState.AddTransition(locoState);
            fromCrouch.hasExitTime = false;
            fromCrouch.duration = 0.15f;
            fromCrouch.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouching");

            // Jump / Airborne state
            if (jumpClip != null)
            {
                AnimatorState jumpState = sm.AddState("Jump", new Vector3(520, 40, 0));
                jumpState.motion = jumpClip;

                var toJump = locoState.AddTransition(jumpState);
                toJump.hasExitTime = false;
                toJump.duration = 0.08f;
                toJump.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsGrounded");

                var land = jumpState.AddTransition(locoState);
                land.hasExitTime = false;
                land.duration = 0.12f;
                land.AddCondition(AnimatorConditionMode.If, 0f, "IsGrounded");
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }
    }
}
