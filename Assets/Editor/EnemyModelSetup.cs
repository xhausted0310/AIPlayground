using System.Linq;
using AIPlayground.Enemy;
using AIPlayground.Gameplay;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace AIPlayground.EditorTools
{
    /// <summary>
    /// Imports the KayKit skeleton models (CC0), builds the enemy Animator Controller from the
    /// clips embedded in the FBX and dresses an enemy GameObject with a model, a crossbow and
    /// a ground ring that shows the current AI decision.
    /// </summary>
    public static class EnemyModelSetup
    {
        private const string Folder = "Assets/ThirdParty/KayKit_Skeletons";
        private const string AnimationSource = Folder + "/Skeleton_Rogue.fbx";
        private const string CrossbowPath = Folder + "/Skeleton_Crossbow.fbx";
        private const string TexturePath = Folder + "/skeleton_texture.png";
        private const string ControllerPath = "Assets/Animations/Skeleton.controller";

        private static readonly string[] Models =
        {
            Folder + "/Skeleton_Rogue.fbx",
            Folder + "/Skeleton_Warrior.fbx"
        };

        private static readonly string[] LoopingClips = { "Idle", "Walking_A", "Running_A", "2H_Ranged_Aiming" };

        public const float ModelScale = 0.85f;

        private static AnimatorController _controller;

        public static Texture2D Texture { get; private set; }

        /// <summary>Run once per build, before enemies are created.</summary>
        public static void Prepare()
        {
            KayKitModelUtility.ConfigureImport(AnimationSource, importAnimations: true, LoopingClips);
            foreach (var model in Models.Where(m => m != AnimationSource))
                KayKitModelUtility.ConfigureImport(model, importAnimations: false);
            KayKitModelUtility.ConfigureImport(CrossbowPath, importAnimations: false);

            Texture = KayKitModelUtility.ConfigurePaletteTexture(TexturePath);
            _controller = BuildController();
        }

        public static float ClipLength(string clipName) => LoadClip(clipName)?.length ?? 0f;

        /// <returns>The renderer of the decision indicator ring.</returns>
        public static Renderer Dress(GameObject enemy, int variant, Material skeletonMaterial, Material eyesMaterial,
            Material indicatorMaterial)
        {
            var animator = KayKitModelUtility.InstantiateModel(enemy.transform, Models[variant % Models.Length], ModelScale,
                r => r.name.EndsWith("_Eyes") ? eyesMaterial : skeletonMaterial, _controller);

            var muzzle = KayKitModelUtility.AttachWeapon(enemy.transform, animator.gameObject, CrossbowPath, skeletonMaterial,
                LoadClip(EnemyAnimator.ClipFor(EnemyAnimator.Aim)));
            if (muzzle != null)
                enemy.GetComponent<Weapon>().SetMuzzle(muzzle);

            enemy.AddComponent<EnemyAnimator>().SetAnimator(animator);
            return KayKitModelUtility.CreateGroundRing(enemy.transform, "Decision Indicator", indicatorMaterial, 1.2f);
        }

        private static AnimationClip LoadClip(string name) => KayKitModelUtility.LoadClip(AnimationSource, name);

        private static AnimatorController BuildController()
        {
            System.IO.Directory.CreateDirectory("Assets/Animations");
            AssetDatabase.DeleteAsset(ControllerPath);

            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter(EnemyAnimator.SpeedParameter, AnimatorControllerParameterType.Float);
            var machine = controller.layers[0].stateMachine;

            // Locomotion: idle → walk (patrol speed) → run (chase / cover speed).
            var locomotion = controller.CreateBlendTreeInController(EnemyAnimator.Locomotion, out var tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = EnemyAnimator.SpeedParameter;
            tree.useAutomaticThresholds = false;
            tree.AddChild(LoadClip("Idle"), 0f);
            tree.AddChild(LoadClip("Walking_A"), 2.2f);
            tree.AddChild(LoadClip("Running_A"), 5f);
            machine.defaultState = locomotion;

            foreach (var state in new[]
                     {
                         EnemyAnimator.Aim, EnemyAnimator.Shoot, EnemyAnimator.Reload,
                         EnemyAnimator.Hit, EnemyAnimator.Death, EnemyAnimator.Rise
                     })
            {
                var clip = LoadClip(EnemyAnimator.ClipFor(state));
                if (clip == null)
                    Debug.LogError($"[AIPlayground] Clip {EnemyAnimator.ClipFor(state)} not found");
                machine.AddState(state).motion = clip;
            }

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }
    }
}
