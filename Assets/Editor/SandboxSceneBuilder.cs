using System.Collections.Generic;
using System.IO;
using AIPlayground.AI.Navigation;
using AIPlayground.AI.Perception;
using AIPlayground.DebugTools;
using AIPlayground.Enemy;
using AIPlayground.Gameplay;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace AIPlayground.EditorTools
{
    /// <summary>
    /// Generates the whole sandbox from code: arena, cover, player, enemies with patrol
    /// routes, cover points and a baked NavMesh. Menu: AIPlayground → Build Sandbox Scene.
    /// Batch mode: -executeMethod AIPlayground.EditorTools.SandboxSceneBuilder.BuildFromCommandLine
    /// </summary>
    public static class SandboxSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Sandbox.unity";
        private const string NavMeshPath = "Assets/Scenes/Sandbox_NavMesh.asset";
        private const string MaterialsFolder = "Assets/Materials";
        private const float ArenaSize = 60f;
        private const float CoverHeight = 2f;

        private static readonly Dictionary<string, Material> Materials = new();

        [MenuItem("AIPlayground/Build Sandbox Scene")]
        public static void Build()
        {
            Materials.Clear();
            Directory.CreateDirectory("Assets/Scenes");
            Directory.CreateDirectory(MaterialsFolder);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CreateLighting();
            var environment = CreateEnvironment(out var coverBlocks);
            CreateCoverPoints(coverBlocks);
            BakeNavMesh(environment);

            var player = CreatePlayer(new Vector3(0f, 0f, -24f));
            CreateCamera(player.transform);
            EnemyModelSetup.Prepare();
            CreateEnemies();

            new GameObject("AI Debug Overlay").AddComponent<AIDebugOverlay>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log($"[AIPlayground] Sandbox scene saved to {ScenePath}");
        }

        public static void BuildFromCommandLine()
        {
            Build();
            EditorSceneManager.OpenScene(ScenePath);
        }

        #region Environment

        private static void CreateLighting()
        {
            var light = new GameObject("Directional Light").AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.1f;
            light.shadows = LightShadows.Soft;
            light.transform.rotation = Quaternion.Euler(55f, -35f, 0f);

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.45f, 0.47f, 0.5f);
        }

        private static GameObject CreateEnvironment(out List<GameObject> coverBlocks)
        {
            var root = new GameObject("Environment");
            coverBlocks = new List<GameObject>();

            var ground = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ground.name = "Ground";
            ground.transform.SetParent(root.transform);
            ground.transform.localScale = new Vector3(ArenaSize, 1f, ArenaSize);
            ground.transform.position = new Vector3(0f, -0.5f, 0f);
            ground.GetComponent<Renderer>().sharedMaterial = GetMaterial("Ground", new Color(0.36f, 0.4f, 0.36f));

            // Border walls
            var half = ArenaSize * 0.5f;
            CreateBlock(root, "Wall N", new Vector3(0f, 1.5f, half), new Vector3(ArenaSize, 3f, 1f), "Wall");
            CreateBlock(root, "Wall S", new Vector3(0f, 1.5f, -half), new Vector3(ArenaSize, 3f, 1f), "Wall");
            CreateBlock(root, "Wall E", new Vector3(half, 1.5f, 0f), new Vector3(1f, 3f, ArenaSize), "Wall");
            CreateBlock(root, "Wall W", new Vector3(-half, 1.5f, 0f), new Vector3(1f, 3f, ArenaSize), "Wall");

            // Low cover walls (tall enough to hide a standing agent)
            var covers = new (Vector3 pos, Vector3 size, float yaw)[]
            {
                (new Vector3(-8f, 0f, -14f), new Vector3(4f, CoverHeight, 1f), 0f),
                (new Vector3(8f, 0f, -14f), new Vector3(4f, CoverHeight, 1f), 0f),
                (new Vector3(0f, 0f, -6f), new Vector3(5f, CoverHeight, 1f), 0f),
                (new Vector3(-15f, 0f, -4f), new Vector3(1f, CoverHeight, 4f), 0f),
                (new Vector3(15f, 0f, -4f), new Vector3(1f, CoverHeight, 4f), 0f),
                (new Vector3(-6f, 0f, 4f), new Vector3(3f, CoverHeight, 1f), 30f),
                (new Vector3(6f, 0f, 4f), new Vector3(3f, CoverHeight, 1f), -30f),
                (new Vector3(-20f, 0f, 14f), new Vector3(4f, CoverHeight, 1f), 0f),
                (new Vector3(20f, 0f, 14f), new Vector3(4f, CoverHeight, 1f), 0f),
                (new Vector3(0f, 0f, 16f), new Vector3(6f, CoverHeight, 1f), 0f),
                (new Vector3(-22f, 0f, -18f), new Vector3(1f, CoverHeight, 5f), 0f),
                (new Vector3(22f, 0f, -18f), new Vector3(1f, CoverHeight, 5f), 0f),
            };

            for (var i = 0; i < covers.Length; i++)
            {
                var (pos, size, yaw) = covers[i];
                var block = CreateBlock(root, $"Cover {i + 1}", pos + Vector3.up * size.y * 0.5f, size, "Cover", yaw);
                coverBlocks.Add(block);
            }

            // Pillars
            var pillars = new[]
            {
                new Vector3(-12f, 0f, 8f), new Vector3(12f, 0f, 8f), new Vector3(-12f, 0f, 22f),
                new Vector3(12f, 0f, 22f), new Vector3(6f, 0f, -22f), new Vector3(-24f, 0f, 2f), new Vector3(24f, 0f, 2f)
            };
            for (var i = 0; i < pillars.Length; i++)
                coverBlocks.Add(CreateBlock(root, $"Pillar {i + 1}", pillars[i] + Vector3.up * 1.75f, new Vector3(1.6f, 3.5f, 1.6f), "Pillar"));

            // Small bunker open to the south in the north part of the map
            CreateBlock(root, "Bunker Back", new Vector3(0f, 1.5f, 27f), new Vector3(10f, 3f, 1f), "Wall");
            CreateBlock(root, "Bunker Left", new Vector3(-5f, 1.5f, 24f), new Vector3(1f, 3f, 5f), "Wall");
            CreateBlock(root, "Bunker Right", new Vector3(5f, 1.5f, 24f), new Vector3(1f, 3f, 5f), "Wall");

            return root;
        }

        private static GameObject CreateBlock(GameObject parent, string name, Vector3 center, Vector3 size, string materialName, float yaw = 0f)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.name = name;
            block.transform.SetParent(parent.transform);
            block.transform.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));
            block.transform.localScale = size;
            block.isStatic = true;

            var color = materialName switch
            {
                "Cover" => new Color(0.62f, 0.55f, 0.42f),
                "Pillar" => new Color(0.55f, 0.55f, 0.6f),
                _ => new Color(0.45f, 0.45f, 0.5f)
            };
            block.GetComponent<Renderer>().sharedMaterial = GetMaterial(materialName, color);
            return block;
        }

        /// <summary>Places cover markers along every side of every cover block / pillar.</summary>
        private static void CreateCoverPoints(List<GameObject> blocks)
        {
            var root = new GameObject("Cover Points");
            const float offset = 0.8f;
            const float spacing = 1.6f;

            foreach (var block in blocks)
            {
                var t = block.transform;
                var halfX = t.localScale.x * 0.5f;
                var halfZ = t.localScale.z * 0.5f;

                AddSide(root, t, Vector3.forward, halfZ + offset, Vector3.right, halfX, spacing);
                AddSide(root, t, Vector3.back, halfZ + offset, Vector3.right, halfX, spacing);
                AddSide(root, t, Vector3.right, halfX + offset, Vector3.forward, halfZ, spacing);
                AddSide(root, t, Vector3.left, halfX + offset, Vector3.forward, halfZ, spacing);
            }
        }

        private static void AddSide(GameObject root, Transform block, Vector3 normal, float distance, Vector3 along, float halfLength, float spacing)
        {
            var count = Mathf.Max(1, Mathf.FloorToInt(halfLength * 2f / spacing));
            for (var i = 0; i < count; i++)
            {
                var t = count == 1 ? 0f : Mathf.Lerp(-halfLength + 0.4f, halfLength - 0.4f, i / (float)(count - 1));
                var local = normal * distance + along * t;
                var world = block.position + block.rotation * local;
                world.y = 0f;

                var point = new GameObject($"Cover {block.name}");
                point.transform.SetParent(root.transform);
                point.transform.position = world;
                point.AddComponent<CoverPoint>();
            }
        }

        private static void BakeNavMesh(GameObject environment)
        {
            var surface = environment.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();

            AssetDatabase.DeleteAsset(NavMeshPath);
            var data = surface.navMeshData;
            AssetDatabase.CreateAsset(data, NavMeshPath);
            surface.RemoveData();
            surface.navMeshData = AssetDatabase.LoadAssetAtPath<NavMeshData>(NavMeshPath);
            surface.AddData();

            environment.AddComponent<NavMeshBootstrap>();
        }

        #endregion

        #region Actors

        private static GameObject CreatePlayer(Vector3 position)
        {
            var player = new GameObject("Player");
            player.transform.position = position;

            var controller = player.AddComponent<CharacterController>();
            controller.center = Vector3.up;
            controller.height = 2f;
            controller.radius = 0.4f;

            var health = player.AddComponent<Health>();
            SetFields(health, ("maxHealth", 150f));

            var weapon = player.AddComponent<Weapon>();
            SetFields(weapon, ("damage", 25f), ("fireInterval", 0.15f), ("magazineSize", 20), ("reloadTime", 1.3f),
                ("spread", 1.5f), ("tracerColor", new Color(1f, 0.95f, 0.3f)));

            player.AddComponent<Team>().id = TeamId.Player;
            player.AddComponent<PlayerController>();

            CreateBody(player, GetMaterial("Player", new Color(0.2f, 0.45f, 1f)));
            return player;
        }

        private static void CreateCamera(Transform target)
        {
            var cameraGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraGo.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f, 0.13f, 0.16f);
            camera.fieldOfView = 55f;
            cameraGo.AddComponent<AudioListener>();

            var follow = cameraGo.AddComponent<TopDownCamera>();
            follow.SetTarget(target);
            cameraGo.transform.position = target.position + new Vector3(0f, 20f, -12f);
            cameraGo.transform.LookAt(target.position + Vector3.up);
        }

        private static void CreateEnemies()
        {
            var waypointRoot = new GameObject("Patrol Routes");
            var routes = new[]
            {
                new[] { new Vector3(-25f, 0f, 25f), new Vector3(-25f, 0f, 8f), new Vector3(-10f, 0f, 12f), new Vector3(-10f, 0f, 25f) },
                new[] { new Vector3(25f, 0f, 25f), new Vector3(25f, 0f, 8f), new Vector3(10f, 0f, 12f), new Vector3(10f, 0f, 25f) },
                new[] { new Vector3(-18f, 0f, 0f), new Vector3(18f, 0f, 0f) },
                new[] { new Vector3(-3f, 0f, 22f), new Vector3(3f, 0f, 22f), new Vector3(0f, 0f, 10f) },
                new[] { new Vector3(-26f, 0f, -10f), new Vector3(-14f, 0f, -22f), new Vector3(-4f, 0f, -12f) },
            };

            for (var i = 0; i < routes.Length; i++)
            {
                var route = new GameObject($"Route {i + 1}");
                route.transform.SetParent(waypointRoot.transform);

                var points = new Transform[routes[i].Length];
                for (var p = 0; p < points.Length; p++)
                {
                    var waypoint = new GameObject($"Waypoint {p + 1}");
                    waypoint.transform.SetParent(route.transform);
                    waypoint.transform.position = SnapToNavMesh(routes[i][p]);
                    points[p] = waypoint.transform;
                }

                CreateEnemy($"Enemy {i + 1}", points[0].position, points, i);
            }
        }

        private static void CreateEnemy(string name, Vector3 position, Transform[] waypoints, int variant)
        {
            var enemy = new GameObject(name);
            enemy.transform.position = position;

            var collider = enemy.AddComponent<CapsuleCollider>();
            collider.center = Vector3.up;
            collider.height = 2f;
            collider.radius = 0.4f;

            var agent = enemy.AddComponent<NavMeshAgent>();
            agent.radius = 0.4f;
            agent.height = 2f;
            agent.baseOffset = 0f;
            agent.angularSpeed = 540f;
            agent.acceleration = 20f;
            agent.autoBraking = true;

            var health = enemy.AddComponent<Health>();
            SetFields(health, ("maxHealth", 100f));

            var weapon = enemy.AddComponent<Weapon>();
            SetFields(weapon, ("damage", 7f), ("fireInterval", 0.45f), ("magazineSize", 8), ("reloadTime", 2.2f),
                ("spread", 7f), ("tracerColor", new Color(1f, 0.3f, 0.2f)));

            enemy.AddComponent<Sensor>();
            enemy.AddComponent<Team>().id = TeamId.Enemy;

            var ai = enemy.AddComponent<EnemyAI>();
            SetFields(ai, ("riseDuration", EnemyModelSetup.ClipLength(EnemyAnimator.ClipFor(EnemyAnimator.Rise))));

            var indicator = EnemyModelSetup.Dress(enemy, variant, SkeletonMaterial(), EyesMaterial(),
                GetMaterial("Decision Indicator", Color.white));
            ai.Configure(waypoints, indicator);
        }

        private static Material SkeletonMaterial()
        {
            var material = GetMaterial("Skeleton", Color.white);
            material.mainTexture = EnemyModelSetup.Texture;
            material.SetFloat("_Glossiness", 0.15f);
            return material;
        }

        private static Material EyesMaterial()
        {
            var material = GetMaterial("Skeleton Eyes", new Color(1f, 0.25f, 0.1f));
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", new Color(1f, 0.25f, 0.1f) * 2.5f);
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return material;
        }

        private static Renderer CreateBody(GameObject parent, Material material)
        {
            var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(parent.transform, false);
            body.transform.localPosition = Vector3.up;
            var renderer = body.GetComponent<Renderer>();
            renderer.sharedMaterial = material;

            var visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visor.name = "Visor";
            Object.DestroyImmediate(visor.GetComponent<Collider>());
            visor.transform.SetParent(parent.transform, false);
            visor.transform.localPosition = new Vector3(0f, 1.55f, 0.3f);
            visor.transform.localScale = new Vector3(0.55f, 0.2f, 0.3f);
            visor.GetComponent<Renderer>().sharedMaterial = GetMaterial("Visor", new Color(0.1f, 0.1f, 0.12f));

            return renderer;
        }

        #endregion

        #region Helpers

        private static Vector3 SnapToNavMesh(Vector3 position) =>
            NavMesh.SamplePosition(position, out var hit, 3f, NavMesh.AllAreas) ? hit.position : position;

        private static Material GetMaterial(string name, Color color)
        {
            if (Materials.TryGetValue(name, out var cached))
                return cached;

            var path = $"{MaterialsFolder}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Standard"));
                AssetDatabase.CreateAsset(material, path);
            }

            material.color = color;
            EditorUtility.SetDirty(material);
            Materials[name] = material;
            return material;
        }

        private static void SetFields(Object target, params (string name, object value)[] fields)
        {
            var so = new SerializedObject(target);
            foreach (var (name, value) in fields)
            {
                var property = so.FindProperty(name);
                if (property == null)
                {
                    Debug.LogError($"[AIPlayground] Field '{name}' not found on {target.GetType().Name}");
                    continue;
                }

                switch (value)
                {
                    case float f: property.floatValue = f; break;
                    case int i: property.intValue = i; break;
                    case bool b: property.boolValue = b; break;
                    case Color c: property.colorValue = c; break;
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        #endregion
    }
}
