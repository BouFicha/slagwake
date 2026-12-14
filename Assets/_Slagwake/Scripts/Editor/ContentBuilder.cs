using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using static Slagwake.Editor.BuildKit;

namespace Slagwake.Editor
{
    /// <summary>
    /// Builds everything the missions share from code: effects, weapon and soldier data, the player (camera, both
    /// weapons with their arms), the Ash Legion soldier (animator, hit zones, AI) and the HUD assets.
    /// Rebuilding overwrites generated prefabs but keeps tuned data assets.
    /// </summary>
    public static class ContentBuilder
    {
        public const string PrefabDir = Root + "/Prefabs";
        public const string DataDir = Root + "/Data";

        public sealed class Content
        {
            public GameObject Player;
            public Enemy Soldier;
            public PanelSettings Panel;
            public VisualTreeAsset Hud;
            public PooledFx Explosion;
            public AudioClip RadioClick;
        }

        [MenuItem("Slagwake/Build Content")]
        public static void BuildMenu() => Build();

        public static Content Build()
        {
            EnsureLayers();
            ConfigurePipeline();
            Folder(PrefabDir + "/Fx");
            Folder(DataDir);
            var fx = BuildFx();
            var audio = AudioLibrary.Load();

            var rifle = CreateIfMissing<WeaponData>($"{DataDir}/M38Rifle.asset", w =>
            {
                w.displayName = "M38 Rifle";
                w.tuning = new WeaponTuning
                {
                    damage = 110f, headMultiplier = 2.5f, hipSpread = 2.6f, aimSpread = 0.04f, moveSpread = 2f,
                    fireInterval = 1.1f, magazine = 5, reserve = 30, reloadTime = 2.7f, aimTime = 0.3f,
                    aimFovScale = 0.28f, scoped = true, recoilPitch = 5.5f, recoilYaw = 1.2f, viewKick = 0.07f,
                    fireTrauma = 0.2f, killTrauma = 0.1f,
                };
            });
            var pistol = CreateIfMissing<WeaponData>($"{DataDir}/P9Pistol.asset", w =>
            {
                w.displayName = "P9 Pistol";
                w.tuning = new WeaponTuning
                {
                    damage = 38f, headMultiplier = 2.2f, hipSpread = 1.4f, aimSpread = 0.25f, moveSpread = 1.2f,
                    fireInterval = 0.16f, magazine = 8, reserve = 40, reloadTime = 1.7f, aimTime = 0.16f,
                    aimFovScale = 0.82f, recoilPitch = 2.6f, recoilYaw = 0.8f, viewKick = 0.04f, fireTrauma = 0.08f,
                };
            });
            foreach (var w in new[] { rifle, pistol })
            {
                w.tracer = fx.Tracer;
                w.impactFx = fx.Impact;
                w.enemyImpactFx = fx.Flesh;
                w.emptyClip = audio.Empty;
                w.hitClip = null;
                w.killClip = null;
            }
            rifle.action = WeaponAction.Bolt;
            rifle.fireClip = audio.RifleShot;
            (rifle.boltOpenClip, rifle.boltCloseClip, rifle.loadClip, rifle.unloadClip, rifle.releaseClip) =
                (audio.BoltOpen, audio.BoltClose, audio.ClipLoad, null, null);
            pistol.action = WeaponAction.Slide;
            pistol.fireClip = audio.PistolShot;
            (pistol.boltOpenClip, pistol.boltCloseClip, pistol.loadClip, pistol.unloadClip, pistol.releaseClip) =
                (null, null, audio.MagIn, audio.MagOut, audio.SlideRelease);
            EditorUtility.SetDirty(rifle);
            EditorUtility.SetDirty(pistol);
            var soldierData = CreateIfMissing<SoldierData>($"{DataDir}/AshLegionRifleman.asset", d =>
            {
                d.displayName = "Ash Legion rifleman";
                d.maxHealth = 100f;
            });
            soldierData.tracer = fx.EnemyTracer;
            soldierData.impactFx = fx.Impact;
            soldierData.fireClip = audio.CarbineShot;
            soldierData.deathClip = null;
            EditorUtility.SetDirty(soldierData);

            var movement = CreateIfMissing<MovementSettings>($"{DataDir}/Movement.asset", null);
            var content = new Content
            {
                Soldier = BuildSoldier(soldierData, BuildSoldierAnimator(), fx),
                Player = BuildPlayer(movement, rifle, pistol, fx, audio),
                Explosion = fx.Explosion,
                RadioClick = audio.RadioClick,
            };
            (content.Panel, content.Hud) = HudAssets();
            AssetDatabase.SaveAssets();
            return content;
        }

        // ---------------------------------------------------------------- project setup

        static void EnsureLayers()
        {
            var tags = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            var layers = tags.FindProperty("layers");
            layers.GetArrayElementAtIndex(Layers.Player).stringValue = "Player";
            layers.GetArrayElementAtIndex(Layers.Enemy).stringValue = "Enemy";
            layers.GetArrayElementAtIndex(Layers.Projectile).stringValue = "Projectile";
            layers.GetArrayElementAtIndex(Layers.Viewmodel).stringValue = "Viewmodel";
            tags.ApplyModifiedPropertiesWithoutUndo();
            for (var i = 0; i < 32; i++) Physics.IgnoreLayerCollision(Layers.Viewmodel, i, true);
        }

        /// <summary>PC quality: longer shadow distance for open maps, HDR grading.</summary>
        static void ConfigurePipeline()
        {
            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            if (!asset) return;
            asset.shadowDistance = 110f;
            asset.colorGradingMode = ColorGradingMode.HighDynamicRange;
            EditorUtility.SetDirty(asset);
        }

        // ---------------------------------------------------------------- effects

        sealed class Fx
        {
            public Tracer Tracer, EnemyTracer;
            public PooledFx Impact, Flesh, Explosion;
            public GameObject MuzzleFlash;
        }

        static Fx BuildFx()
        {
            var dir = PrefabDir + "/Fx";
            var dot = SoftDot();
            var flash = Particle("FX_Flash", new Color(1f, 0.72f, 0.38f, 1f), true, dot);
            var smoke = Particle("FX_Smoke", new Color(0.55f, 0.53f, 0.5f, 0.35f), false, dot);
            var dust = Particle("FX_Dust", new Color(0.42f, 0.39f, 0.35f, 0.55f), false, dot);
            var spark = Particle("FX_Spark", new Color(1f, 0.62f, 0.25f, 1f), true, dot);
            var blood = Particle("FX_Blood", new Color(0.28f, 0.03f, 0.02f, 0.85f), false, dot);
            var tracerMat = Particle("FX_Tracer", new Color(1f, 0.78f, 0.45f, 0.55f), true);
            var fire = Particle("FX_Fire", new Color(1f, 0.55f, 0.2f, 1f), true, dot);
            var blackSmoke = Particle("FX_BlackSmoke", new Color(0.09f, 0.085f, 0.08f, 0.75f), false, dot);

            Tracer MakeTracer(string name, float width)
            {
                var go = new GameObject(name);
                var line = go.AddComponent<LineRenderer>();
                line.sharedMaterial = tracerMat;
                line.widthCurve = AnimationCurve.Linear(0f, width * 0.3f, 1f, width);
                line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                var t = go.AddComponent<Tracer>();
                Set(t, "lifetime", 0.4f);
                Set(t, "speed", 600f);
                Set(t, "length", 9f);
                return SavePrefab<Tracer>(go, $"{dir}/{name}.prefab");
            }

            PooledFx Puff(string name, float lifetime, params System.Action<Transform>[] parts)
            {
                var go = new GameObject(name);
                foreach (var p in parts) p(go.transform);
                var fx = go.AddComponent<PooledFx>();
                Set(fx, "lifetime", lifetime);
                return SavePrefab<PooledFx>(go, $"{dir}/{name}.prefab");
            }

            var muzzle = new GameObject("MuzzleFlash");
            Burst(muzzle.transform, "Flash", flash, 3, new Vector2(0.5f, 2f), new Vector2(0.03f, 0.05f), new Vector2(0.12f, 0.28f), 0f, 12f, false);
            Burst(muzzle.transform, "Smoke", smoke, 6, new Vector2(0.3f, 1.2f), new Vector2(0.6f, 1.3f), new Vector2(0.1f, 0.25f), -0.05f, 18f, false, grow: 4f);
            var muzzlePrefab = PrefabUtility.SaveAsPrefabAsset(muzzle, $"{dir}/MuzzleFlash.prefab");
            Object.DestroyImmediate(muzzle);

            return new Fx
            {
                Tracer = MakeTracer("Tracer", 0.018f),
                EnemyTracer = MakeTracer("EnemyTracer", 0.022f),
                MuzzleFlash = muzzlePrefab,
                Impact = Puff("ImpactDust", 1.6f,
                    t => Burst(t, "Dust", dust, 8, new Vector2(0.4f, 1.6f), new Vector2(0.5f, 1.4f), new Vector2(0.08f, 0.22f), -0.02f, 35f, false, grow: 3f),
                    t => Burst(t, "Sparks", spark, 6, new Vector2(2f, 6f), new Vector2(0.08f, 0.22f), new Vector2(0.01f, 0.02f), 1f, 30f, true)),
                Flesh = Puff("ImpactFlesh", 1.2f,
                    t => Burst(t, "Mist", blood, 7, new Vector2(0.4f, 1.4f), new Vector2(0.25f, 0.6f), new Vector2(0.08f, 0.18f), 0.3f, 30f, false, grow: 2.5f),
                    t => Burst(t, "Drops", blood, 8, new Vector2(1.5f, 3.5f), new Vector2(0.3f, 0.6f), new Vector2(0.015f, 0.03f), 1f, 25f, false)),
                Explosion = Puff("Explosion", 9f,
                    t => Burst(t, "Fireball", fire, 26, new Vector2(2f, 9f), new Vector2(0.4f, 0.9f), new Vector2(1.2f, 2.6f), -0.1f, 80f, false, grow: 2f),
                    t => Burst(t, "Smoke", blackSmoke, 30, new Vector2(1f, 5f), new Vector2(4f, 8f), new Vector2(1.5f, 3f), -0.08f, 60f, false, grow: 4f),
                    t => Burst(t, "Debris", spark, 40, new Vector2(6f, 18f), new Vector2(0.6f, 1.6f), new Vector2(0.02f, 0.05f), 1f, 70f, true),
                    t => FlashLight(t)),
            };
        }

        static void FlashLight(Transform t)
        {
            var l = PointLight("Flash", t, Vector3.up, new Color(1f, 0.6f, 0.3f), 60f, 40f);
            var fade = l.gameObject.AddComponent<LightFade>();
            Set(fade, "duration", 0.9f);
        }

        static ParticleSystem Burst(Transform parent, string name, Material mat, int count, Vector2 speed, Vector2 lifetime,
            Vector2 size, float gravity, float cone, bool stretch, float grow = 0f)
        {
            var go = Child(name, parent);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 0.1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime.x, lifetime.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = count * 2;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = cone;
            shape.radius = 0.02f;
            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = !stretch;
            limit.drag = 2.5f;
            limit.dampen = 0.15f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var grad = new Gradient();
            grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.3f), new GradientAlphaKey(0f, 1f) });
            col.color = grad;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, grow > 0f ? AnimationCurve.Linear(0f, 1f, 1f, grow) : AnimationCurve.Linear(0f, 1f, 1f, 0.2f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = stretch ? ParticleSystemRenderMode.Stretch : ParticleSystemRenderMode.Billboard;
            r.velocityScale = stretch ? 0.03f : 0f;
            r.lengthScale = 1f;
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return ps;
        }

        static T SavePrefab<T>(GameObject go, string path) where T : Component
        {
            var asset = PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return asset.GetComponent<T>();
        }

        // ---------------------------------------------------------------- player

        static GameObject BuildPlayer(MovementSettings movement, WeaponData rifle, WeaponData pistol, Fx fx, AudioLibrary audio)
        {
            var go = new GameObject("Player") { tag = "Player" };
            var cc = go.AddComponent<CharacterController>();
            cc.height = movement.tuning.standHeight;
            cc.radius = 0.32f;
            cc.center = new Vector3(0f, cc.height * 0.5f, 0f);
            cc.stepOffset = 0.4f;
            cc.slopeLimit = 48f;
            cc.skinWidth = 0.03f;
            Set(go.AddComponent<Health>(), "max", 100f);
            go.AddComponent<HealthRegen>();
            var steps = go.AddComponent<AudioSource>();
            steps.playOnAwake = false;
            steps.spatialBlend = 0f;
            steps.volume = 0.55f;
            var footsteps = go.AddComponent<PlayerAudio>();
            Set(footsteps, "source", steps);
            SetArray(footsteps, "steps", audio.Steps.Cast<Object>().ToArray());
            Set(footsteps, "land", audio.Land);
            Set(footsteps, "hurt", audio.Hurt);

            var pivot = Child("CameraPivot", go.transform, new Vector3(0f, movement.tuning.eyeHeight, 0f)).transform;
            var camGo = Child("PlayerCamera", pivot);
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 1500f;
            cam.fieldOfView = 60f;
            cam.cullingMask = ~(1 << Layers.Viewmodel);
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.antialiasingQuality = AntialiasingQuality.High;
            camGo.AddComponent<AudioListener>();
            var rig = camGo.AddComponent<CameraRig>();

            // the viewmodel draws in its own overlay camera: never clips into walls, unaffected by scope zoom
            var vmCamGo = Child("ViewmodelCamera", camGo.transform);
            var vmCam = vmCamGo.AddComponent<Camera>();
            vmCam.nearClipPlane = 0.01f;
            vmCam.farClipPlane = 5f;
            vmCam.fieldOfView = 52f;
            vmCam.cullingMask = 1 << Layers.Viewmodel;
            var vmData = vmCamGo.AddComponent<UniversalAdditionalCameraData>();
            vmData.renderType = CameraRenderType.Overlay;
            vmData.renderShadows = false;
            camData.cameraStack.Add(vmCam);

            // spent cases fly as world objects (outside the viewmodel layer), so they land where they look like they land
            var brass = Plain("Brass", new Color(0.8f, 0.6f, 0.3f), 0.72f, 1f);
            var rifleShells = Shells("RifleShells", go.transform, CaseMesh("RifleCase", 0.0062f, 0.0046f, 0.054f), brass, audio.Tinks);
            var pistolShells = Shells("PistolShells", go.transform, CaseMesh("PistolCase", 0.0049f, 0.0047f, 0.019f), brass, audio.Tinks);

            var holderGo = Child("Weapons", camGo.transform);
            var motion = holderGo.AddComponent<ViewmodelMotion>();
            var rifleW = BuildViewmodel(holderGo.transform, "Rifle", rifle, fx, "bolt_action_rifle_7_62", "Arms/rifle_arms.glb",
                hide: new[] { "_bullet", "_bolt_b" }, keep: null, hipOffset: new Vector3(0.11f, -0.12f, 0.18f),
                rifleShells, vmCam, (w, model, arms) => RigRifle(w, model, arms, brass));
            var pistolW = BuildViewmodel(holderGo.transform, "Pistol", pistol, fx, "service_pistol", "Arms/pistol_arms.glb",
                hide: null, keep: new[] { "pistol_a", "slide_a", "hammer_a", "trigger_a", "magazine_loaded" },
                hipOffset: new Vector3(0.09f, -0.07f, -0.12f), pistolShells, vmCam, RigPistol);
            var holder = holderGo.AddComponent<WeaponHolder>();
            SetArray(holder, "weapons", new Object[] { rifleW, pistolW });
            Set(holder, "cameraRig", rig);

            var controller = go.AddComponent<PlayerController>();
            Set(controller, "settings", movement);
            Set(controller, "cameraPivot", pivot);
            Set(controller, "playerCamera", cam);

            SetLayer(go, Layers.Player);
            SetLayer(holderGo, Layers.Viewmodel);
            foreach (var r in holderGo.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var path = $"{PrefabDir}/Player.prefab";
            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
            return AssetDatabase.LoadAssetAtPath<GameObject>(path);
        }

        /// <summary>
        /// One weapon in hand: the Poly Haven gun and our baked arms share the gun's glTF frame, so both sit at the
        /// identity under one pivot. The arms file's "Eye" empty sets the aim pose: it lands on the camera, looking
        /// down the sights toward "Muzzle".
        /// </summary>
        static Material Blued(Material m, string modelId)
        {
            var tex = m && m.HasProperty("baseColorTexture") ? m.GetTexture("baseColorTexture") : null;
            var stem = tex ? $"{BuildKit.Baked}/Guns/{tex.name.Split("_diff_")[0]}" : null;
            var blued = tex ? AssetDatabase.LoadAssetAtPath<Texture2D>($"{stem}_blued.png") : null;
            if (!blued) return m;
            var copy = new Material(m) { name = $"VM_{modelId}_{m.name}" };
            copy.SetTexture("baseColorTexture", blued);
            var rough = AssetDatabase.LoadAssetAtPath<Texture2D>($"{stem}_arm_blued.png");
            if (rough && copy.HasProperty("metallicRoughnessTexture"))
            {
                copy.SetTexture("metallicRoughnessTexture", rough);
                copy.SetTexture("occlusionTexture", rough); // same packing as glTF wants: occlusion in R
                copy.EnableKeyword("_OCCLUSION");
            }
            return Asset(copy, $"{Generated}/Materials/{copy.name}.mat");
        }

        static HitscanWeapon BuildViewmodel(Transform holder, string name, WeaponData data, Fx fx, string modelId,
            string armsPath, string[] hide, string[] keep, Vector3 hipOffset, ShellEjector shells, Camera viewCam,
            System.Action<HitscanWeapon, GameObject, GameObject> rig)
        {
            var root = Child(name, holder);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(Model(modelId), root.transform);
            var arms = (GameObject)PrefabUtility.InstantiatePrefab(BakedModel(armsPath), root.transform);
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t == model.transform) continue;
                var off = (hide != null && hide.Any(h => t.name.Contains(h)))
                          || (keep != null && t.GetComponent<Renderer>() && !keep.Any(k => t.name.Contains(k)));
                if (off) t.gameObject.SetActive(false);
            }
            // the Poly Haven guns have bare-steel albedo that reads as chrome; swap in the blued bake (tools/bake_assets.py guns)
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                r.sharedMaterials = r.sharedMaterials.Select(m => Blued(m, modelId)).ToArray();
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
            var eye = FindDeep(arms.transform, "Eye");
            var muzzle = FindDeep(arms.transform, "Muzzle");

            // aim pose: the eye on the camera origin, the eye->muzzle line straight ahead (in the weapon root's space)
            var eyeL = root.transform.InverseTransformPoint(eye.position);
            var forward = (root.transform.InverseTransformPoint(muzzle.position) - eyeL).normalized;
            var aimRot = Quaternion.Inverse(Quaternion.LookRotation(forward, Vector3.up));
            var aimPos = -(aimRot * eyeL);

            var flashGo = (GameObject)PrefabUtility.InstantiatePrefab(fx.MuzzleFlash, muzzle);
            flashGo.transform.localPosition = Vector3.zero;
            flashGo.transform.rotation = root.transform.rotation * Quaternion.LookRotation(forward);
            var light = PointLight("MuzzleLight", muzzle, new Vector3(0f, 0f, 0f), new Color(1f, 0.7f, 0.4f), 6f, 9f);
            light.enabled = false;
            var audio = root.AddComponent<AudioSource>();
            audio.playOnAwake = false;
            audio.spatialBlend = 0f;

            var w = root.AddComponent<HitscanWeapon>();
            Set(w, "data", data);
            Set(w, "muzzle", muzzle);
            Set(w, "muzzleFlash", flashGo.GetComponentInChildren<ParticleSystem>());
            Set(w, "muzzleLight", light);
            Set(w, "audioSource", audio);
            w.aimPosition = aimPos;
            w.aimEuler = aimRot.eulerAngles;
            w.hipPosition = aimPos + hipOffset;
            w.hipEuler = (Quaternion.Euler(1.5f, -3f, -2f) * aimRot).eulerAngles;
            Set(w, "shells", shells);
            Set(w, "viewCamera", viewCam);
            // the arms are skinned now: the hand moves, so their bounds must follow the bones
            foreach (var smr in arms.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
            root.transform.localPosition = w.hipPosition;
            root.transform.localRotation = Quaternion.Euler(w.hipEuler);
            // rigging moves the gun's parts under new pivots, which a linked model instance doesn't allow
            PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            rig(w, model, arms);
            return w;
        }

        // ---------------------------------------------------------------- moving parts

        static Vector3[] WorldVerts(Transform t) => t.GetComponentsInChildren<MeshFilter>(true)
            .SelectMany(f => f.sharedMesh.vertices.Select(v => f.transform.TransformPoint(v))).ToArray();

        static Vector3 Mean(System.Collections.Generic.IEnumerable<Vector3> pts)
        {
            var sum = Vector3.zero;
            var n = 0;
            foreach (var p in pts) { sum += p; n++; }
            return sum / Mathf.Max(1, n);
        }

        static Transform Part(GameObject model, string suffix) =>
            model.GetComponentsInChildren<Transform>(true).First(t => t.name.EndsWith(suffix));

        static Transform Spot(string name, Transform parent, Vector3 pos, Quaternion rot)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.SetPositionAndRotation(pos, rot);
            return t;
        }

        /// <summary>
        /// The rifle: the bolt turns about its own axis and slides along it, the right hand works it on IK, a stripper
        /// clip of five rounds goes in above the open action, and the case leaves the port as the bolt comes back.
        /// </summary>
        static void RigRifle(HitscanWeapon w, GameObject model, GameObject arms, Material brass)
        {
            var root = w.transform;
            var rig = w.gameObject.AddComponent<WeaponRig>();
            var muzzle = FindDeep(arms.transform, "Muzzle");
            var bolt = Part(model, "_bolt_a");
            var up = model.transform.up;
            var axis = bolt.TransformDirection(Vector3.right); // the bolt node sits on its own axis, along the rifle
            if (Vector3.Dot(axis, muzzle.position - bolt.position) < 0f) axis = -axis;
            var right = Vector3.Cross(up, axis).normalized;
            Vector3 Off(Vector3 p)
            {
                var d = p - bolt.position;
                return d - axis * Vector3.Dot(d, axis);
            }
            var pts = WorldVerts(bolt);
            var knob = Mean(pts.OrderByDescending(p => Off(p).sqrMagnitude).Take(24));
            var front = pts.Max(p => Vector3.Dot(p - bolt.position, axis));

            var pivot = new GameObject("BoltPivot").transform;
            pivot.SetParent(bolt.parent, false);
            pivot.position = bolt.position;
            bolt.SetParent(pivot, true);
            const float lift = 80f, travel = 0.075f;
            var shaft = Off(knob);
            var sign = Vector3.Dot(Quaternion.AngleAxis(lift, axis) * shaft, up) >= Vector3.Dot(Quaternion.AngleAxis(-lift, axis) * shaft, up) ? 1f : -1f;
            Set(rig, "boltPivot", pivot);
            Set(rig, "boltAxis", pivot.parent.InverseTransformDirection(axis).normalized);
            Set(rig, "boltLiftDegrees", lift * sign);
            Set(rig, "boltTravel", travel);

            // the case comes out of the chamber just ahead of the open bolt face, up and to the right
            var face = bolt.position + axis * (front - travel);
            Set(w, "ejectPort", Spot("EjectPort", root, face + axis * 0.03f + right * 0.01f + up * 0.012f,
                Quaternion.LookRotation((right + up * 0.9f - axis * 0.25f).normalized, up)));

            // the hand: a closed fist turned as little as possible so the thing it holds runs through it
            var upper = FindDeep(arms.transform, "DEF-upper_arm.R");
            var fore = FindDeep(arms.transform, "DEF-forearm.R");
            var hand = FindDeep(arms.transform, "DEF-hand.R");
            Set(rig, "upperArm", upper);
            Set(rig, "foreArm", fore);
            Set(rig, "hand", hand);
            var fist = Mean(new[] { "f_index", "f_middle", "f_ring", "f_pinky" }
                .SelectMany(f => new[] { $"DEF-{f}.01.R", $"DEF-{f}.02.R" }).Select(n => FindDeep(arms.transform, n).position));
            var shoulder = upper.position;
            var palm = fist - hand.position;
            Transform Grasp(string name, Transform parent, Vector3 at)
            {
                // the fist closes on the point with the wrist back toward the shoulder (a bent arm, the elbow low),
                // the hand turned as little as possible from how it holds the grip
                var toward = (at - shoulder).normalized;
                var turn = Quaternion.FromToRotation(palm.normalized, toward);
                return Spot(name, parent, at - toward * palm.magnitude, turn * hand.rotation);
            }
            Set(rig, "boltSpot", Grasp("HandOnBolt", pivot, knob));
            var holder = root.parent;
            Set(rig, "pouchSpot", Spot("HandAtPouch", root, hand.position + holder.TransformVector(new Vector3(0.05f, -0.24f, -0.1f)),
                Quaternion.AngleAxis(-50f, holder.forward) * hand.rotation));

            // five rounds stacked in a clip, standing in the charger guide over the open action
            var bullet = Part(model, "_bullet_54mm");
            var rim = face + axis * 0.004f;
            var lowest = rim + axis * 0.0385f + up * 0.024f;
            const float pitch = 0.0122f;
            var clip = Spot("StripperClip", root, lowest + up * (pitch * 2f), bullet.rotation);
            var rounds = Spot("Rounds", clip, clip.position, clip.rotation);
            for (var i = 0; i < 5; i++)
            {
                var b = Object.Instantiate(bullet.gameObject, rounds);
                b.name = $"Round{i}";
                b.SetActive(true);
                b.transform.SetPositionAndRotation(lowest + up * (pitch * i) + right * (i % 2 == 0 ? 0.0015f : -0.0015f), bullet.rotation);
                foreach (var r in b.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = brass;
            }
            var strip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(strip.GetComponent<Collider>());
            strip.name = "Strip";
            strip.transform.SetParent(clip, false);
            strip.transform.SetPositionAndRotation(rim - axis * 0.0015f + up * (pitch * 2f), Quaternion.LookRotation(axis, up));
            strip.transform.localScale = new Vector3(0.013f, 0.066f, 0.0025f);
            strip.GetComponent<Renderer>().sharedMaterial = Plain("ClipSteel", new Color(0.18f, 0.18f, 0.19f), 0.45f, 0.9f);
            Set(rig, "clip", clip);
            Set(rig, "rounds", rounds);
            Set(rig, "roundsTravel", clip.InverseTransformVector(-up * 0.085f));
            Set(rig, "clipSpot", Grasp("HandOnClip", rounds, lowest + up * (pitch * 4f + 0.03f)));
            clip.gameObject.SetActive(false); // the rig shows it while loading; hidden, it stays out of map shots too
        }

        /// <summary>The pistol: the slide kicks back with each shot and the magazine drops out and goes home on a reload.</summary>
        static void RigPistol(HitscanWeapon w, GameObject model, GameObject arms)
        {
            var root = w.transform;
            var rig = w.gameObject.AddComponent<WeaponRig>();
            var muzzle = FindDeep(arms.transform, "Muzzle");
            var slide = Part(model, "_slide_a");
            var up = model.transform.up;
            var fwd = muzzle.position - slide.position;
            fwd = (fwd - up * Vector3.Dot(fwd, up)).normalized;
            var right = Vector3.Cross(up, fwd).normalized;
            Set(rig, "slide", slide);
            Set(rig, "slideBack", slide.parent.InverseTransformVector(-fwd * 0.03f));

            // the fetched model lays the magazine out beside the gun: seat it in the grip
            var mag = Part(model, "_magazine_loaded");
            mag.localPosition = Part(model, "_pistol_a").localPosition;
            var pts = WorldVerts(mag);
            var top = Mean(pts.OrderByDescending(p => Vector3.Dot(p, up)).Take(40));
            var bottom = Mean(pts.OrderBy(p => Vector3.Dot(p, up)).Take(40));
            Set(rig, "magazine", mag);
            Set(rig, "magazineOut", mag.parent.InverseTransformVector((bottom - top).normalized * 0.2f));
            Set(w, "ejectPort", Spot("EjectPort", root, slide.position + right * 0.012f + up * 0.008f,
                Quaternion.LookRotation((right + up * 0.8f - fwd * 0.3f).normalized, up)));
        }

        static Mesh CaseMesh(string name, float r0, float r1, float length)
        {
            var m = Geo.Cylinder(r0, r1, length, 1f, 10);
            m.vertices = m.vertices.Select(v => v - Vector3.up * (length * 0.5f)).ToArray(); // spin about its middle
            m.RecalculateBounds();
            m.name = name;
            return Geo.Save(m, $"{Generated}/Meshes/{name}.asset");
        }

        /// <summary>A world-space mesh particle system for spent cases: they bounce off the world and tink.</summary>
        static ShellEjector Shells(string name, Transform parent, Mesh mesh, Material mat, AudioClip[] tinks)
        {
            var go = Child(name, parent);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = false;
            main.duration = 1f;
            main.startLifetime = 6f;
            main.startSpeed = 0f;
            main.startSize = 1f;
            main.startRotation3D = true;
            main.gravityModifier = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 30;
            var emission = ps.emission;
            emission.enabled = false;
            var shape = ps.shape;
            shape.enabled = false;
            var col = ps.collision;
            col.enabled = true;
            col.type = ParticleSystemCollisionType.World;
            col.mode = ParticleSystemCollisionMode.Collision3D;
            col.quality = ParticleSystemCollisionQuality.High;
            col.dampen = 0.45f;
            col.bounce = 0.35f;
            col.lifetimeLoss = 0f;
            col.radiusScale = 0.012f;
            col.collidesWith = ~((1 << Layers.Player) | (1 << Layers.Viewmodel) | (1 << Layers.Projectile) | (1 << Layers.Enemy));
            col.sendCollisionMessages = true;
            // spin while flying, settle when slow
            var spin = ps.rotationBySpeed;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(16f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            spin.y = new ParticleSystem.MinMaxCurve(7f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            spin.z = new ParticleSystem.MinMaxCurve(22f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            spin.range = new Vector2(0f, 3f);
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(0.92f, 1f), new Keyframe(1f, 0f)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            r.mesh = mesh;
            r.sharedMaterial = mat;
            r.alignment = ParticleSystemRenderSpace.World;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var tink = Child("Tink", go.transform);
            var src = tink.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.minDistance = 1f;
            src.maxDistance = 20f;
            src.volume = 0.45f;
            var e = go.AddComponent<ShellEjector>();
            Set(e, "source", src);
            SetArray(e, "tinks", tinks.Cast<Object>().ToArray());
            return e;
        }

        // ---------------------------------------------------------------- soldier

        /// <summary>
        /// Bodies and colliders on the soldier's main bones (Unity's usual eleven), sleeping until he dies; Ragdoll
        /// ties them with joints at the pose he dies in. Sizes are metres, turned into each bone's own units.
        /// </summary>
        static void BuildRagdoll(GameObject go, GameObject model, Animator animator)
        {
            Transform B(string n) => FindDeep(model.transform, n) ?? throw new System.Exception($"soldier bone {n} missing");
            var parts = new (string bone, string end, int parent, float mass, float radius, Vector2 limit)[]
            {
                ("DEF-hips", "DEF-spine.002", -1, 12f, 0.13f, default),
                ("DEF-spine.003", "DEF-neck", 0, 12f, 0.15f, new Vector2(10f, 20f)),
                ("DEF-head", null, 1, 5f, 0.12f, new Vector2(20f, 35f)),
                ("DEF-upper_arm.L", "DEF-forearm.L", 1, 2.5f, 0.055f, new Vector2(30f, 70f)),
                ("DEF-forearm.L", "DEF-hand.L", 3, 1.6f, 0.045f, new Vector2(20f, 70f)),
                ("DEF-upper_arm.R", "DEF-forearm.R", 1, 2.5f, 0.055f, new Vector2(30f, 70f)),
                ("DEF-forearm.R", "DEF-hand.R", 5, 1.6f, 0.045f, new Vector2(20f, 70f)),
                ("DEF-thigh.L", "DEF-shin.L", 0, 7f, 0.075f, new Vector2(15f, 50f)),
                ("DEF-shin.L", "DEF-foot.L", 7, 4f, 0.055f, new Vector2(10f, 60f)),
                ("DEF-thigh.R", "DEF-shin.R", 0, 7f, 0.075f, new Vector2(15f, 50f)),
                ("DEF-shin.R", "DEF-foot.R", 9, 4f, 0.055f, new Vector2(10f, 60f)),
            };
            var bodies = new Rigidbody[parts.Length];
            var axes = new Vector3[parts.Length];
            for (var i = 0; i < parts.Length; i++)
            {
                var (boneName, endName, _, mass, radius, _) = parts[i];
                var bone = B(boneName);
                var unit = 1f / Mathf.Max(1e-4f, bone.lossyScale.x); // metres -> the bone's own units
                var rb = bone.gameObject.AddComponent<Rigidbody>();
                rb.mass = mass;
                rb.isKinematic = true;
                rb.angularDamping = 0.6f;
                bodies[i] = rb;
                if (endName == null)
                {
                    var sphere = bone.gameObject.AddComponent<SphereCollider>();
                    sphere.center = new Vector3(0f, 0.09f * unit, 0f);
                    sphere.radius = radius * unit;
                    sphere.enabled = false;
                    axes[i] = Vector3.up;
                    continue;
                }
                var end = bone.InverseTransformPoint(B(endName).position);
                var a = Mathf.Abs(end.x) > Mathf.Abs(end.y) ? (Mathf.Abs(end.x) > Mathf.Abs(end.z) ? 0 : 2) : (Mathf.Abs(end.y) > Mathf.Abs(end.z) ? 1 : 2);
                var capsule = bone.gameObject.AddComponent<CapsuleCollider>();
                capsule.direction = a;
                capsule.center = end * 0.5f;
                capsule.radius = radius * unit;
                capsule.height = end.magnitude + 2f * radius * unit;
                capsule.enabled = false;
                axes[i] = end.normalized;
            }
            var rag = go.AddComponent<Ragdoll>();
            Set(rag, "animator", animator);
            SetArray(rag, "bodies", bodies.Cast<Object>().ToArray());
            var so = new SerializedObject(rag);
            var parents = so.FindProperty("parents");
            var limits = so.FindProperty("limits");
            var axesProp = so.FindProperty("axes");
            parents.arraySize = limits.arraySize = axesProp.arraySize = parts.Length;
            for (var i = 0; i < parts.Length; i++)
            {
                parents.GetArrayElementAtIndex(i).intValue = parts[i].parent;
                limits.GetArrayElementAtIndex(i).vector2Value = parts[i].limit;
                axesProp.GetArrayElementAtIndex(i).vector3Value = axes[i];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        const string SoldierFbx = "Soldier/ash_legion_soldier.fbx";

        static AnimatorController BuildSoldierAnimator()
        {
            var fbxPath = $"{Baked}/{SoldierFbx}";
            var clips = AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name, c => c);
            AnimationClip Clip(string n) => clips.TryGetValue(n, out var c) ? c : throw new System.Exception($"clip {n} missing in {fbxPath}");

            var path = $"{Generated}/Soldier.controller";
            Folder(Generated);
            AssetDatabase.DeleteAsset(path);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(path);
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter("Aim", AnimatorControllerParameterType.Bool);
            ac.AddParameter("Fire", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Hit", AnimatorControllerParameterType.Trigger);
            ac.AddParameter("Dead", AnimatorControllerParameterType.Bool);

            // base: locomotion by speed, and death from anywhere
            var baseSm = ac.layers[0].stateMachine;
            var tree = new BlendTree { name = "Locomotion", blendParameter = "Speed", blendType = BlendTreeType.Simple1D, useAutomaticThresholds = false };
            AssetDatabase.AddObjectToAsset(tree, ac);
            tree.AddChild(Clip("Idle_Loop"), 0f);
            tree.AddChild(Clip("Walk_Loop"), 1.6f);
            tree.AddChild(Clip("Jog_Fwd_Loop"), 3.6f);
            tree.AddChild(Clip("Sprint_Loop"), 5.6f);
            var move = baseSm.AddState("Move");
            move.motion = tree;
            var death = baseSm.AddState("Death");
            death.motion = Clip("Death01");
            var toDeath = baseSm.AddAnyStateTransition(death);
            toDeath.AddCondition(AnimatorConditionMode.If, 0f, "Dead");
            toDeath.canTransitionToSelf = false;
            toDeath.duration = 0.1f;
            var revive = death.AddTransition(move);
            revive.AddCondition(AnimatorConditionMode.IfNot, 0f, "Dead");
            revive.duration = 0.1f;

            // upper body: carbine held ready, raised to aim, recoil, flinch
            var mask = new AvatarMask();
            var model = BakedModel(SoldierFbx);
            var spine = FindDeep(model.transform, "DEF-spine.001");
            mask.AddTransformPath(spine, true);
            mask = Asset(mask, $"{Generated}/SoldierUpperBody.mask");
            ac.AddLayer(new AnimatorControllerLayer
            {
                name = "Upper", defaultWeight = 1f, avatarMask = mask, blendingMode = AnimatorLayerBlendingMode.Override,
                stateMachine = new AnimatorStateMachine { name = "Upper" },
            });
            var layers = ac.layers;
            var upper = layers[1].stateMachine;
            AssetDatabase.AddObjectToAsset(upper, ac);
            var ready = upper.AddState("Ready");
            ready.motion = Clip("Pistol_Idle_Loop");
            var aim = upper.AddState("Aim");
            aim.motion = Clip("Pistol_Aim_Neutral");
            var shoot = upper.AddState("Shoot");
            shoot.motion = Clip("Pistol_Shoot");
            shoot.speed = 2.2f;
            var hit = upper.AddState("Hit");
            hit.motion = Clip("Hit_Chest");
            upper.defaultState = ready;
            var t1 = ready.AddTransition(aim);
            t1.AddCondition(AnimatorConditionMode.If, 0f, "Aim");
            t1.duration = 0.15f;
            var t2 = aim.AddTransition(ready);
            t2.AddCondition(AnimatorConditionMode.IfNot, 0f, "Aim");
            t2.duration = 0.25f;
            var t3 = aim.AddTransition(shoot);
            t3.AddCondition(AnimatorConditionMode.If, 0f, "Fire");
            t3.duration = 0.02f;
            var t4 = shoot.AddTransition(aim);
            t4.hasExitTime = true;
            t4.exitTime = 0.9f;
            t4.duration = 0.05f;
            var t5 = upper.AddAnyStateTransition(hit);
            t5.AddCondition(AnimatorConditionMode.If, 0f, "Hit");
            t5.duration = 0.05f;
            t5.canTransitionToSelf = false;
            var t6 = hit.AddTransition(aim);
            t6.hasExitTime = true;
            t6.exitTime = 0.8f;
            t6.duration = 0.15f;
            ac.layers = layers;
            EditorUtility.SetDirty(ac);
            return ac;
        }

        /// <summary>The soldier's materials by slot name: our baked textures with the source sets' normal maps.</summary>
        static Material SoldierMaterial(string slot)
        {
            Texture2D Baked(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{BuildKit.Baked}/Soldier/{n}.png");
            Texture2D Nor(string set) => PhTex($"Textures/{set}", "_nor_gl_");
            return slot switch
            {
                "legion_wool" => MapMat("Soldier_Wool", Baked("legion_wool"), Nor("fabric_pattern_05"), 0.1f, 0f, 1.5f),
                "legion_wool_dark" => MapMat("Soldier_WoolDark", Baked("legion_wool_dark"), Nor("fabric_pattern_05"), 0.12f, 0f, 1.2f),
                "legion_leather" => MapMat("Soldier_Leather", Baked("legion_leather"), Nor("fabric_leather_02"), 0.42f),
                "helmet_paint" => MapMat("Soldier_Helmet", Baked("helmet_paint"), Nor("metal_plate"), 0.38f, 0.3f),
                "old_gas_mask" => MapMat("Soldier_GasMask", PhTex("Models/old_gas_mask/textures", "_diff_"),
                    PhTex("Models/old_gas_mask/textures", "_nor_gl_"), 0.4f),
                "carbine_steel" => MapMat("Soldier_GunSteel", Baked("carbine_steel"), Nor("rusty_metal_02"), 0.5f, 0.8f),
                "carbine_wood" => MapMat("Soldier_GunWood", Baked("carbine_wood"), Nor("wood_planks_grey"), 0.35f),
                _ => throw new System.Exception($"soldier material slot {slot} has no mapping"),
            };
        }

        static Enemy BuildSoldier(SoldierData data, AnimatorController controller, Fx fx)
        {
            var go = new GameObject("AshLegionSoldier");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(BakedModel(SoldierFbx), go.transform);
            model.name = "Model";
            var skin = model.GetComponentInChildren<SkinnedMeshRenderer>();
            skin.sharedMaterials = skin.sharedMaterials.Select(m => SoldierMaterial(m.name)).ToArray();
            // the import's default pose is a crouch: give culling room for every clip, lying down included
            // (root bone space: Z is up)
            skin.localBounds = new Bounds(new Vector3(0f, 0f, 0.8f), new Vector3(3.2f, 3.2f, 2.2f));
            var animator = model.GetComponent<Animator>() ?? model.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            var agent = go.AddComponent<NavMeshAgent>();
            agent.radius = 0.32f;
            agent.height = 1.8f;
            agent.speed = data.tuning.walkSpeed;
            agent.acceleration = 14f;
            agent.angularSpeed = 0f;
            agent.stoppingDistance = 0.4f;
            agent.autoBraking = true;
            var body = go.AddComponent<CapsuleCollider>();
            body.center = new Vector3(0f, 0.9f, 0f);
            body.height = 1.75f;
            body.radius = 0.28f;

            var headBone = FindDeep(model.transform, "DEF-head");
            var head = Child("HeadHit", headBone, new Vector3(0f, 0.09f, 0f));
            var sphere = head.AddComponent<SphereCollider>();
            sphere.radius = 0.13f;
            head.AddComponent<HitZone>().head = true;

            BuildRagdoll(go, model, animator);

            go.AddComponent<Health>();
            var enemy = go.AddComponent<Enemy>();
            Set(enemy, "data", data);
            var voice = go.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.minDistance = 4f;
            voice.maxDistance = 140f;

            var muzzle = FindDeep(model.transform, "Muzzle");
            var flashGo = (GameObject)PrefabUtility.InstantiatePrefab(fx.MuzzleFlash, muzzle);
            flashGo.transform.localPosition = Vector3.zero;
            flashGo.transform.localRotation = Quaternion.identity;
            var light = PointLight("MuzzleLight", muzzle, Vector3.zero, new Color(1f, 0.7f, 0.4f), 5f, 8f);
            light.enabled = false;

            var ai = go.AddComponent<SoldierAI>();
            Set(ai, "data", data);
            Set(ai, "animator", animator);
            Set(ai, "eye", headBone);
            Set(ai, "muzzle", muzzle);
            Set(ai, "muzzleFlash", flashGo.GetComponentInChildren<ParticleSystem>());
            Set(ai, "muzzleLight", light);
            Set(ai, "voice", voice);
            SetLayer(go, Layers.Enemy);
            var soldier = SavePrefab<Enemy>(go, $"{PrefabDir}/AshLegionSoldier.prefab");
            // reinforcements come in already hunting the player
            var hunter = (GameObject)PrefabUtility.InstantiatePrefab(soldier.gameObject);
            hunter.GetComponent<SoldierAI>().startAlerted = true;
            PrefabUtility.RecordPrefabInstancePropertyModifications(hunter.GetComponent<SoldierAI>());
            PrefabUtility.SaveAsPrefabAsset(hunter, $"{PrefabDir}/AshLegionHunter.prefab");
            Object.DestroyImmediate(hunter);
            return soldier;
        }

        // ---------------------------------------------------------------- HUD

        static (PanelSettings, VisualTreeAsset) HudAssets()
        {
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>($"{Root}/UI/HudPanel.asset");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1920, 1080);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = 0.5f;
            EditorUtility.SetDirty(panel);
            return (panel, AssetDatabase.LoadAssetAtPath<VisualTreeAsset>($"{Root}/UI/Hud.uxml"));
        }
    }
}
