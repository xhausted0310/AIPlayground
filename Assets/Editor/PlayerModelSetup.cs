using AIPlayground.Gameplay;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace AIPlayground.EditorTools
{
    /// <summary>
    /// Dresses the player with the KayKit Adventurers Rogue (CC0) and a two-handed crossbow and
    /// builds a two-layer Animator Controller: legs follow the movement, the upper body aims.
    /// </summary>
    public static class PlayerModelSetup
    {
        private const string Folder = "Assets/ThirdParty/KayKit_Adventurers";
        private const string ModelPath = Folder + "/Rogue.fbx";
        private const string CrossbowPath = Folder + "/crossbow_2handed.fbx";
        private const string TexturePath = Folder + "/rogue_texture.png";
        private const string ControllerPath = "Assets/Animations/Player.controller";
        private const string MaskPath = "Assets/Animations/PlayerUpperBody.mask";

        private static readonly string[] LoopingClips =
        {
            "Idle", "Running_A", "Walking_Backwards", "Running_Strafe_Left", "Running_Strafe_Right", "2H_Ranged_Aiming"
        };

        public const float ModelScale = 0.85f;

        /// <summary>Player run speed the locomotion blend is tuned for (PlayerController.moveSpeed).</summary>
        private const float RunSpeed = 6f;

        public static void Dress(GameObject player, Material ringMaterial)
        {
            KayKitModelUtility.ConfigureImport(ModelPath, importAnimations: true, LoopingClips);
            KayKitModelUtility.ConfigureImport(CrossbowPath, importAnimations: false);
            var texture = KayKitModelUtility.ConfigurePaletteTexture(TexturePath);

            var material = SandboxSceneBuilder.GetMaterial("Rogue", Color.white);
            material.mainTexture = texture;
            material.SetFloat("_Glossiness", 0.15f);

            var controller = BuildController();
            var animator = KayKitModelUtility.InstantiateModel(player.transform, ModelPath, ModelScale, _ => material, controller);

            var muzzle = KayKitModelUtility.AttachWeapon(player.transform, animator.gameObject, CrossbowPath, material,
                LoadClip(PlayerAnimator.ClipFor(PlayerAnimator.Aim)));
            if (muzzle != null)
                player.GetComponent<Weapon>().SetMuzzle(muzzle);

            player.AddComponent<PlayerAnimator>().SetAnimator(animator);
            KayKitModelUtility.CreateGroundRing(player.transform, "Player Ring", ringMaterial, 1.2f);
        }

        private static AnimationClip LoadClip(string name)
        {
            var clip = KayKitModelUtility.LoadClip(ModelPath, name);
            if (clip == null)
                Debug.LogError($"[AIPlayground] Clip {name} not found in {ModelPath}");
            return clip;
        }

        private static AnimatorController BuildController()
        {
            System.IO.Directory.CreateDirectory("Assets/Animations");
            AssetDatabase.DeleteAsset(ControllerPath);

            var controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            controller.AddParameter(PlayerAnimator.MoveXParameter, AnimatorControllerParameterType.Float);
            controller.AddParameter(PlayerAnimator.MoveZParameter, AnimatorControllerParameterType.Float);

            // Base layer: directional locomotion in the player's local space.
            var baseMachine = controller.layers[0].stateMachine;
            var locomotion = controller.CreateBlendTreeInController(PlayerAnimator.Locomotion, out var tree, 0);
            tree.blendType = BlendTreeType.FreeformDirectional2D;
            tree.blendParameter = PlayerAnimator.MoveXParameter;
            tree.blendParameterY = PlayerAnimator.MoveZParameter;
            tree.AddChild(LoadClip("Idle"), Vector2.zero);
            tree.AddChild(LoadClip("Running_A"), new Vector2(0f, RunSpeed));
            tree.AddChild(LoadClip("Walking_Backwards"), new Vector2(0f, -RunSpeed));
            tree.AddChild(LoadClip("Running_Strafe_Left"), new Vector2(-RunSpeed, 0f));
            tree.AddChild(LoadClip("Running_Strafe_Right"), new Vector2(RunSpeed, 0f));

            // There is no "run backwards" clip: speed up the backpedal so the feet keep up.
            var children = tree.children;
            children[2].timeScale = 1.8f;
            tree.children = children;

            baseMachine.defaultState = locomotion;
            baseMachine.AddState(PlayerAnimator.Death).motion = LoadClip(PlayerAnimator.ClipFor(PlayerAnimator.Death));

            // Upper body layer: overrides the spine, arms and head; weight is driven from code.
            controller.AddLayer("UpperBody");
            var layers = controller.layers;
            layers[PlayerAnimator.UpperBodyLayer].avatarMask = BuildUpperBodyMask();
            layers[PlayerAnimator.UpperBodyLayer].blendingMode = AnimatorLayerBlendingMode.Override;
            layers[PlayerAnimator.UpperBodyLayer].defaultWeight = 0f;
            controller.layers = layers;

            var upperMachine = controller.layers[PlayerAnimator.UpperBodyLayer].stateMachine;
            upperMachine.defaultState = upperMachine.AddState(PlayerAnimator.Empty);
            foreach (var state in new[] { PlayerAnimator.Aim, PlayerAnimator.Shoot, PlayerAnimator.Reload, PlayerAnimator.Hit })
                upperMachine.AddState(state).motion = LoadClip(PlayerAnimator.ClipFor(state));

            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        /// <summary>Generic rig mask: every transform from the spine down the hierarchy (chest, arms, head).</summary>
        private static AvatarMask BuildUpperBodyMask()
        {
            AssetDatabase.DeleteAsset(MaskPath);
            var mask = new AvatarMask { name = "PlayerUpperBody" };
            mask.AddTransformPath(AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath).transform, true);

            for (var i = 0; i < mask.transformCount; i++)
            {
                var path = mask.GetTransformPath(i);
                mask.SetTransformActive(i, path.Contains("/spine"));
            }

            AssetDatabase.CreateAsset(mask, MaskPath);
            return mask;
        }
    }
}
