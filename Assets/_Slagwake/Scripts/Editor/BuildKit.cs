using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Slagwake.Editor
{
    /// <summary>Helpers for building assets and scenes from code: folders, PBR materials from Poly Haven textures,
    /// world-scaled box meshes, placing fetched models, lights and private-field wiring.</summary>
    internal static class BuildKit
    {
        public const string Root = "Assets/_Slagwake";
        public const string PH = Root + "/ThirdParty/PolyHaven";
        public const string Baked = Root + "/ThirdParty/Baked";
        public const string Generated = Root + "/Generated";

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString("#" + hex, out var c) ? c : Color.magenta;

        public static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path)!.Replace('\\', '/');
            Folder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        /// <summary>Create or overwrite an asset in place, keeping its GUID so references survive a rebuild.</summary>
        public static T Asset<T>(T fresh, string path) where T : Object
        {
            Folder(Path.GetDirectoryName(path)!.Replace('\\', '/'));
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!existing)
            {
                AssetDatabase.CreateAsset(fresh, path);
                return fresh;
            }
            EditorUtility.CopySerialized(fresh, existing);
            Object.DestroyImmediate(fresh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        public static T CreateIfMissing<T>(string path, System.Action<T> init) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing) return existing;
            Folder(Path.GetDirectoryName(path)!.Replace('\\', '/'));
            var asset = ScriptableObject.CreateInstance<T>();
            init?.Invoke(asset);
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        // ---------------------------------------------------------------- materials

        static Shader Lit => Shader.Find("Universal Render Pipeline/Lit");

        /// <summary>URP Lit from a fetched Poly Haven texture set (diff, nor_gl, packed _ms).</summary>
        public static Material TexMat(string name, string texId, Color? tint = null, float smoothness = 1f, float normal = 1f)
        {
            var folder = $"{PH}/Textures/{texId}";
            var files = Directory.GetFiles(folder).Select(f => f.Replace('\\', '/')).Where(f => !f.EndsWith(".meta")).ToArray();
            Texture2D Tex(string key) => AssetDatabase.LoadAssetAtPath<Texture2D>(files.FirstOrDefault(f => f.Contains(key)));
            var m = new Material(Lit) { name = name };
            m.SetTexture("_BaseMap", Tex("_diff_"));
            m.SetColor("_BaseColor", tint ?? Color.white);
            var nor = Tex("_nor_gl_");
            if (nor)
            {
                m.SetTexture("_BumpMap", nor);
                m.SetFloat("_BumpScale", normal);
                m.EnableKeyword("_NORMALMAP");
            }
            var ms = Tex("_ms_");
            if (ms)
            {
                m.SetTexture("_MetallicGlossMap", ms);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetTexture("_OcclusionMap", ms);
                m.EnableKeyword("_OCCLUSIONMAP");
                m.SetFloat("_OcclusionStrength", 1f);
            }
            m.SetFloat("_Smoothness", smoothness);
            return Asset(m, $"{Generated}/Materials/{name}.mat");
        }

        /// <summary>URP Lit from explicit maps (baked textures, model texture sets).</summary>
        public static Material MapMat(string name, Texture2D albedo, Texture2D normal, float smoothness, float metallic = 0f,
            float normalScale = 1f)
        {
            var m = new Material(Lit) { name = name };
            m.SetTexture("_BaseMap", albedo);
            if (normal)
            {
                m.SetTexture("_BumpMap", normal);
                m.SetFloat("_BumpScale", normalScale);
                m.EnableKeyword("_NORMALMAP");
            }
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            return Asset(m, $"{Generated}/Materials/{name}.mat");
        }

        /// <summary>A file from a Poly Haven texture set or model folder whose name contains key (e.g. "_nor_gl_").</summary>
        public static Texture2D PhTex(string folder, string key)
        {
            var file = Directory.GetFiles($"{PH}/{folder}").FirstOrDefault(f => f.Contains(key) && !f.EndsWith(".meta"));
            return file == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(file.Replace('\\', '/'));
        }

        public static Material Plain(string name, Color color, float smoothness = 0.3f, float metallic = 0f)
        {
            var m = new Material(Lit) { name = name };
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);
            return Asset(m, $"{Generated}/Materials/{name}.mat");
        }

        /// <summary>Lit surface that glows (lamp bulbs, windows, furnace mouths): HDR emission for bloom.</summary>
        public static Material Glow(string name, Color color, float intensity)
        {
            var m = new Material(Lit) { name = name };
            m.SetColor("_BaseColor", color * 0.3f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * intensity);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return Asset(m, $"{Generated}/Materials/{name}.mat");
        }

        /// <summary>Particle material: additive (flashes, sparks, tracers) or alpha-blended (smoke, dust).</summary>
        public static Material Particle(string name, Color color, bool additive, Texture2D tex = null, bool lit = false)
        {
            // smoke and steam are lit (dark at night, warm by a fire); flashes, sparks and beams glow by themselves
            var m = new Material(Shader.Find(lit ? "Universal Render Pipeline/Particles/Simple Lit" : "Universal Render Pipeline/Particles/Unlit")) { name = name };
            m.SetColor("_BaseColor", color);
            if (tex) m.SetTexture("_BaseMap", tex);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_SrcBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.SrcAlpha : UnityEngine.Rendering.BlendMode.SrcAlpha));
            m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return Asset(m, $"{Generated}/Materials/{name}.mat");
        }

        /// <summary>A soft round sprite (smoke, dust, glow), generated once.</summary>
        public static Texture2D SoftDot()
        {
            var path = $"{Generated}/Textures/soft_dot.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (existing) return existing;
            Folder($"{Generated}/Textures");
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                var a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a * a));
            }
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ---------------------------------------------------------------- geometry

        static readonly Dictionary<string, Mesh> boxes = new Dictionary<string, Mesh>();

        /// <summary>A box mesh whose UVs are in metres / texSize on every face, so textures keep real scale on any size.</summary>
        public static Mesh WorldBox(Vector3 size, float texSize)
        {
            var key = $"box_{size.x:0.##}_{size.y:0.##}_{size.z:0.##}_{texSize:0.##}".Replace(',', '.');
            if (boxes.TryGetValue(key, out var cached) && cached) return cached;
            var path = $"{Generated}/Meshes/{key}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!mesh)
            {
                mesh = BuildBox(size, texSize);
                mesh.name = key;
                Folder($"{Generated}/Meshes");
                AssetDatabase.CreateAsset(mesh, path);
            }
            boxes[key] = mesh;
            return mesh;
        }

        static Mesh BuildBox(Vector3 s, float t)
        {
            var h = s * 0.5f;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            void Face(Vector3 n, Vector3 u, Vector3 v, float su, float sv)
            {
                var c = Vector3.Scale(n, h);
                var i = verts.Count;
                foreach (var (a, b) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                {
                    verts.Add(c + u * (a * su * 0.5f) + v * (b * sv * 0.5f));
                    norms.Add(n);
                    uvs.Add(new Vector2((a * 0.5f + 0.5f) * su / t, (b * 0.5f + 0.5f) * sv / t));
                }
                // wind each face so its front is on the normal's side, whichever way u and v run
                tris.AddRange(Vector3.Dot(Vector3.Cross(u, v), n) > 0f
                    ? new[] { i, i + 1, i + 2, i, i + 2, i + 3 }
                    : new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            Face(Vector3.right, Vector3.forward * -1f, Vector3.up, s.z, s.y);
            Face(Vector3.left, Vector3.forward, Vector3.up, s.z, s.y);
            Face(Vector3.up, Vector3.right, Vector3.forward, s.x, s.z);
            Face(Vector3.down, Vector3.right, Vector3.back, s.x, s.z);
            Face(Vector3.forward, Vector3.right, Vector3.up, s.x, s.y);
            Face(Vector3.back, Vector3.left, Vector3.up, s.x, s.y);
            var mesh = new Mesh();
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>A textured block (wall, floor, slab) with a box collider. Static for batching and the NavMesh.</summary>
        public static GameObject Block(string name, Transform parent, Vector3 center, Vector3 size, Material mat,
            float texSize = 2f, bool collider = true, float yaw = 0f, Vector3? euler = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localRotation = Quaternion.Euler(euler ?? new Vector3(0f, yaw, 0f));
            go.AddComponent<MeshFilter>().sharedMesh = WorldBox(size, texSize);
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider) go.AddComponent<BoxCollider>().size = size;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic
                                                       | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic);
            return go;
        }

        // ---------------------------------------------------------------- fetched models

        /// <summary>A Poly Haven model's imported prefab (glTFast), e.g. Model("Barrel_01").</summary>
        public static GameObject Model(string id)
        {
            var dir = $"{PH}/Models/{id}";
            var file = Directory.GetFiles(dir, "*.gltf").FirstOrDefault();
            var go = file != null ? AssetDatabase.LoadAssetAtPath<GameObject>(file.Replace('\\', '/')) : null;
            if (!go) throw new FileNotFoundException($"Model {id} is missing: run tools/fetch_assets.py");
            return go;
        }

        public static GameObject BakedModel(string relPath)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>($"{Baked}/{relPath}");
            if (!go) throw new FileNotFoundException($"{relPath} is missing: run tools/bake_assets.py");
            return go;
        }

        /// <summary>Place a model. A box collider fitted to its bounds (no collider for small clutter) keeps
        /// physics and the NavMesh cheap.</summary>
        public static GameObject Place(GameObject model, Transform parent, Vector3 pos, float yaw = 0f, float scale = 1f,
            bool collider = true, string name = null)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent);
            go.name = name ?? model.name;
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            if (collider) FitBox(go);
            foreach (var t in go.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
            return go;
        }

        public static BoxCollider FitBox(GameObject go)
        {
            var renderers = go.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0) return null;
            var inv = go.transform.worldToLocalMatrix;
            var b = new Bounds();
            var first = true;
            foreach (var r in renderers)
            {
                var rb = r.bounds;
                for (var i = 0; i < 8; i++)
                {
                    var corner = rb.center + Vector3.Scale(rb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    var local = inv.MultiplyPoint3x4(corner);
                    if (first) { b = new Bounds(local, Vector3.zero); first = false; }
                    else b.Encapsulate(local);
                }
            }
            var box = go.AddComponent<BoxCollider>();
            box.center = b.center;
            box.size = b.size;
            return box;
        }

        /// <summary>World-space bounds of a placed model.</summary>
        public static Bounds BoundsOf(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            return b;
        }

        // ---------------------------------------------------------------- objects and lights

        public static GameObject Child(string name, Transform parent, Vector3 pos = default)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            return go;
        }

        public static Light PointLight(string name, Transform parent, Vector3 pos, Color color, float intensity, float range,
            bool shadows = false)
        {
            var l = Child(name, parent, pos).AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return l;
        }

        public static Light SpotLight(string name, Transform parent, Vector3 pos, Vector3 euler, Color color, float intensity,
            float range, float angle, bool shadows = true)
        {
            var l = Child(name, parent, pos).AddComponent<Light>();
            l.transform.localRotation = Quaternion.Euler(euler);
            l.type = LightType.Spot;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.spotAngle = angle;
            l.innerSpotAngle = angle * 0.6f;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return l;
        }

        public static void SetLayer(GameObject go, int layer)
        {
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        }

        public static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        // ---------------------------------------------------------------- private serialized fields

        public static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field) ?? throw new System.ArgumentException($"{target.GetType().Name} has no field '{field}'");
            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Set(Object target, string field, float value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field) ?? throw new System.ArgumentException($"{target.GetType().Name} has no field '{field}'");
            p.floatValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Set(Object target, string field, Vector3 value)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field) ?? throw new System.ArgumentException($"{target.GetType().Name} has no field '{field}'");
            p.vector3Value = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetArray(Object target, string field, Object[] values)
        {
            var so = new SerializedObject(target);
            var p = so.FindProperty(field) ?? throw new System.ArgumentException($"{target.GetType().Name} has no field '{field}'");
            p.arraySize = values.Length;
            for (var i = 0; i < values.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
