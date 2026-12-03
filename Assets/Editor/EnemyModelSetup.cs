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

        /// <summary>Run once per build, before enemies are created.</summary>
        public static void Prepare()
        {
            ConfigureImport(AnimationSource, importAnimations: true);
            foreach (var model in Models.Where(m => m != AnimationSource))
                ConfigureImport(model, importAnimations: false);

            ConfigureTexture();
            _controller = BuildController();
        }

        public static float ClipLength(string clipName) => LoadClip(clipName)?.length ?? 0f;

        /// <returns>The renderer of the decision indicator ring.</returns>
        public static Renderer Dress(GameObject enemy, int variant, Material skeletonMaterial, Material eyesMaterial,
            Material indicatorMaterial)
        {
            var modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(Models[variant % Models.Length]);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset, enemy.transform);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * ModelScale;

            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
            {
                renderer.sharedMaterial = renderer.name.EndsWith("_Eyes") ? eyesMaterial : skeletonMaterial;
                if (renderer is SkinnedMeshRenderer skinned)
                    skinned.updateWhenOffscreen = true;
            }

            var animator = model.GetComponent<Animator>();
            if (animator == null)
                animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = _controller;
            animator.avatar = AssetDatabase.LoadAllAssetsAtPath(Models[variant % Models.Length]).OfType<Avatar>().FirstOrDefault();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            AttachCrossbow(enemy, model.transform, skeletonMaterial);

            enemy.AddComponent<EnemyAnimator>().SetAnimator(animator);
            return CreateIndicator(enemy, indicatorMaterial);
        }

        private static void AttachCrossbow(GameObject enemy, Transform model, Material material)
        {
            var hand = model.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "handslot.r");
            if (hand == null)
            {
                Debug.LogWarning("[AIPlayground] handslot.r not found, crossbow is not attached");
                return;
            }

            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(CrossbowPath);
            var crossbow = (GameObject)PrefabUtility.InstantiatePrefab(asset, hand);
            crossbow.name = "Crossbow";
            // Keep the prefab's own rotation and scale: the FBX root carries Blender's axis
            // conversion and a x100 unit scale, so only the position is reset to the hand slot.
            crossbow.transform.localPosition = Vector3.zero;
            foreach (var renderer in crossbow.GetComponentsInChildren<Renderer>())
                renderer.sharedMaterial = material;

            // The bolt leaves from the front of the crossbow: the far end of the mesh's longest axis
            // (the grip sits at the mesh origin, so the far end is the one farther from zero).
            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(crossbow.transform, false);
            var bounds = crossbow.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
            var axis = 0;
            for (var i = 1; i < 3; i++)
            {
                if (bounds.size[i] > bounds.size[axis])
                    axis = i;
            }

            var tip = bounds.center;
            tip[axis] = Mathf.Abs(bounds.max[axis]) > Mathf.Abs(bounds.min[axis]) ? bounds.max[axis] : bounds.min[axis];
            muzzle.localPosition = tip;

            AlignToAimPose(enemy.transform, model.gameObject, crossbow.transform, tip, bounds);

            enemy.GetComponent<Weapon>().SetMuzzle(muzzle);
        }

        /// <summary>
        /// The hand bone's axes differ from the weapon's after the FBX axis conversion, so instead of
        /// hard-coding an offset the builder poses the model in the aiming animation and rotates the
        /// crossbow until its tip points along the character's forward and its thin axis points up.
        /// </summary>
        private static void AlignToAimPose(Transform enemy, GameObject model, Transform crossbow, Vector3 tipLocal, Bounds bounds)
        {
            var aim = LoadClip(EnemyAnimator.ClipFor(EnemyAnimator.Aim));
            if (aim == null)
                return;

            aim.SampleAnimation(model, aim.length * 0.5f);

            var thinAxis = 0;
            for (var i = 1; i < 3; i++)
            {
                if (bounds.size[i] < bounds.size[thinAxis])
                    thinAxis = i;
            }

            var upLocal = Vector3.zero;
            upLocal[thinAxis] = 1f;
            if (Vector3.Dot(crossbow.TransformDirection(upLocal), Vector3.up) < 0f)
                upLocal = -upLocal;

            var forwardLocal = tipLocal - new Vector3(
                thinAxis == 0 ? tipLocal.x : 0f, thinAxis == 1 ? tipLocal.y : 0f, thinAxis == 2 ? tipLocal.z : 0f);

            var localFrame = Quaternion.LookRotation(forwardLocal.normalized, upLocal);
            var target = Quaternion.LookRotation(enemy.forward, Vector3.up);
            crossbow.rotation = target * Quaternion.Inverse(localFrame);
        }

        private static Renderer CreateIndicator(GameObject enemy, Material material)
        {
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "Decision Indicator";
            Object.DestroyImmediate(ring.GetComponent<Collider>());
            ring.transform.SetParent(enemy.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            ring.transform.localScale = new Vector3(1.2f, 0.01f, 1.2f);
            var renderer = ring.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return renderer;
        }

        #region Import

        private static void ConfigureImport(string path, bool importAnimations)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            var changed = false;

            if (importer.animationType != ModelImporterAnimationType.Generic)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                changed = true;
            }

            if (importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                changed = true;
            }

            if (importer.importAnimation != importAnimations)
            {
                importer.importAnimation = importAnimations;
                changed = true;
            }

            if (importAnimations)
            {
                var clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
                foreach (var clip in clips)
                {
                    var loop = LoopingClips.Contains(clip.name);
                    if (clip.loopTime != loop)
                    {
                        clip.loopTime = loop;
                        changed = true;
                    }
                }

                if (importer.clipAnimations.Length == 0)
                    changed = true;
                importer.clipAnimations = clips;
            }

            if (changed)
                importer.SaveAndReimport();
        }

        private static void ConfigureTexture()
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
            if (importer.filterMode == FilterMode.Point)
                return;

            // Palette texture: no filtering or compression, otherwise colours bleed.
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }

        public static Texture2D Texture => AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);

        #endregion

        #region Animator Controller

        private static AnimationClip LoadClip(string name) =>
            AssetDatabase.LoadAllAssetsAtPath(AnimationSource).OfType<AnimationClip>()
                .FirstOrDefault(c => c.name == name && !c.name.StartsWith("__preview__"));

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

        #endregion
    }
}
