using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using static Slagwake.Editor.BuildKit;

namespace Slagwake.Editor
{
    /// <summary>
    /// Builds the M1 vertical slice from code: materials, effects, data, player, Scrap Drone, waves, HUD and the
    /// greybox arena scene. Rebuilding overwrites generated prefabs and the scene, but never tuned data assets.
    ///
    /// Menu: Slagwake > Build M1 Greybox.
    /// Batch: Unity -batchmode -projectPath . -executeMethod Slagwake.Editor.GreyboxBuilder.BuildFromCommandLine -quit
    /// </summary>
    public static class GreyboxBuilder
    {
        const string ScenePath = Root + "/Scenes/Arena_Greybox.unity";
        const string TemplateScene = "Assets/Scenes/SampleScene.unity";
        static readonly Color FogColor = new Color(0.13f, 0.075f, 0.05f);
        // Redder than the UI molten: tone mapping pushes bright orange toward yellow.
        static readonly Color MoltenHot = new Color(1f, 0.3f, 0.05f);

        struct Mats
        {
            public Material Gunmetal, Steel, Soot, Floor, Wall, Molten, Cyan, CyanDim, Orange, CyanFlat, OrangeFlat, WhiteFlat;
        }

        struct Fx
        {
            public Tracer Tracer;
            public PooledFx Impact, EnemyImpact, BoltImpact, DroneDeath, Spawn;
        }

        [MenuItem("Slagwake/Build M1 Greybox")]
        public static void Build()
        {
            EnsureLayers();
            // Open the scene before creating assets: opening a scene unloads unreferenced assets, which would
            // turn the references held below into nulls in the saved scene.
            var scene = EditorSceneManager.OpenScene(TemplateScene, OpenSceneMode.Single);
            foreach (var f in new[] { "Materials", "Prefabs", "Prefabs/Fx", "Data", "Scenes", "UI" }) Folder($"{Root}/{f}");

            var m = BuildMaterials();
            var fx = BuildFx(m);
            var bolt = BuildBolt(m, fx);

            var movement = CreateIfMissing<MovementSettings>($"{Root}/Data/Movement.asset", null);
            var rivet = CreateIfMissing<WeaponData>($"{Root}/Data/RivetDriver.asset", w => w.displayName = "Rivet Driver");
            rivet.tracer = fx.Tracer;
            rivet.impactFx = fx.Impact;
            rivet.enemyImpactFx = fx.EnemyImpact;
            EditorUtility.SetDirty(rivet);
            var droneData = CreateIfMissing<DroneData>($"{Root}/Data/ScrapDrone.asset", d =>
            {
                d.displayName = "Scrap Drone";
                d.maxHealth = 60f;
            });
            droneData.bolt = bolt;
            droneData.deathFx = fx.DroneDeath;
            EditorUtility.SetDirty(droneData);

            var drone = BuildDrone(m, droneData);
            var waves = CreateIfMissing<WaveSet>($"{Root}/Data/Waves_Greybox.asset", w => w.waves = new[]
            {
                Wave(2f, drone, 2), Wave(2.5f, drone, 3), Wave(2.5f, drone, 4), Wave(3f, drone, 6),
            });
            var player = BuildPlayer(m, movement, rivet);
            var (panel, hudTree) = BuildHudAssets();

            BuildScene(scene, m, fx, waves, player, panel, hudTree);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("Slagwake: M1 greybox built at " + ScenePath);
        }

        public static void BuildFromCommandLine()
        {
            Build();
            EditorApplication.Exit(0);
        }

        // ---------------------------------------------------------------- setup

        static void EnsureLayers()
        {
            var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tags.FindProperty("layers");
            layers.GetArrayElementAtIndex(Layers.Player).stringValue = "Player";
            layers.GetArrayElementAtIndex(Layers.Enemy).stringValue = "Enemy";
            layers.GetArrayElementAtIndex(Layers.Projectile).stringValue = "Projectile";
            tags.ApplyModifiedPropertiesWithoutUndo();
        }

        static T CreateIfMissing<T>(string path, System.Action<T> init) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing) return existing;
            var asset = ScriptableObject.CreateInstance<T>();
            init?.Invoke(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static Wave Wave(float delay, Enemy prefab, int count) => new Wave
        {
            delayBefore = delay,
            groups = new[] { new SpawnGroup { prefab = prefab, count = count, interval = 0.6f } },
        };

        static T SavePrefab<T>(GameObject go, string path) where T : Component
        {
            var asset = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return asset.GetComponent<T>();
        }

        // ---------------------------------------------------------------- materials and effects

        static Mats BuildMaterials() => new Mats
        {
            Gunmetal = Metal("SW_Gunmetal", Gunmetal * 1.6f, 0.6f, 0.55f),
            Steel = Metal("SW_Steel", Steel, 1f, 0.7f),
            Soot = Metal("SW_Soot", Soot * 1.4f, 0.1f, 0.3f),
            Floor = Metal("SW_Floor", Soot * 1.5f, 0.35f, 0.45f),
            Wall = Metal("SW_Wall", Gunmetal * 1.8f, 0.15f, 0.25f),
            Molten = Glow("SW_Molten", MoltenHot, 2.2f),
            Cyan = Glow("SW_CyanGlow", Cyan, 2.6f),
            CyanDim = Glow("SW_CyanDim", Cyan, 1f),
            Orange = Glow("SW_OrangeGlow", Molten, 3.5f),
            CyanFlat = Flat("SW_CyanFlat", Cyan, 3f),
            OrangeFlat = Flat("SW_OrangeFlat", Molten, 3f),
            WhiteFlat = Flat("SW_WhiteFlat", Color.white, 2.5f),
        };

        static Fx BuildFx(Mats m)
        {
            var dir = Root + "/Prefabs/Fx";

            var tracerGo = new GameObject("Tracer");
            var line = tracerGo.AddComponent<LineRenderer>();
            line.sharedMaterial = m.CyanFlat;
            line.widthCurve = AnimationCurve.Linear(0f, 0.012f, 1f, 0.035f);
            line.numCapVertices = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var tracer = tracerGo.AddComponent<Tracer>();
            Set(tracer, "lifetime", 0.5f);

            return new Fx
            {
                Tracer = SavePrefab<Tracer>(tracerGo, $"{dir}/Tracer.prefab"),
                Impact = Burst("Impact", m.CyanFlat, 12, new Vector2(3f, 8f), 0.5f, dir),
                EnemyImpact = Burst("EnemyImpact", m.WhiteFlat, 18, new Vector2(4f, 10f), 0.5f, dir),
                BoltImpact = Burst("BoltImpact", m.OrangeFlat, 16, new Vector2(2f, 6f), 0.6f, dir),
                DroneDeath = Burst("DroneDeath", m.OrangeFlat, 48, new Vector2(4f, 14f), 1.2f, dir, cone: 90f, size: 0.12f),
                Spawn = Burst("SpawnFlash", m.OrangeFlat, 30, new Vector2(1f, 4f), 1f, dir, cone: 70f, size: 0.08f),
            };
        }

        static PooledFx Burst(string name, Material mat, int count, Vector2 speed, float lifetime, string dir,
            float cone = 35f, float size = 0.05f)
        {
            var go = new GameObject(name);
            Sparks(go.transform, "Sparks", mat, count, speed, new Vector2(lifetime * 0.25f, lifetime * 0.6f),
                new Vector2(size * 0.5f, size), 1f, cone);
            var fx = go.AddComponent<PooledFx>();
            Set(fx, "lifetime", lifetime);
            return SavePrefab<PooledFx>(go, $"{dir}/{name}.prefab");
        }

        static MoltenBolt BuildBolt(Mats m, Fx fx)
        {
            var go = new GameObject("MoltenBolt");
            Prim(PrimitiveType.Sphere, "Core", go.transform, Vector3.zero, new Vector3(0.28f, 0.28f, 0.5f), m.Orange);
            PointLight("Glow", go.transform, Vector3.zero, Molten, 3f, 4f);
            var trail = go.AddComponent<TrailRenderer>();
            trail.time = 0.18f;
            trail.widthCurve = AnimationCurve.Linear(0f, 0.22f, 1f, 0f);
            trail.sharedMaterial = m.OrangeFlat;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var bolt = go.AddComponent<MoltenBolt>();
            Set(bolt, "lifetime", 6f);
            Set(bolt, "impactFx", fx.BoltImpact);
            SetLayer(go, Layers.Projectile);
            return SavePrefab<MoltenBolt>(go, $"{Root}/Prefabs/MoltenBolt.prefab");
        }

        // ---------------------------------------------------------------- characters

        /// <summary>Greybox Scrap Drone from primitives, matching the style frame. Forward (+Z) is the eye.</summary>
        static Enemy BuildDrone(Mats m, DroneData data)
        {
            var go = new GameObject("ScrapDrone");
            var model = Child("Model", go.transform).transform;
            model.localScale = Vector3.one * 1.3f;
            Prim(PrimitiveType.Sphere, "Core", model, Vector3.zero, new Vector3(0.9f, 0.7f, 0.9f), m.Gunmetal);
            Prim(PrimitiveType.Cube, "Brow", model, new Vector3(0f, 0.24f, 0.28f), new Vector3(0.7f, 0.12f, 0.25f), m.Steel);
            Prim(PrimitiveType.Cube, "Jaw", model, new Vector3(0f, -0.22f, 0.3f), new Vector3(0.55f, 0.1f, 0.2f), m.Soot);
            Prim(PrimitiveType.Cylinder, "EyeRim", model, new Vector3(0f, 0.02f, 0.42f), new Vector3(0.4f, 0.05f, 0.4f), m.Steel, new Vector3(90f, 0f, 0f));
            var eye = Prim(PrimitiveType.Cylinder, "Eye", model, new Vector3(0f, 0.02f, 0.47f), new Vector3(0.26f, 0.02f, 0.26f), m.Orange, new Vector3(90f, 0f, 0f));
            Prim(PrimitiveType.Cylinder, "Thruster", model, new Vector3(0f, -0.42f, 0f), new Vector3(0.24f, 0.06f, 0.24f), m.Orange);
            Prim(PrimitiveType.Cylinder, "Antenna", model, new Vector3(0.18f, 0.6f, -0.15f), new Vector3(0.024f, 0.2f, 0.024f), m.Steel);
            foreach (var sx in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Cube, "Arm", model, new Vector3(sx * 0.55f, 0f, 0f), new Vector3(0.4f, 0.08f, 0.12f), m.Steel);
                Prim(PrimitiveType.Cylinder, "Rotor", model, new Vector3(sx * 0.8f, 0.02f, 0f), new Vector3(0.5f, 0.04f, 0.5f), m.Gunmetal);
                Prim(PrimitiveType.Cylinder, "RotorRing", model, new Vector3(sx * 0.8f, 0.07f, 0f), new Vector3(0.56f, 0.01f, 0.56f), m.Orange);
            }
            var muzzle = Child("Muzzle", go.transform, new Vector3(0f, 0.03f, 0.75f)).transform;
            var eyeLight = PointLight("EyeLight", go.transform, new Vector3(0f, 0f, 0.9f), Molten, 2.5f, 5f);

            var col = go.AddComponent<SphereCollider>();
            col.radius = 0.75f;
            var body = go.AddComponent<Rigidbody>();
            body.mass = 2f;
            body.linearDamping = 0f;
            var audio = go.AddComponent<AudioSource>();
            audio.spatialBlend = 1f;
            audio.playOnAwake = false;
            go.AddComponent<Health>();
            var enemy = go.AddComponent<Enemy>();
            Set(enemy, "data", data);
            go.AddComponent<HitFlash>();
            var ai = go.AddComponent<ScrapDrone>();
            Set(ai, "data", data);
            Set(ai, "muzzle", muzzle);
            Set(ai, "eye", eye.GetComponent<Renderer>());
            Set(ai, "eyeLight", eyeLight);
            Set(ai, "audioSource", audio);
            SetLayer(go, Layers.Enemy);
            return SavePrefab<Enemy>(go, $"{Root}/Prefabs/ScrapDrone.prefab");
        }

        static GameObject BuildPlayer(Mats m, MovementSettings movement, WeaponData rivet)
        {
            var go = new GameObject("Player") { tag = "Player" };
            var cc = go.AddComponent<CharacterController>();
            cc.height = movement.tuning.standHeight;
            cc.radius = 0.35f;
            cc.center = new Vector3(0f, cc.height * 0.5f, 0f);
            cc.stepOffset = 0.4f;
            cc.slopeLimit = 50f;
            cc.skinWidth = 0.04f;
            var health = go.AddComponent<Health>();
            Set(health, "max", 100f);

            var pivot = Child("CameraPivot", go.transform, new Vector3(0f, movement.tuning.eyeHeight, 0f)).transform;
            var camGo = Child("PlayerCamera", pivot);
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.03f;
            cam.farClipPlane = 300f;
            cam.fieldOfView = 70f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = FogColor;
            camGo.AddComponent<AudioListener>();
            var rig = camGo.AddComponent<CameraRig>();

            // shortcut: the viewmodel renders in the world camera, so it can clip into walls; move it to an
            // overlay camera (URP camera stack) once the editor is available to set that up and check it.
            var view = Child("Viewmodel", camGo.transform, new Vector3(0.2f, -0.21f, 0.56f));
            view.transform.localEulerAngles = new Vector3(0f, -4f, 0f);
            view.transform.localScale = Vector3.one * 0.85f;
            var muzzle = BuildRivetDriver(m, view.transform);
            var motion = view.AddComponent<ViewmodelMotion>();
            var flash = Sparks(muzzle, "MuzzleFlash", m.CyanFlat, 8, new Vector2(3f, 6f), new Vector2(0.03f, 0.07f),
                new Vector2(0.02f, 0.04f), 0f, 18f);
            var muzzleLight = PointLight("MuzzleLight", muzzle, new Vector3(0f, 0f, 0.05f), Cyan, 4f, 7f);
            PointLight("ViewmodelLight", camGo.transform, new Vector3(-0.3f, 0.35f, 0.1f), new Color(0.75f, 0.82f, 1f), 1.2f, 1.6f);
            var audio = view.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;

            var weapon = view.AddComponent<HitscanWeapon>();
            Set(weapon, "data", rivet);
            Set(weapon, "muzzle", muzzle);
            Set(weapon, "cameraRig", rig);
            Set(weapon, "viewmodel", motion);
            Set(weapon, "muzzleFlash", flash);
            Set(weapon, "muzzleLight", muzzleLight);
            Set(weapon, "audioSource", audio);

            var controller = go.AddComponent<PlayerController>();
            Set(controller, "settings", movement);
            Set(controller, "cameraPivot", pivot);
            Set(controller, "playerCamera", cam);

            SetLayer(go, Layers.Player);
            foreach (var r in view.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            PrefabUtility.SaveAsPrefabAsset(go, $"{Root}/Prefabs/Player.prefab");
            Object.DestroyImmediate(go);
            return AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Prefabs/Player.prefab");
        }

        /// <summary>Greybox Rivet Driver from primitives (same layout as blender/scripts/sw_rivet_driver.py). Returns the muzzle.</summary>
        static Transform BuildRivetDriver(Mats m, Transform parent)
        {
            var g = Child("RivetDriver", parent).transform;
            var x90 = new Vector3(90f, 0f, 0f);
            Vector3 Cyl(float r, float len) => new Vector3(r * 2f, len * 0.5f, r * 2f);

            Prim(PrimitiveType.Cube, "Receiver", g, Vector3.zero, new Vector3(0.07f, 0.1f, 0.3f), m.Gunmetal);
            Prim(PrimitiveType.Cube, "HousingTop", g, new Vector3(0f, 0.096f, 0.05f), new Vector3(0.064f, 0.012f, 0.22f), m.Steel);
            Prim(PrimitiveType.Cube, "HousingBase", g, new Vector3(0f, 0.054f, 0.05f), new Vector3(0.064f, 0.012f, 0.22f), m.Steel);
            Prim(PrimitiveType.Cylinder, "Coil", g, new Vector3(0f, 0.075f, 0.05f), Cyl(0.017f, 0.2f), m.Cyan, x90);
            Prim(PrimitiveType.Cylinder, "Barrel", g, new Vector3(0f, 0.03f, 0.26f), Cyl(0.022f, 0.24f), m.Steel, x90);
            Prim(PrimitiveType.Cylinder, "Piston", g, new Vector3(0f, -0.025f, 0.24f), Cyl(0.03f, 0.2f), m.Gunmetal, x90);
            Prim(PrimitiveType.Cube, "Tie", g, new Vector3(0f, 0.005f, 0.3f), new Vector3(0.07f, 0.1f, 0.035f), m.Gunmetal);
            Prim(PrimitiveType.Cube, "Head", g, new Vector3(0f, 0.005f, 0.41f), new Vector3(0.078f, 0.095f, 0.07f), m.Gunmetal);
            Prim(PrimitiveType.Cylinder, "MuzzleCore", g, new Vector3(0f, 0.03f, 0.446f), Cyl(0.013f, 0.004f), m.Cyan, x90);
            Prim(PrimitiveType.Cylinder, "Tank", g, new Vector3(0f, 0.005f, -0.25f), Cyl(0.044f, 0.2f), m.Steel, x90);
            Prim(PrimitiveType.Cylinder, "TankCap", g, new Vector3(0f, 0.005f, -0.355f), Cyl(0.034f, 0.02f), m.Gunmetal, x90);
            Prim(PrimitiveType.Cylinder, "Gauge", g, new Vector3(0f, 0.049f, -0.24f), Cyl(0.016f, 0.008f), m.CyanDim);
            Prim(PrimitiveType.Cylinder, "Drum", g, new Vector3(0.056f, -0.015f, 0.02f), Cyl(0.056f, 0.045f), m.Gunmetal, new Vector3(0f, 0f, 90f));
            Prim(PrimitiveType.Cube, "Strip", g, new Vector3(-0.0355f, -0.025f, 0.02f), new Vector3(0.004f, 0.006f, 0.2f), m.Cyan);
            Prim(PrimitiveType.Cube, "Grip", g, new Vector3(0f, -0.1f, -0.085f), new Vector3(0.042f, 0.13f, 0.056f), m.Soot, new Vector3(14f, 0f, 0f));
            Prim(PrimitiveType.Cube, "Palm", g, new Vector3(0f, -0.105f, -0.095f), new Vector3(0.075f, 0.085f, 0.08f), m.Soot, new Vector3(14f, 0f, 0f));
            Prim(PrimitiveType.Cube, "Forearm", g, new Vector3(0.02f, -0.2f, -0.27f), new Vector3(0.09f, 0.09f, 0.3f), m.Gunmetal, new Vector3(30f, 6f, 0f));
            Prim(PrimitiveType.Cube, "ArmStrip", g, new Vector3(0.068f, -0.2f, -0.27f), new Vector3(0.004f, 0.008f, 0.2f), m.Cyan, new Vector3(30f, 6f, 0f));
            return Child("Muzzle", g, new Vector3(0f, 0.03f, 0.46f)).transform;
        }

        // ---------------------------------------------------------------- HUD

        static (PanelSettings, VisualTreeAsset) BuildHudAssets()
        {
            var themePath = $"{Root}/UI/HudTheme.tss";
            if (!File.Exists(themePath))
            {
                File.WriteAllText(themePath, "@import url(\"unity-theme://default\");\n");
                AssetDatabase.ImportAsset(themePath);
            }
            var panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(themePath);
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            panel = Asset(panel, $"{Root}/UI/HudPanel.asset");
            return (panel, AssetDatabase.LoadAssetAtPath<VisualTreeAsset>($"{Root}/UI/Hud.uxml"));
        }

        // ---------------------------------------------------------------- scene

        /// <param name="scene">The URP template scene, already open: it carries the global post-processing volume and the sun.</param>
        static void BuildScene(UnityEngine.SceneManagement.Scene scene, Mats m, Fx fx, WaveSet waves, GameObject playerPrefab,
            PanelSettings panel, VisualTreeAsset hudTree)
        {
            var oldCam = GameObject.Find("Main Camera");
            if (oldCam) Object.DestroyImmediate(oldCam);
            var sun = Object.FindFirstObjectByType<Light>();
            if (sun)
            {
                sun.color = new Color(0.62f, 0.72f, 1f);
                sun.intensity = 0.35f;
                sun.transform.rotation = Quaternion.Euler(62f, -30f, 0f);
            }
            // Enclosed foundry: no sky. Without this, metal reflects Unity's default blue sky and the hall goes grey.
            RenderSettings.skybox = null;
            RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
            RenderSettings.reflectionIntensity = 1f;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.16f, 0.12f, 0.11f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = FogColor;
            RenderSettings.fogDensity = 0.018f;

            var arena = new GameObject("Arena").transform;
            BuildHall(arena, m);
            var spawnRoot = new GameObject("SpawnPoints").transform;
            var points = new[]
            {
                new Vector3(-15f, 3.5f, 16f), new Vector3(15f, 3.5f, 16f), new Vector3(0f, 4.5f, 19f), new Vector3(-16f, 3.5f, 0f),
                new Vector3(16f, 3.5f, 0f), new Vector3(-8f, 4f, 12f), new Vector3(9f, 4f, 10f), new Vector3(0f, 6f, 8f),
            };
            var spawnTransforms = new Transform[points.Length];
            for (var i = 0; i < points.Length; i++)
            {
                spawnTransforms[i] = Child($"Spawn{i}", spawnRoot, points[i]).transform;
                spawnTransforms[i].rotation = Quaternion.LookRotation(-points[i].normalized);
            }

            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.transform.SetPositionAndRotation(new Vector3(0f, 0.05f, -16f), Quaternion.identity);

            var spawner = new GameObject("WaveSpawner").AddComponent<WaveSpawner>();
            Set(spawner, "waves", waves);
            Set(spawner, "spawnFx", fx.Spawn);
            SetArray(spawner, "spawnPoints", spawnTransforms);

            var hudGo = new GameObject("HUD");
            var doc = hudGo.AddComponent<UIDocument>();
            doc.panelSettings = panel;
            doc.visualTreeAsset = hudTree;
            var hud = hudGo.AddComponent<HudController>();
            var director = new GameObject("RunDirector").AddComponent<RunDirector>();
            Set(director, "hud", hud);

            EditorSceneManager.SaveScene(scene, ScenePath);
        }

        /// <summary>The Smelter greybox: 44 x 44 m hall, molten trench, bridges, gantry with ramp, platform, cover, jump pads.</summary>
        static void BuildHall(Transform a, Mats m)
        {
            const float half = 22f, height = 14f;
            const float trenchZ0 = 2f, trenchZ1 = 6f;

            // floor split by the molten trench
            Box("FloorNear", a, new Vector3(0f, -0.5f, (-half + trenchZ0) / 2f), new Vector3(2 * half, 1f, trenchZ0 + half), m.Floor);
            Box("FloorFar", a, new Vector3(0f, -0.5f, (trenchZ1 + half) / 2f), new Vector3(2 * half, 1f, half - trenchZ1), m.Floor);
            Box("TrenchMolten", a, new Vector3(0f, -0.7f, (trenchZ0 + trenchZ1) / 2f), new Vector3(2 * half, 0.2f, trenchZ1 - trenchZ0), m.Molten);
            var hazard = Box("TrenchHazard", a, new Vector3(0f, -0.25f, (trenchZ0 + trenchZ1) / 2f), new Vector3(2 * half, 0.7f, trenchZ1 - trenchZ0), m.Molten);
            Object.DestroyImmediate(hazard.GetComponent<Renderer>());
            hazard.GetComponent<Collider>().isTrigger = true;
            hazard.AddComponent<HazardVolume>();
            foreach (var x in new[] { -8f, 10f })
            {
                Box("Bridge", a, new Vector3(x, -0.1f, (trenchZ0 + trenchZ1) / 2f), new Vector3(3f, 0.2f, trenchZ1 - trenchZ0 + 0.6f), m.Steel);
                foreach (var side in new[] { -1.45f, 1.45f })
                    Box("BridgeRail", a, new Vector3(x + side, 0.9f, (trenchZ0 + trenchZ1) / 2f), new Vector3(0.08f, 0.08f, trenchZ1 - trenchZ0 + 0.4f), m.Steel);
            }
            for (var x = -18f; x <= 18f; x += 12f)
                PointLight("TrenchGlow", a, new Vector3(x, 0.6f, (trenchZ0 + trenchZ1) / 2f), Molten, 18f, 14f);

            // shell
            foreach (var sx in new[] { -1f, 1f })
                Box("WallSide", a, new Vector3(sx * (half + 0.5f), height / 2f, 0f), new Vector3(1f, height, 2 * half + 2f), m.Wall);
            Box("WallBack", a, new Vector3(0f, height / 2f, half + 0.5f), new Vector3(2 * half + 2f, height, 1f), m.Wall);
            Box("WallFront", a, new Vector3(0f, height / 2f, -half - 0.5f), new Vector3(2 * half + 2f, height, 1f), m.Wall);
            Box("Roof", a, new Vector3(0f, height + 0.5f, 0f), new Vector3(2 * half + 2f, 1f, 2 * half + 2f), m.Soot);
            foreach (var z in new[] { -15f, -5f, 10f, 18f })
            {
                Box("BeamX", a, new Vector3(0f, height - 1.5f, z), new Vector3(2 * half, 1.2f, 0.9f), m.Gunmetal, false);
                foreach (var sx in new[] { -1f, 1f })
                {
                    Box("Pillar", a, new Vector3(sx * (half - 1.4f), height / 2f, z), new Vector3(1.8f, height, 1.8f), m.Soot);
                    Box("Collar", a, new Vector3(sx * (half - 1.4f), 0.4f, z), new Vector3(2.1f, 0.6f, 2.1f), m.Steel);
                }
            }

            // furnace mouth: the focal point on the back wall
            Prim(PrimitiveType.Cylinder, "FurnaceRing", a, new Vector3(0f, 6.5f, half - 0.15f), new Vector3(9f, 0.15f, 9f), m.Steel, new Vector3(90f, 0f, 0f));
            Prim(PrimitiveType.Cylinder, "FurnaceCore", a, new Vector3(0f, 6.5f, half - 0.3f), new Vector3(7.8f, 0.05f, 7.8f), m.Molten, new Vector3(90f, 0f, 0f));
            for (var i = 0; i < 4; i++)
                Box("FurnaceBar", a, new Vector3(0f, 6.5f, half - 0.45f), new Vector3(8.2f, 0.35f, 0.3f), m.Gunmetal, false)
                    .transform.localRotation = Quaternion.Euler(0f, 0f, i * 45f);
            PointLight("FurnaceLight", a, new Vector3(0f, 6.5f, half - 3f), Molten, 60f, 40f);

            // crucible pouring into the trench
            Prim(PrimitiveType.Cylinder, "Crucible", a, new Vector3(13f, 9f, 4f), new Vector3(3.6f, 1.2f, 3.6f), m.Gunmetal, new Vector3(0f, 0f, 18f));
            Prim(PrimitiveType.Cylinder, "Pour", a, new Vector3(11.4f, 4.2f, 4f), new Vector3(0.55f, 4.6f, 0.55f), m.Molten);
            PointLight("PourLight", a, new Vector3(11.4f, 2f, 3f), Ember, 25f, 18f);

            // left gantry with a ramp up from the spawn side
            const float gx = -half + 3.5f;
            Box("Gantry", a, new Vector3(gx, 4.5f, 2f), new Vector3(3f, 0.25f, 36f), m.Floor);
            Box("GantryRail", a, new Vector3(gx + 1.45f, 5.5f, 2f), new Vector3(0.08f, 0.08f, 36f), m.Steel, false); // no collider: the ramp landing joins from this side
            for (var z = -14f; z <= 18f; z += 8f)
                Prim(PrimitiveType.Cylinder, "GantryStrut", a, new Vector3(gx + 1f, 2.2f, z), new Vector3(0.25f, 2.2f, 0.25f), m.Gunmetal, default, true);
            Box("Ramp", a, new Vector3(gx + 3f, 2.25f, -10.5f), new Vector3(3f, 0.3f, 11.2f), m.Steel).transform.localRotation = Quaternion.Euler(-24f, 0f, 0f);
            Box("RampLanding", a, new Vector3(gx + 3f, 4.5f, -4.4f), new Vector3(3f, 0.25f, 2.4f), m.Floor);

            // far platform, reachable with a jump
            Box("Platform", a, new Vector3(6f, 0.75f, 13f), new Vector3(8f, 1.5f, 6f), m.Gunmetal);
            Box("PlatformLip", a, new Vector3(6f, 1.55f, 10.05f), new Vector3(8f, 0.1f, 0.1f), m.CyanDim, false);

            // cover
            Box("CoverLow", a, new Vector3(-6f, 0.6f, -8f), new Vector3(3f, 1.2f, 1.2f), m.Soot);
            Box("CoverTall", a, new Vector3(6f, 1.1f, -6f), new Vector3(1.4f, 2.2f, 1.4f), m.Gunmetal);
            Box("CoverFarA", a, new Vector3(-10f, 0.9f, 13f), new Vector3(2f, 1.8f, 2f), m.Gunmetal);
            Prim(PrimitiveType.Cylinder, "Tank", a, new Vector3(16f, 1.4f, 14f), new Vector3(2.6f, 1.4f, 2.6f), m.Soot, default, true);

            // jump pads (cyan = yours)
            foreach (var p in new[] { new Vector3(-13f, 0f, -12f), new Vector3(2f, 0f, 16f) })
            {
                Prim(PrimitiveType.Cylinder, "JumpPadBase", a, p + new Vector3(0f, 0.05f, 0f), new Vector3(2.2f, 0.05f, 2.2f), m.Gunmetal, default, true);
                var pad = Prim(PrimitiveType.Cylinder, "JumpPad", a, p + new Vector3(0f, 0.12f, 0f), new Vector3(1.6f, 0.02f, 1.6f), m.Cyan, default, true);
                Object.DestroyImmediate(pad.GetComponent<Collider>());
                var trigger = pad.AddComponent<BoxCollider>();
                trigger.isTrigger = true;
                trigger.size = new Vector3(1f, 40f, 1f); // tall in local space: catches the player stepping on
                pad.AddComponent<JumpPad>();
                PointLight("JumpPadLight", a, p + new Vector3(0f, 1f, 0f), Cyan, 2f, 5f);
            }

            // cool fill so the spawn side isn't black
            PointLight("FillCool", a, new Vector3(0f, 8f, -14f), new Color(0.5f, 0.65f, 1f), 14f, 32f);
            foreach (var p in new[] { new Vector3(-12f, 9f, -6f), new Vector3(12f, 9f, -6f), new Vector3(-12f, 9f, 14f), new Vector3(12f, 9f, 14f) })
                PointLight("HangingLamp", a, p, new Color(1f, 0.78f, 0.55f), 12f, 22f);

            // Realtime probe so metal reflects the hall's own glow instead of nothing.
            var probe = Child("ReflectionProbe", a, new Vector3(0f, 4f, 0f)).AddComponent<ReflectionProbe>();
            probe.mode = UnityEngine.Rendering.ReflectionProbeMode.Realtime;
            probe.refreshMode = UnityEngine.Rendering.ReflectionProbeRefreshMode.OnAwake;
            probe.size = new Vector3(2 * half, height, 2 * half);
            probe.resolution = 128;
        }
    }
}
