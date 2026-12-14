using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Slagwake.Editor
{
    /// <summary>Check renders for the look: written to FetchCache/shots/*.png, never shipped.</summary>
    public static class Shots
    {
        public const string Dir = "FetchCache/shots";

        public static string Render(Camera cam, string name, int width = 1600, int height = 900)
        {
            Directory.CreateDirectory(Dir);
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 1 };
            var prev = cam.targetTexture;
            // a standard request renders the camera's whole stack (the viewmodel overlay included)
            var request = new RenderPipeline.StandardRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
            else
            {
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = prev;
            }
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = active;
            var path = $"{Dir}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            rt.Release();
            return path;
        }

        /// <summary>Edit mode doesn't re-skin between our pose changes and a render: stand baked copies of the skinned
        /// meshes in for the shot. Returns the stand-ins; pass them to Unbake afterwards.</summary>
        static System.Collections.Generic.List<GameObject> BakeSkins(GameObject root)
        {
            var made = new System.Collections.Generic.List<GameObject>();
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (!smr.enabled) continue;
                var mesh = new Mesh();
                smr.BakeMesh(mesh, true);
                var go = new GameObject("baked_" + smr.name) { layer = smr.gameObject.layer };
                go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                go.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                smr.enabled = false;
                made.Add(go);
            }
            return made;
        }

        static void Unbake(GameObject root, System.Collections.Generic.List<GameObject> made)
        {
            foreach (var go in made) Object.DestroyImmediate(go);
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.enabled = true;
        }

        static Camera StudioCamera(Vector3 pos, Vector3 target, float fov = 40f)
        {
            var cam = new GameObject("ShotCamera").AddComponent<Camera>();
            cam.transform.position = pos;
            cam.transform.LookAt(target);
            cam.fieldOfView = fov;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.32f, 0.33f, 0.35f);
            cam.nearClipPlane = 0.02f;
            return cam;
        }

        static void Studio()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.58f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.4f, 0.4f, 0.4f);
            RenderSettings.ambientGroundColor = new Color(0.2f, 0.19f, 0.18f);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.6f;
            sun.shadows = LightShadows.Soft;
            sun.transform.rotation = Quaternion.Euler(35f, 25f, 0f); // from behind the camera, a little to the right
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.transform.localScale = Vector3.one * 4f;
            ground.GetComponent<Renderer>().sharedMaterial = BuildKit.Plain("ShotGround", new Color(0.3f, 0.3f, 0.29f));
        }

        /// <summary>Where each HDRI's sun or moon really is with rotation 0: render the sky into float targets
        /// around the horizon and report the brightest direction as azimuth (clockwise from +Z) and elevation.</summary>
        public static void SkyProbe(StringBuilder log)
        {
            // the second kloppenheim pass checks which way _Rotation turns the sky
            foreach (var (hdri, rot) in new[] { ("kloppenheim_02_puresky", 0f), ("kloppenheim_02_puresky", 90f), ("industrial_sunset_02_puresky", 0f), ("qwantani_dawn_puresky", 0f) })
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                var file = Directory.GetFiles($"{BuildKit.PH}/HDRI", hdri + "*.hdr").First().Replace('\\', '/');
                var mat = new Material(Shader.Find("Skybox/Cubemap"));
                mat.SetTexture("_Tex", AssetDatabase.LoadAssetAtPath<Cubemap>(file));
                mat.SetFloat("_Exposure", 1f);
                mat.SetFloat("_Rotation", rot);
                RenderSettings.skybox = mat;
                var cam = new GameObject("SkyCam").AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.Skybox;
                cam.fieldOfView = 90f;
                const int n = 256;
                var rt = new RenderTexture(n, n, 24, RenderTextureFormat.ARGBFloat);
                var tex = new Texture2D(n, n, TextureFormat.RGBAFloat, false);
                var best = -1f;
                var bestDir = Vector3.zero;
                foreach (var yaw in new[] { 0f, 90f, 180f, 270f })
                foreach (var pitch in new[] { 0f, -60f })
                {
                    cam.transform.rotation = Quaternion.Euler(pitch, yaw, 0);
                    cam.targetTexture = rt;
                    cam.aspect = 1f;
                    var req = new RenderPipeline.StandardRequest { destination = rt };
                    if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
                    else cam.Render();
                    RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, n, n), 0, 0);
                    RenderTexture.active = null;
                    var px = tex.GetPixels();
                    for (var i = 0; i < px.Length; i++)
                    {
                        var l = px[i].r * 0.2126f + px[i].g * 0.7152f + px[i].b * 0.0722f;
                        if (l <= best) continue;
                        best = l;
                        bestDir = cam.ViewportPointToRay(new Vector3((i % n + 0.5f) / n, (i / n + 0.5f) / n, 0)).direction;
                    }
                }
                var az = Mathf.Repeat(Mathf.Atan2(bestDir.x, bestDir.z) * Mathf.Rad2Deg, 360f);
                log.AppendLine($"sky {hdri} rotation {rot}: brightest {best:0.###} at azimuth {az:0.0} elevation {Mathf.Asin(bestDir.y) * Mathf.Rad2Deg:0.0}");
                rt.Release();
            }
        }

        /// <summary>Render every viewpoint camera under the open map's "Shots", with smoke and fire run for a few seconds.</summary>
        public static void Map(StringBuilder log)
        {
            foreach (var ps in Object.FindObjectsByType<ParticleSystem>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (ps.main.loop) ps.Simulate(6f, false, true);
            var cams = Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(c => c.transform.parent && c.transform.parent.name == "Shots").OrderBy(c => c.name);
            foreach (var cam in cams)
            {
                cam.enabled = true;
                log.AppendLine("shot " + Render(cam, cam.name));
                cam.enabled = false;
            }
        }

        /// <summary>One framed render per fetched model id, to see what a kit really contains.</summary>
        public static void Gallery(string[] ids, StringBuilder log)
        {
            foreach (var id in ids)
            {
                Studio();
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(BuildKit.Model(id));
                var b = BuildKit.BoundsOf(inst);
                var dist = b.extents.magnitude * 2.4f;
                var cam = StudioCamera(b.center + new Vector3(-0.55f, 0.45f, -1f).normalized * dist, b.center, 40f);
                cam.farClipPlane = dist * 4f;
                log.AppendLine("shot " + Render(cam, "kit_" + id, 1000, 700));
            }
        }

        public static void Content(ContentBuilder.Content c, StringBuilder log)
        {
            // soldier lineup: idle, walk, aim, shoot, death
            Studio();
            // Build saved the prefabs' dependencies, so they reimported: load them fresh
            var soldier = AssetDatabase.LoadAssetAtPath<GameObject>($"{ContentBuilder.PrefabDir}/AshLegionSoldier.prefab");
            var poses = new[] { ("Idle_Loop", 0.5f), ("Walk_Loop", 0.3f), ("Pistol_Aim_Neutral", 0f), ("Pistol_Shoot", 0.1f), ("Death01", 2.3f) };
            var clips = AssetDatabase.LoadAllAssetsAtPath($"{BuildKit.Baked}/Soldier/ash_legion_soldier.fbx").OfType<AnimationClip>().ToDictionary(k => k.name);
            for (var i = 0; i < poses.Length; i++)
            {
                var s = (GameObject)PrefabUtility.InstantiatePrefab(soldier);
                s.transform.position = new Vector3((i - 2) * 1.3f, 0f, 0f);
                s.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                var model = s.transform.Find("Model").gameObject;
                clips[poses[i].Item1].SampleAnimation(model, poses[i].Item2);
            }
            log.AppendLine("shot " + Render(StudioCamera(new Vector3(0.8f, 1.5f, -6.5f), new Vector3(0f, 0.95f, 0f), 38f), "soldier_lineup"));
            Object.DestroyImmediate(Object.FindAnyObjectByType<Camera>().gameObject);
            log.AppendLine("shot " + Render(StudioCamera(new Vector3(-0.4f, 1.65f, -1.6f), new Vector3(-0.1f, 1.45f, 0f), 30f), "soldier_face"));

            // ragdolls: three soldiers shot in the chest from the camera side, then 2.5 s of physics
            Studio();
            var dead = new System.Collections.Generic.List<GameObject>();
            for (var i = 0; i < 3; i++)
            {
                var s = (GameObject)PrefabUtility.InstantiatePrefab(soldier);
                s.transform.SetPositionAndRotation(new Vector3((i - 1) * 1.8f, 0f, 0f), Quaternion.Euler(0f, 140f + i * 40f, 0f));
                clips[i == 1 ? "Walk_Loop" : "Idle_Loop"].SampleAnimation(s.transform.Find("Model").gameObject, 0.3f);
                var rag = s.GetComponent<Ragdoll>();
                foreach (var col in s.GetComponentsInChildren<Collider>())
                    if (!rag.Owns(col)) col.enabled = false; // as SoldierAI does when he dies
                var chest = s.GetComponentsInChildren<Transform>().First(t => t.name == "DEF-spine.003").position;
                rag.GoLimp(chest, Vector3.forward * 30f, Vector3.zero);
                dead.Add(s);
            }
            var simulation = Physics.simulationMode;
            Physics.simulationMode = SimulationMode.Script;
            Physics.SyncTransforms();
            for (var t = 0; t < 150; t++) Physics.Simulate(1f / 60f);
            Physics.simulationMode = simulation;
            foreach (var s in dead) BakeSkins(s);
            log.AppendLine("shot " + Render(StudioCamera(new Vector3(0.6f, 2.4f, -4.2f), new Vector3(0f, 0.2f, 0.6f), 42f), "soldier_ragdoll"));

            // first-person: rifle hip and aim, pistol hip and aim
            Studio();
            var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ContentBuilder.PrefabDir}/Player.prefab");
            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab);
            player.transform.position = Vector3.zero;
            var cam = player.transform.Find("CameraPivot/PlayerCamera").GetComponent<Camera>();
            var weapons = player.GetComponentsInChildren<HitscanWeapon>(true);
            Render(cam, "fp_warmup", 320, 180); // the first render after loading comes out with unready materials
            foreach (var w in weapons)
            {
                foreach (var o in weapons) o.gameObject.SetActive(o == w);
                var rig = w.GetComponent<WeaponRig>();
                if (rig) rig.Apply(WeaponMoves.Rest);
                w.transform.localPosition = w.hipPosition;
                w.transform.localRotation = Quaternion.Euler(w.hipEuler);
                log.AppendLine("shot " + Render(cam, $"fp_{w.name.ToLower()}_hip"));
                w.transform.localPosition = w.aimPosition;
                w.transform.localRotation = Quaternion.Euler(w.aimEuler);
                log.AppendLine("shot " + Render(cam, $"fp_{w.name.ToLower()}_aim"));

                // the moves, frozen at their telling moments (hand on the knob, clip in, magazine out...), in first
                // person and from the side of the action
                if (!rig) continue;
                var focus = BuildKit.FindDeep(w.transform, "EjectPort");
                var moves = w.Data.action == WeaponAction.Bolt
                    ? new[] { ("rest", WeaponMoves.Rest), ("reach", WeaponMoves.BoltCycle(0.1f)), ("bolt_up", WeaponMoves.BoltCycle(0.25f)),
                        ("bolt_back", WeaponMoves.BoltCycle(0.45f)), ("pouch", WeaponMoves.RifleReload(0.37f)),
                        ("clip_in", WeaponMoves.RifleReload(0.46f)), ("push", WeaponMoves.RifleReload(0.58f)) }
                    : new[] { ("rest", WeaponMoves.Rest), ("mag_out", WeaponMoves.PistolReload(0.3f)), ("mag_in", WeaponMoves.PistolReload(0.5f)),
                        ("slide_back", new WeaponMoves.Pose { Slide = 1f }) };
                foreach (var (label, pose) in moves)
                {
                    w.transform.localPosition = w.hipPosition + pose.Position;
                    w.transform.localRotation = Quaternion.Euler(pose.Euler) * Quaternion.Euler(w.hipEuler);
                    rig.Apply(pose);
                    var baked = BakeSkins(w.gameObject);
                    log.AppendLine("shot " + Render(cam, $"fp_{w.name.ToLower()}_{label}"));
                    foreach (var n in new[] { "DEF-upper_arm.R", "DEF-forearm.R", "DEF-hand.R", "HandOnBolt", "HandAtPouch", "HandOnClip", "EjectPort" })
                    {
                        var t = BuildKit.FindDeep(w.transform, n);
                        if (t) log.AppendLine($"  {label} {n} {cam.transform.InverseTransformPoint(t.position):F3}");
                    }
                    if (focus)
                    {
                        var side = StudioCamera(focus.position + cam.transform.TransformVector(new Vector3(0.3f, 0.12f, -0.05f)), focus.position, 40f);
                        side.cullingMask = 1 << Layers.Viewmodel;
                        log.AppendLine("shot " + Render(side, $"fp_{w.name.ToLower()}_{label}_side", 800, 560));
                        Object.DestroyImmediate(side.gameObject);
                    }
                    Unbake(w.gameObject, baked);
                }
                rig.Apply(WeaponMoves.Rest);
            }
        }
    }
}
