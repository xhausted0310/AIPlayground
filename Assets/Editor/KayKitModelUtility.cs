using System;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AIPlayground.EditorTools
{
    /// <summary>
    /// Shared helpers for KayKit characters (CC0): import settings, clip lookup, model
    /// instantiation and attaching a weapon to the <c>handslot.r</c> bone.
    /// </summary>
    public static class KayKitModelUtility
    {
        public static void ConfigureImport(string path, bool importAnimations, string[] loopingClips = null)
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
                    var loop = loopingClips != null && loopingClips.Contains(clip.name);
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

        /// <summary>KayKit textures are small colour palettes: no filtering or compression, otherwise colours bleed.</summary>
        public static Texture2D ConfigurePaletteTexture(string path)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.filterMode != FilterMode.Point)
            {
                importer.filterMode = FilterMode.Point;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.mipmapEnabled = false;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        public static AnimationClip LoadClip(string fbxPath, string name) =>
            AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>()
                .FirstOrDefault(c => c.name == name && !c.name.StartsWith("__preview__"));

        public static Animator InstantiateModel(Transform parent, string fbxPath, float scale,
            Func<Renderer, Material> materialFor, RuntimeAnimatorController controller)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one * scale;

            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
            {
                renderer.sharedMaterial = materialFor(renderer);
                if (renderer is SkinnedMeshRenderer skinned)
                    skinned.updateWhenOffscreen = true;
            }

            var animator = model.GetComponent<Animator>();
            if (animator == null)
                animator = model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.avatar = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<Avatar>().FirstOrDefault();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            return animator;
        }

        /// <summary>
        /// Attaches a ranged weapon to <c>handslot.r</c> and returns a muzzle transform at its tip.
        /// The weapon is rotated in the aiming pose so that it points along the owner's forward.
        /// </summary>
        public static Transform AttachWeapon(Transform owner, GameObject model, string weaponPath, Material material, AnimationClip aimClip)
        {
            var hand = model.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == "handslot.r");
            if (hand == null)
            {
                Debug.LogWarning($"[AIPlayground] handslot.r not found on {model.name}, weapon is not attached");
                return null;
            }

            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(weaponPath);
            var weapon = (GameObject)PrefabUtility.InstantiatePrefab(asset, hand);
            weapon.name = "Crossbow";
            // Keep the prefab's own rotation and scale: the FBX root carries Blender's axis
            // conversion and a x100 unit scale, so only the position is reset to the hand slot.
            weapon.transform.localPosition = Vector3.zero;
            foreach (var renderer in weapon.GetComponentsInChildren<Renderer>())
                renderer.sharedMaterial = material;

            // The bolt leaves from the front: the far end of the mesh's longest axis
            // (the grip sits at the mesh origin, so the far end is the one farther from zero).
            var bounds = weapon.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
            var longAxis = 0;
            var thinAxis = 0;
            for (var i = 1; i < 3; i++)
            {
                if (bounds.size[i] > bounds.size[longAxis])
                    longAxis = i;
                if (bounds.size[i] < bounds.size[thinAxis])
                    thinAxis = i;
            }

            var tip = bounds.center;
            tip[longAxis] = Mathf.Abs(bounds.max[longAxis]) > Mathf.Abs(bounds.min[longAxis]) ? bounds.max[longAxis] : bounds.min[longAxis];

            var muzzle = new GameObject("Muzzle").transform;
            muzzle.SetParent(weapon.transform, false);
            muzzle.localPosition = tip;

            if (aimClip != null)
                AlignToAimPose(owner, model, weapon.transform, tip, thinAxis, aimClip);

            return muzzle;
        }

        /// <summary>
        /// The hand bone's axes differ from the weapon's after the FBX axis conversion, so instead of
        /// hard-coding an offset the model is posed in the aiming animation and the weapon is rotated
        /// until its tip points along the owner's forward and its thin axis points up.
        /// </summary>
        private static void AlignToAimPose(Transform owner, GameObject model, Transform weapon, Vector3 tipLocal, int thinAxis, AnimationClip aim)
        {
            aim.SampleAnimation(model, aim.length * 0.5f);

            var upLocal = Vector3.zero;
            upLocal[thinAxis] = 1f;
            if (Vector3.Dot(weapon.TransformDirection(upLocal), Vector3.up) < 0f)
                upLocal = -upLocal;

            var forwardLocal = tipLocal;
            forwardLocal[thinAxis] = 0f;

            var localFrame = Quaternion.LookRotation(forwardLocal.normalized, upLocal);
            var target = Quaternion.LookRotation(owner.forward, Vector3.up);
            weapon.rotation = target * Quaternion.Inverse(localFrame);
        }

        public static Renderer CreateGroundRing(Transform parent, string name, Material material, float diameter)
        {
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = name;
            Object.DestroyImmediate(ring.GetComponent<Collider>());
            ring.transform.SetParent(parent, false);
            ring.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            ring.transform.localScale = new Vector3(diameter, 0.01f, diameter);
            var renderer = ring.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return renderer;
        }
    }
}
