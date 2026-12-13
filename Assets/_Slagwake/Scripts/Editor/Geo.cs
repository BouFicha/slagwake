using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Slagwake.Editor
{
    /// <summary>
    /// Mesh primitives with UVs in metres (so tiling textures keep real scale on any size), and a combiner that
    /// merges many parts into one mesh per material with one collider: a building is a few draw calls, not hundreds.
    /// </summary>
    internal static class Geo
    {
        sealed class Builder
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector2> UV = new List<Vector2>();
            public readonly List<int> T = new List<int>();

            /// <summary>A quad a-b-c-d (counter-clockwise seen from the front), uv in metres along ab and ad.</summary>
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float tex, Vector2 uvOrigin = default)
            {
                var n = Vector3.Cross(d - a, b - a).normalized;
                var i = V.Count;
                var u = (b - a).magnitude / tex;
                var v = (d - a).magnitude / tex;
                V.AddRange(new[] { a, b, c, d });
                N.AddRange(new[] { n, n, n, n });
                UV.AddRange(new[] { uvOrigin, uvOrigin + new Vector2(u, 0), uvOrigin + new Vector2(u, v), uvOrigin + new Vector2(0, v) });
                T.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }

            public void Tri(Vector3 a, Vector3 b, Vector3 c, float tex)
            {
                var n = Vector3.Cross(c - a, b - a).normalized;
                var i = V.Count;
                var ex = (b - a).normalized;
                var ey = Vector3.Cross(n, ex);
                Vector2 P(Vector3 p) => new Vector2(Vector3.Dot(p - a, ex), Vector3.Dot(p - a, ey)) / tex;
                V.AddRange(new[] { a, b, c });
                N.AddRange(new[] { n, n, n });
                UV.AddRange(new[] { P(a), P(b), P(c) });
                T.AddRange(new[] { i, i + 2, i + 1 });
            }

            public Mesh Build(string name)
            {
                var m = new Mesh { name = name };
                if (V.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                m.SetVertices(V);
                m.SetNormals(N);
                m.SetUVs(0, UV);
                m.SetTriangles(T, 0);
                m.RecalculateTangents();
                m.RecalculateBounds();
                return m;
            }
        }

        /// <summary>A triangular prism (gable roof, sawtooth bay, ramp): base size.x wide in X, apex size.y high
        /// above the base at apexX (0 = centred, -0.5 = over the left edge), extruded size.z along Z. Pivot at the base centre.</summary>
        public static Mesh Prism(Vector3 size, float tex, float apexX = 0f)
        {
            var b = new Builder();
            float hx = size.x * 0.5f, hz = size.z * 0.5f;
            var l0 = new Vector3(-hx, 0, -hz); var r0 = new Vector3(hx, 0, -hz); var t0 = new Vector3(apexX * size.x, size.y, -hz);
            var l1 = new Vector3(-hx, 0, hz); var r1 = new Vector3(hx, 0, hz); var t1 = new Vector3(apexX * size.x, size.y, hz);
            b.Quad(l0, t0, t1, l1, tex); // left slope
            b.Quad(r1, t1, t0, r0, tex); // right slope
            b.Quad(l1, r1, r0, l0, tex); // underside
            b.Tri(l0, r0, t0, tex);
            b.Tri(r1, l1, t1, tex);
            return b.Build("Prism");
        }

        /// <summary>A vertical cylinder or frustum (radius r0 at the bottom, r1 at the top), pivot at the bottom centre.</summary>
        public static Mesh Cylinder(float r0, float r1, float height, float tex, int segments = 24, bool caps = true)
        {
            var b = new Builder();
            var circ = Mathf.PI * (r0 + r1);
            for (var i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                var d0 = new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0));
                var d1 = new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1));
                var i0 = b.V.Count;
                float u0 = circ * i / segments / tex, u1 = circ * (i + 1) / segments / tex, v1 = height / tex;
                b.V.AddRange(new[] { d0 * r0, d1 * r0, d1 * r1 + Vector3.up * height, d0 * r1 + Vector3.up * height });
                var slope = (r0 - r1) / Mathf.Max(height, 1e-4f);
                b.N.AddRange(new[] { (d0 + Vector3.up * slope).normalized, (d1 + Vector3.up * slope).normalized,
                    (d1 + Vector3.up * slope).normalized, (d0 + Vector3.up * slope).normalized });
                b.UV.AddRange(new[] { new Vector2(u0, 0), new Vector2(u1, 0), new Vector2(u1, v1), new Vector2(u0, v1) });
                b.T.AddRange(new[] { i0, i0 + 3, i0 + 2, i0, i0 + 2, i0 + 1 });
                if (!caps) continue;
                if (r1 > 0) b.Tri(Vector3.up * height, d0 * r1 + Vector3.up * height, d1 * r1 + Vector3.up * height, tex);
                if (r0 > 0) b.Tri(Vector3.zero, d1 * r0, d0 * r0, tex);
            }
            return b.Build("Cylinder");
        }

        /// <summary>A half sphere (dome) of radius r, pivot at the base centre.</summary>
        public static Mesh Dome(float r, float tex, int segments = 32, int rings = 10)
        {
            var b = new Builder();
            for (var j = 0; j < rings; j++)
            for (var i = 0; i < segments; i++)
            {
                Vector3 P(int ii, int jj)
                {
                    float a = ii * Mathf.PI * 2f / segments, e = jj * Mathf.PI * 0.5f / rings;
                    return new Vector3(Mathf.Cos(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Sin(a) * Mathf.Cos(e)) * r;
                }
                var i0 = b.V.Count;
                var ps = new[] { P(i, j), P(i + 1, j), P(i + 1, j + 1), P(i, j + 1) };
                b.V.AddRange(ps);
                foreach (var p in ps) b.N.Add(p.normalized);
                foreach (var (ii, jj) in new[] { (i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1) })
                    b.UV.Add(new Vector2(ii * Mathf.PI * 2f * r / segments, jj * Mathf.PI * 0.5f * r / rings) / tex);
                b.T.AddRange(new[] { i0, i0 + 3, i0 + 2, i0, i0 + 2, i0 + 1 });
            }
            return b.Build("Dome");
        }

        /// <summary>A light shaft along +Z from the apex: three nested open cones (a soft edge), v = 0..1 along the length
        /// for a falloff texture.</summary>
        public static Mesh Beam(float length, float radius, int segments = 20)
        {
            var m = new Mesh { name = "Beam" };
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            const int steps = 6;
            foreach (var shell in new[] { 0.15f, 0.3f, 0.45f, 0.6f, 0.72f, 0.86f, 1f })
            {
                var start = v.Count;
                for (var s = 0; s <= steps; s++)
                {
                    var k = s / (float)steps;
                    for (var i = 0; i <= segments; i++)
                    {
                        var a = i * Mathf.PI * 2f / segments;
                        v.Add(new Vector3(Mathf.Cos(a) * radius * shell * k, Mathf.Sin(a) * radius * shell * k, length * k));
                        uv.Add(new Vector2(i / (float)segments, k));
                    }
                }
                for (var s = 0; s < steps; s++)
                for (var i = 0; i < segments; i++)
                {
                    int a = start + s * (segments + 1) + i, b = a + segments + 1;
                    t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1, a, a + 1, b, a + 1, b + 1, b }); // both faces
                }
            }
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        public static Mesh Save(Mesh m, string path)
        {
            BuildKit.Folder(System.IO.Path.GetDirectoryName(path)!.Replace('\\', '/'));
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(m, path);
            return m;
        }
    }

    /// <summary>Collects parts (mesh, material, transform) and bakes them into one mesh per material under a
    /// single GameObject, with one MeshCollider over the solid parts.</summary>
    internal sealed class Combiner
    {
        readonly Dictionary<Material, List<CombineInstance>> parts = new Dictionary<Material, List<CombineInstance>>();
        readonly List<CombineInstance> solid = new List<CombineInstance>();
        readonly Matrix4x4 frame;

        /// <summary>Parts are given in the frame's local space (position, yaw).</summary>
        public Combiner(Vector3 origin, float yaw = 0f) => frame = Matrix4x4.TRS(origin, Quaternion.Euler(0, yaw, 0), Vector3.one);

        public void Add(Mesh mesh, Material mat, Vector3 pos, Quaternion rot, bool collide = true, Vector3? scale = null)
        {
            var ci = new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(pos, rot, scale ?? Vector3.one) };
            if (!parts.TryGetValue(mat, out var list)) parts[mat] = list = new List<CombineInstance>();
            list.Add(ci);
            if (collide) solid.Add(ci);
        }

        public void Box(Vector3 center, Vector3 size, Material mat, float tex = 2f, bool collide = true, Vector3? euler = null) =>
            Add(BuildKit.WorldBox(size, tex), mat, center, Quaternion.Euler(euler ?? Vector3.zero), collide);

        /// <summary>A pipe or beam between two points.</summary>
        public void Pipe(Vector3 a, Vector3 b, float radius, Material mat, float tex = 2f, bool collide = true, int segments = 16)
        {
            var d = b - a;
            Add(Geo.Cylinder(radius, radius, d.magnitude, tex, segments), mat, a, Quaternion.FromToRotation(Vector3.up, d), collide);
        }

        public int Count => parts.Count;

        public GameObject Build(string name, Transform parent, string meshDir, bool isStatic = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(frame.GetColumn(3), frame.rotation);
            var i = 0;
            foreach (var kv in parts)
            {
                var child = i == 0 ? go : new GameObject($"{name}_{kv.Key.name}");
                if (child != go) child.transform.SetParent(go.transform, false);
                var mesh = new Mesh { name = $"{name}_{i}", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.CombineMeshes(kv.Value.ToArray(), true, true);
                mesh.RecalculateBounds();
                Geo.Save(mesh, $"{meshDir}/{name}_{i}.asset");
                child.AddComponent<MeshFilter>().sharedMesh = mesh;
                child.AddComponent<MeshRenderer>().sharedMaterial = kv.Key;
                if (isStatic) GameObjectUtility.SetStaticEditorFlags(child, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
                i++;
            }
            if (solid.Count > 0)
            {
                var col = new Mesh { name = $"{name}_collider", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                col.CombineMeshes(solid.ToArray(), true, true);
                Geo.Save(col, $"{meshDir}/{name}_collider.asset");
                go.AddComponent<MeshCollider>().sharedMesh = col;
            }
            return go;
        }
    }
}
