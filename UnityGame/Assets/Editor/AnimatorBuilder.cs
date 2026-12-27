using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace TinySweet.UnityGame.Editor
{
    /// <summary>
    /// Reproducibly generates Assets/Animations/Survivor_Humanoid.controller and warning-free
    /// placeholder AnimationClips for the Humanoid locomotion/crouch state machine.
    /// </summary>
    public static class AnimatorBuilder
    {
        public const string AnimationsFolder = "Assets/Animations";
        public const string ClipsFolder = "Assets/Animations/Clips";
        public const string ControllerPath = "Assets/Animations/Survivor_Humanoid.controller";

        [MenuItem("TinySweet/Animations/Rebuild Survivor Humanoid Controller")]
        public static void RebuildMenu()
        {
            var ctrl = BuildSurvivorController();
            Debug.Log($"TinySweet AnimatorBuilder PASS: generated {AssetDatabase.GetAssetPath(ctrl)}");
        }

        public static AnimatorController BuildSurvivorController()
        {
            EnsureFolder(AnimationsFolder);
            EnsureFolder(ClipsFolder);

            AnimationClip idleClip = CreateOrUpdatePlaceholderClip($"{ClipsFolder}/Survivor_Idle.anim", 1.6f, 0.004f);
            AnimationClip walkClip = CreateOrUpdatePlaceholderClip($"{ClipsFolder}/Survivor_Walk.anim", 0.9f, 0.012f);
            AnimationClip runClip = CreateOrUpdatePlaceholderClip($"{ClipsFolder}/Survivor_Run.anim", 0.6f, 0.020f);
            AnimationClip crouchIdleClip = CreateOrUpdatePlaceholderClip($"{ClipsFolder}/Survivor_CrouchIdle.anim", 1.8f, 0.003f);
            AnimationClip crouchWalkClip = CreateOrUpdatePlaceholderClip($"{ClipsFolder}/Survivor_CrouchWalk.anim", 1.1f, 0.008f);

            if (AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath) != null)
            {
                AssetDatabase.DeleteAsset(ControllerPath);
            }

            AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);

            // Required locomotion parameters
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("IsCrouching", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsGrounded", AnimatorControllerParameterType.Bool);
            controller.AddParameter("IsSprinting", AnimatorControllerParameterType.Bool);

            AnimatorStateMachine sm = controller.layers[0].stateMachine;

            // Locomotion 1D BlendTree (Idle 0 -> Walk 2.4 -> Run 5.5)
            AnimatorState locomotionState = controller.CreateBlendTreeInController("Locomotion", out BlendTree locomotionTree, 0);
            locomotionTree.name = "LocomotionBlendTree";
            locomotionTree.blendType = BlendTreeType.Simple1D;
            locomotionTree.blendParameter = "Speed";
            locomotionTree.useAutomaticThresholds = false;
            locomotionTree.AddChild(idleClip, 0.0f);
            locomotionTree.AddChild(walkClip, 2.4f);
            locomotionTree.AddChild(runClip, 5.5f);

            // Crouch 1D BlendTree (CrouchIdle 0 -> CrouchWalk 1.4)
            AnimatorState crouchState = controller.CreateBlendTreeInController("Crouch", out BlendTree crouchTree, 0);
            crouchTree.name = "CrouchBlendTree";
            crouchTree.blendType = BlendTreeType.Simple1D;
            crouchTree.blendParameter = "Speed";
            crouchTree.useAutomaticThresholds = false;
            crouchTree.AddChild(crouchIdleClip, 0.0f);
            crouchTree.AddChild(crouchWalkClip, 1.4f);

            sm.defaultState = locomotionState;

            // Smooth transitions between Locomotion and Crouch via IsCrouching
            AnimatorStateTransition toCrouch = locomotionState.AddTransition(crouchState);
            toCrouch.hasExitTime = false;
            toCrouch.duration = 0.15f;
            toCrouch.AddCondition(AnimatorConditionMode.If, 0f, "IsCrouching");

            AnimatorStateTransition toStand = crouchState.AddTransition(locomotionState);
            toStand.hasExitTime = false;
            toStand.duration = 0.15f;
            toStand.AddCondition(AnimatorConditionMode.IfNot, 0f, "IsCrouching");

            EditorUtility.SetDirty(locomotionTree);
            EditorUtility.SetDirty(crouchTree);
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return controller;
        }

        private static AnimationClip CreateOrUpdatePlaceholderClip(string assetPath, float durationSeconds, float subtleAmplitude)
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(assetPath);
            if (clip == null)
            {
                clip = new AnimationClip();
                AssetDatabase.CreateAsset(clip, assetPath);
            }
            else
            {
                clip.ClearCurves();
            }

            // Minimal valid constant-safe curve targeting root scale (valid across Generic & Humanoid avatars with zero warnings)
            var curve = new AnimationCurve(
                new Keyframe(0f, 1.0f),
                new Keyframe(durationSeconds * 0.5f, 1.0f + subtleAmplitude),
                new Keyframe(durationSeconds, 1.0f));
            clip.SetCurve(string.Empty, typeof(Transform), "m_LocalScale.y", curve);

            var settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            EditorUtility.SetDirty(clip);
            return clip;
        }

        private static void EnsureFolder(string assetPath)
        {
            if (AssetDatabase.IsValidFolder(assetPath))
            {
                return;
            }

            string[] parts = assetPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
