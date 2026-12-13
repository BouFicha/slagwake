using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Slagwake.Editor
{
    /// <summary>
    /// Command-line entry points: <c>Unity.exe -batchmode -quit -projectPath . -executeMethod Slagwake.Editor.Batch.X</c>.
    /// Each writes its report to FetchCache/batch_*.txt and exits non-zero on failure.
    /// </summary>
    public static class Batch
    {
        static string Arg(string name, string fallback = null)
        {
            var args = Environment.GetCommandLineArgs();
            var i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
        }

        static void Run(string report, Action<StringBuilder> body)
        {
            var log = new StringBuilder();
            var code = 0;
            try { body(log); log.AppendLine("ok"); }
            catch (Exception e) { log.AppendLine("fail: " + e); code = 1; }
            Directory.CreateDirectory("FetchCache");
            File.WriteAllText($"FetchCache/batch_{report}.txt", log.ToString());
            if (Application.isBatchMode) EditorApplication.Exit(code);
        }

        /// <summary>Dump imported models: hierarchy, transforms, meshes, materials and clips (-sw-probe "a;b").</summary>
        public static void Probe() => Run("probe", log =>
        {
            foreach (var path in Arg("-sw-probe", "").Split(';').Where(p => p.Length > 0))
            {
                log.AppendLine($"== {path}");
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (!go) { log.AppendLine("  (no GameObject)"); continue; }
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                {
                    var depth = 0;
                    for (var p = t; p != go.transform; p = p.parent) depth++;
                    var line = $"{new string(' ', depth * 2)}{t.name} pos{F(t.localPosition)} rot{F(t.localEulerAngles)} scale{F(t.localScale)}";
                    if (t.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh)
                        line += $" mesh[{mf.sharedMesh.vertexCount}v bounds c{F(mf.sharedMesh.bounds.center)} s{F(mf.sharedMesh.bounds.size)}]";
                    if (t.TryGetComponent<SkinnedMeshRenderer>(out var smr) && smr.sharedMesh)
                        line += $" skinned[{smr.sharedMesh.vertexCount}v bones {smr.bones.Length} root {smr.rootBone?.name}]";
                    if (t.TryGetComponent<Renderer>(out var r))
                        line += " mats[" + string.Join(",", r.sharedMaterials.Select(m => m ? $"{m.name}:{m.shader.name}" : "null")) + "]";
                    if (t.TryGetComponent<Animator>(out var an)) line += $" animator[avatar {an.avatar?.name}]";
                    log.AppendLine(line);
                }
                var r0 = go.GetComponentsInChildren<Renderer>(true);
                if (r0.Length > 0)
                {
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(go);
                    log.AppendLine($"  world bounds {F(BuildKit.BoundsOf(inst).center)} size {F(BuildKit.BoundsOf(inst).size)}");
                    UnityEngine.Object.DestroyImmediate(inst);
                }
                foreach (var c in AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")))
                    log.AppendLine($"  clip {c.name} {c.length:0.00}s loop={c.isLooping}");
                var pose = Arg("-sw-pose");
                var clip = pose == null ? null : AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => c.name == pose);
                if (clip)
                {
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(go);
                    clip.SampleAnimation(inst, 0f);
                    foreach (var name in new[] { "DEF-hand.R", "DEF-head", "Muzzle" })
                    {
                        var b = BuildKit.FindDeep(inst.transform, name);
                        log.AppendLine($"  posed {name} at {F(b.position)} fwd {F(b.forward)} up {F(b.up)} right {F(b.right)}");
                    }
                    var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>();
                    var baked = new Mesh();
                    smr.BakeMesh(baked, true);
                    for (var sub = 0; sub < baked.subMeshCount; sub++)
                    {
                        var idx = baked.GetIndices(sub).Distinct().ToArray();
                        var pts = idx.Select(i => smr.transform.TransformPoint(baked.vertices[i])).ToArray();
                        var b = new Bounds(pts[0], Vector3.zero);
                        foreach (var p in pts) b.Encapsulate(p);
                        log.AppendLine($"  sub {sub} {smr.sharedMaterials[sub].name}: center {F(b.center)} size {F(b.size)}");
                    }
                    UnityEngine.Object.DestroyImmediate(inst);
                }
            }
        });

        static string F(Vector3 v) => $"({v.x:0.###},{v.y:0.###},{v.z:0.###})";

        /// <summary>Size, centre and vertex count of every fetched model, for placing them at real scale.</summary>
        public static void Sizes() => Run("sizes", log =>
        {
            foreach (var dir in System.IO.Directory.GetDirectories($"{BuildKit.PH}/Models"))
            {
                var id = System.IO.Path.GetFileName(dir);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(BuildKit.Model(id));
                var b = BuildKit.BoundsOf(inst);
                var verts = inst.GetComponentsInChildren<MeshFilter>().Sum(m => m.sharedMesh ? m.sharedMesh.vertexCount : 0);
                var parts = string.Join(",", inst.GetComponentsInChildren<MeshFilter>().Select(m => m.name).Take(8));
                log.AppendLine($"{id}: size {F(b.size)} center {F(b.center)} verts {verts} parts [{parts}]");
                UnityEngine.Object.DestroyImmediate(inst);
            }
        });

        /// <summary>Build shared content (prefabs, data, effects), then render check shots of it.</summary>
        public static void BuildContent() => Run("buildcontent", log =>
        {
            var c = ContentBuilder.Build();
            log.AppendLine($"player {AssetDatabase.GetAssetPath(c.Player)}");
            log.AppendLine($"soldier {AssetDatabase.GetAssetPath(c.Soldier)}");
            Dump(log, c.Player.transform, 0, 3);
            Shots.Content(c, log);
            var gallery = Arg("-sw-gallery");
            if (gallery != null) Shots.Gallery(gallery.Split(','), log);
        });

        /// <summary>Build content, then the maps named in -sw-maps (default all), each with its check shots.</summary>
        public static void BuildMaps() => Run("buildmaps", log =>
        {
            if (Arg("-sw-skyprobe") != null) Shots.SkyProbe(log);
            var content = ContentBuilder.Build();
            if (Arg("-sw-content-shots") != null) Shots.Content(content, log);
            var only = Arg("-sw-maps", "MENU,M1,M2,M3").Split(',');
            var builders = new (string id, Func<string> build)[]
            {
                ("MENU", MenuBuilder.Build), ("M1", SteelworksBuilder.Build), ("M2", RailDepotBuilder.Build), ("M3", HollowRidgeBuilder.Build)
            };
            foreach (var (id, build) in builders)
            {
                if (!only.Contains(id)) continue;
                var t0 = DateTime.Now;
                log.AppendLine($"scene {build()} in {(DateTime.Now - t0).TotalSeconds:0}s");
                Shots.Map(log);
            }
            // the game boots into the menu; missions load by name
            EditorBuildSettings.scenes = new[] { GameFlow.Menu }.Concat(GameFlow.Missions)
                .Select(n => $"{MapKit.SceneDir}/{n}.unity").Where(File.Exists)
                .Select(p => new EditorBuildSettingsScene(p, true)).ToArray();
            log.AppendLine($"build scenes: {string.Join(", ", EditorBuildSettings.scenes.Select(e => e.path))}");
        });

        static void Dump(StringBuilder log, Transform t, int depth, int max)
        {
            log.AppendLine($"{new string(' ', depth * 2)}{t.name} pos{F(t.localPosition)} rot{F(t.localEulerAngles)}");
            if (depth < max) foreach (Transform c in t) Dump(log, c, depth + 1, max);
        }
    }
}
