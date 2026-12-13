using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using static Slagwake.Editor.BuildKit;

namespace Slagwake.Editor
{
    public enum RoofKind { Flat, Gable, Sawtooth, None }

    /// <summary>A building: footprint size.x by size.z, walls size.y high, split into floors.</summary>
    public sealed class BuildingSpec
    {
        public Vector3 size;
        public int floors = 1;
        public Material wall, roof, trim, plinth;
        public float plinthHeight, wallTex = 2.5f, roofTex = 2.5f;
        public float windowW = 1.3f, windowH = 1.7f, sill = 1.0f, windowSpacing = 3.4f, litWindows;
        public bool[] windowSides = { true, true, true, true };
        /// <summary>Ground floor walkable: its windows are open holes and its doors open passages.</summary>
        public bool interior;
        public RoofKind roofKind = RoofKind.Flat;
        public float roofRise = 2.5f, sawBay = 8f;
        /// <summary>side 0 south (-Z), 1 east (+X), 2 north (+Z), 3 west (-X); u along the wall from its centre.</summary>
        public readonly List<(int side, float u, float w, float h)> doors = new List<(int, float, float, float)>();
    }

    /// <summary>Things maps are built from: buildings with real openings, rail track and rolling stock, sandbags,
    /// guns, towers and chain-link fence. All in metres, all combined into a few meshes each.</summary>
    internal static class Structures
    {
        // ---------------------------------------------------------------- shared materials

        public static Material Brick => TexMat("Brick", "red_brick_03", new Color(0.72f, 0.66f, 0.64f), 0.6f);
        public static Material BrickOld => TexMat("BrickOld", "brick_wall_02", new Color(0.8f, 0.76f, 0.72f), 0.6f);
        public static Material Concrete => TexMat("Concrete", "concrete_wall_008", new Color(0.78f, 0.78f, 0.76f), 0.7f);
        public static Material ConcreteSlab => TexMat("ConcreteSlab", "concrete_slab_wall", null, 0.7f);
        public static Material ConcreteFloor => TexMat("ConcreteFloor", "concrete_floor_worn_001", null, 0.8f);
        public static Material DirtyConcrete => TexMat("DirtyConcrete", "dirty_concrete", null, 0.7f);
        public static Material Corrugated => TexMat("Corrugated", "rusty_corrugated_iron", null, 0.8f);
        public static Material CorrugatedGrey => TexMat("CorrugatedGrey", "corrugated_iron_02", new Color(0.7f, 0.72f, 0.72f), 0.8f);
        public static Material Rust => TexMat("Rust", "rusty_metal_02", new Color(0.58f, 0.52f, 0.48f), 0.8f);
        public static Material Plate => TexMat("Plate", "metal_plate", new Color(0.55f, 0.56f, 0.55f), 0.8f);
        public static Material MachinePaint => Plain("MachinePaint", new Color(0.24f, 0.29f, 0.25f), 0.35f);
        public static Material DarkSteel => TexMat("DarkSteel", "metal_plate", new Color(0.2f, 0.2f, 0.21f), 0.7f);
        public static Material GunSteel => TexMat("GunSteel", "metal_plate", new Color(0.3f, 0.32f, 0.27f), 0.6f);
        public static Material Planks => TexMat("Planks", "weathered_plank_siding", null, 0.6f);
        public static Material BoxcarPaint => TexMat("BoxcarPaint", "weathered_plank_siding", new Color(0.58f, 0.27f, 0.19f), 0.5f);
        public static Material Wood => TexMat("Wood", "wood_planks_grey", new Color(0.62f, 0.55f, 0.48f), 0.5f);
        public static Material Sleeper => TexMat("Sleeper", "wood_planks_grey", new Color(0.36f, 0.31f, 0.27f), 0.4f);
        public static Material Ballast => TexMat("Ballast", "gravel_stones", new Color(0.7f, 0.68f, 0.66f), 0.6f);
        public static Material Sandbag => TexMat("Sandbag", "dirty_concrete", new Color(1.25f, 1.1f, 0.85f), 0.2f, 1.5f);
        public static Material Glass => Plain("GlassDark", new Color(0.035f, 0.04f, 0.045f), 0.92f, 0.1f);
        public static Material WindowLit => Glow("WindowLit", new Color(1f, 0.7f, 0.4f), 1.4f);

        // ---------------------------------------------------------------- buildings

        static readonly (Vector3 center, float yaw)[] Sides = new (Vector3, float)[4];

        public static GameObject Building(this MapKit k, string name, Vector3 origin, float yaw, BuildingSpec s)
        {
            var c = k.Build(origin, yaw);
            float W = s.size.x, H = s.size.y, D = s.size.z, t = 0.3f, fh = H / s.floors;
            var openings = new List<(int side, float u, float v, float w, float h, int kind)>();
            foreach (var d in s.doors) openings.Add((d.side, d.u, 0f, d.w, d.h, 2));
            for (var side = 0; side < 4; side++)
            {
                if (!s.windowSides[side]) continue;
                var L = side % 2 == 0 ? W : D - 2 * t;
                var n = Mathf.FloorToInt((L - 1.6f) / s.windowSpacing) + 1;
                if (n < 1) continue;
                var first = -(n - 1) * s.windowSpacing / 2f;
                for (var f = 0; f < s.floors; f++)
                for (var i = 0; i < n; i++)
                {
                    var u = first + i * s.windowSpacing;
                    var clash = false;
                    foreach (var d in s.doors)
                        if (d.side == side && Mathf.Abs(d.u - u) < (d.w + s.windowW) / 2f + 0.4f && f * fh < d.h)
                            clash = true;
                    if (clash) continue;
                    openings.Add((side, u, f * fh + s.sill, s.windowW, s.windowH, s.interior && f == 0 ? 1 : 0));
                }
            }

            for (var side = 0; side < 4; side++)
            {
                var L = side % 2 == 0 ? W : D - 2 * t;
                var wyaw = new[] { 0f, -90f, 180f, 90f }[side];
                var rot = Quaternion.Euler(0, wyaw, 0);
                var center = new[] { new Vector3(0, 0, -D / 2 + t / 2), new Vector3(W / 2 - t / 2, 0, 0), new Vector3(0, 0, D / 2 - t / 2), new Vector3(-W / 2 + t / 2, 0, 0) }[side];
                var uAxis = rot * Vector3.right;
                var inward = rot * Vector3.forward;
                var mine = openings.FindAll(o => o.side == side);
                var cuts = new List<float> { -L / 2, L / 2 };
                foreach (var o in mine)
                {
                    cuts.Add(Mathf.Clamp(o.u - o.w / 2, -L / 2, L / 2));
                    cuts.Add(Mathf.Clamp(o.u + o.w / 2, -L / 2, L / 2));
                }
                cuts.Sort();
                for (var i = 0; i + 1 < cuts.Count; i++)
                {
                    float a = cuts[i], b = cuts[i + 1];
                    if (b - a < 0.01f) continue;
                    var mid = (a + b) / 2;
                    var holes = mine.FindAll(o => Mathf.Abs(mid - o.u) < o.w / 2);
                    holes.Sort((p, q) => p.v.CompareTo(q.v));
                    var v0 = 0f;
                    foreach (var o in holes)
                    {
                        WallPiece(c, s, center, uAxis, wyaw, mid, b - a, v0, o.v, t);
                        v0 = Mathf.Max(v0, o.v + o.h);
                    }
                    WallPiece(c, s, center, uAxis, wyaw, mid, b - a, v0, H, t);
                }
                foreach (var o in mine)
                {
                    var p = center + uAxis * o.u;
                    if (o.kind == 0)
                        c.Box(p + Vector3.up * (o.v + o.h / 2) + inward * 0.08f, new Vector3(o.w, o.h, 0.05f),
                            k.Chance(s.litWindows) ? WindowLit : Glass, 2f, true, new Vector3(0, wyaw, 0));
                    if (o.kind < 2) // sill
                        c.Box(p + Vector3.up * (o.v - 0.04f) - inward * 0.04f, new Vector3(o.w + 0.16f, 0.08f, t + 0.12f),
                            s.trim ?? Concrete, 2f, true, new Vector3(0, wyaw, 0));
                    else if (!s.interior) // a shut door in the opening
                        c.Box(p + Vector3.up * (o.h / 2) + inward * 0.1f, new Vector3(o.w, o.h, 0.08f), Plate, 2f, true, new Vector3(0, wyaw, 0));
                }
                for (var f = 1; f < s.floors; f++) // floor bands
                    c.Box(center + Vector3.up * (f * fh) - inward * 0.05f, new Vector3(L + (side % 2 == 0 ? 0.1f : 0f), 0.2f, t + 0.1f),
                        s.trim ?? Concrete, 2f, true, new Vector3(0, wyaw, 0));
            }

            c.Box(new Vector3(0, 0.06f, 0), new Vector3(W - 2 * t, 0.12f, D - 2 * t), ConcreteFloor, 3f);
            if (s.interior && s.floors > 1)
                c.Box(new Vector3(0, fh, 0), new Vector3(W - 2 * t, 0.25f, D - 2 * t), Concrete, 3f);
            Roof(k, c, s, W, H, D);
            return k.Finish(c, name);
        }

        static void WallPiece(Combiner c, BuildingSpec s, Vector3 center, Vector3 uAxis, float wyaw, float u, float len, float v0, float v1, float t)
        {
            if (v1 - v0 < 0.01f) return;
            void Piece(float a, float b, Material m)
            {
                if (b - a < 0.01f) return;
                c.Box(center + uAxis * u + Vector3.up * ((a + b) / 2), new Vector3(len, b - a, t), m, s.wallTex, true, new Vector3(0, wyaw, 0));
            }
            if (s.plinth && v0 < s.plinthHeight)
            {
                Piece(v0, Mathf.Min(v1, s.plinthHeight), s.plinth);
                Piece(Mathf.Max(v0, s.plinthHeight), v1, s.wall);
            }
            else Piece(v0, v1, s.wall);
        }

        static void Roof(MapKit k, Combiner c, BuildingSpec s, float W, float H, float D)
        {
            var roofMat = s.roof ?? Concrete;
            switch (s.roofKind)
            {
                case RoofKind.Flat:
                    c.Box(new Vector3(0, H + 0.15f, 0), new Vector3(W, 0.3f, D), roofMat, s.roofTex);
                    foreach (var (p, size) in new[]
                             {
                                 (new Vector3(0, H + 0.6f, -D / 2 + 0.15f), new Vector3(W, 0.6f, 0.3f)), (new Vector3(0, H + 0.6f, D / 2 - 0.15f), new Vector3(W, 0.6f, 0.3f)),
                                 (new Vector3(-W / 2 + 0.15f, H + 0.6f, 0), new Vector3(0.3f, 0.6f, D - 0.6f)), (new Vector3(W / 2 - 0.15f, H + 0.6f, 0), new Vector3(0.3f, 0.6f, D - 0.6f)),
                             })
                        c.Box(p, size, s.trim ?? Concrete, 2f);
                    break;
                case RoofKind.Gable:
                    c.Add(Geo.Prism(new Vector3(W + 0.5f, s.roofRise, D + 0.5f), s.roofTex), roofMat, new Vector3(0, H, 0), Quaternion.identity);
                    break;
                case RoofKind.Sawtooth:
                    var bays = Mathf.Max(1, Mathf.RoundToInt(D / s.sawBay));
                    var bay = D / bays;
                    for (var i = 0; i < bays; i++)
                    {
                        var z = -D / 2 + bay * (i + 0.5f);
                        c.Add(Geo.Prism(new Vector3(bay, s.roofRise, W), s.roofTex, 0.5f), roofMat, new Vector3(0, H, z), Quaternion.Euler(0, -90, 0));
                        c.Box(new Vector3(0, H + s.roofRise / 2, z + bay / 2 - 0.05f), new Vector3(W - 0.4f, s.roofRise * 0.8f, 0.05f),
                            k.Chance(s.litWindows) ? WindowLit : Glass, 2f, false);
                    }
                    c.Box(new Vector3(0, H + 0.1f, 0), new Vector3(W, 0.2f, D), roofMat, s.roofTex); // ceiling deck under the bays
                    break;
            }
        }

        // ---------------------------------------------------------------- rail

        public const float Gauge = 1.435f;

        /// <summary>Straight track on ballast from a to b (y = ground level).</summary>
        public static void Track(this MapKit k, Vector3 a, Vector3 b)
        {
            var d = b - a;
            d.y = 0;
            var c = k.Build(a, Quaternion.LookRotation(d).eulerAngles.y);
            var L = d.magnitude;
            c.Box(new Vector3(0, 0.12f, L / 2), new Vector3(3.6f, 0.36f, L), Ballast, 2.5f);
            var sleeper = WorldBox(new Vector3(2.6f, 0.15f, 0.24f), 1.5f);
            for (var z = 0.3f; z < L; z += 0.66f)
                c.Add(sleeper, Sleeper, new Vector3(0, 0.36f, z), Quaternion.identity, false);
            foreach (var x in new[] { -Gauge / 2 - 0.035f, Gauge / 2 + 0.035f })
            {
                c.Box(new Vector3(x, 0.5f, L / 2), new Vector3(0.07f, 0.13f, L), Rust, 2f, false);
                c.Box(new Vector3(x, 0.445f, L / 2), new Vector3(0.14f, 0.025f, L), Rust, 2f, false); // foot
            }
            k.Finish(c, "Track");
        }

        static void Wheelset(Combiner c, float z, float r, float y)
        {
            foreach (var x in new[] { -Gauge / 2 - 0.035f, Gauge / 2 + 0.035f })
                c.Add(Geo.Cylinder(r, r, 0.14f, 1f, 18), DarkSteel, new Vector3(x - 0.07f * Mathf.Sign(x) * -1f, y, z), Quaternion.Euler(0, 0, 90), false);
            c.Pipe(new Vector3(-0.85f, y, z), new Vector3(0.85f, y, z), 0.07f, DarkSteel, 1f, false, 8);
        }

        /// <summary>A covered goods wagon on the track at pos (rail level y = ground + 0.5), facing yaw.</summary>
        public static GameObject Boxcar(this MapKit k, Vector3 pos, float yaw, Material body = null, bool open = false)
        {
            var c = k.Build(pos, yaw);
            body ??= BoxcarPaint;
            const float y0 = 0.55f;
            c.Box(new Vector3(0, y0 + 0.75f, 0), new Vector3(2.5f, 0.35f, 12.4f), DarkSteel, 2f);
            c.Box(new Vector3(0, y0 + 2.35f, 0), new Vector3(2.8f, 2.9f, 12f), body, 2f);
            c.Add(Geo.Prism(new Vector3(2.95f, 0.35f, 12.15f), 2f), DarkSteel, new Vector3(0, y0 + 3.8f, 0), Quaternion.identity);
            foreach (var x in new[] { -1.43f, 1.43f })
            {
                c.Box(new Vector3(x, y0 + 2.25f, 0), new Vector3(0.06f, 2.4f, 2.4f), open ? DarkSteel : Plate, 2f, false);
                c.Box(new Vector3(x, y0 + 3.55f, 0), new Vector3(0.1f, 0.08f, 5.2f), DarkSteel, 2f, false);
            }
            foreach (var z in new[] { -4.3f, 4.3f })
            {
                c.Box(new Vector3(0, y0 + 0.4f, z), new Vector3(2.1f, 0.3f, 2.5f), DarkSteel, 2f, false);
                Wheelset(c, z - 0.9f, 0.46f, y0 - 0.04f + 0.46f - 0.5f + 0.5f);
                Wheelset(c, z + 0.9f, 0.46f, y0 - 0.04f + 0.46f - 0.5f + 0.5f);
            }
            foreach (var z in new[] { -6.35f, 6.35f })
                c.Box(new Vector3(0, y0 + 0.75f, z), new Vector3(0.3f, 0.25f, 0.4f), DarkSteel, 1f, false);
            return k.Finish(c, "Boxcar");
        }

        /// <summary>A tank wagon (the ash cars).</summary>
        public static GameObject TankCar(this MapKit k, Vector3 pos, float yaw, Material shell = null)
        {
            var c = k.Build(pos, yaw);
            shell ??= DarkSteel;
            const float y0 = 0.55f;
            c.Box(new Vector3(0, y0 + 0.75f, 0), new Vector3(2.5f, 0.35f, 11.4f), DarkSteel, 2f);
            c.Add(Geo.Cylinder(1.35f, 1.35f, 10f, 2f, 28), shell, new Vector3(0, y0 + 2.3f, -5f), Quaternion.Euler(90, 0, 0));
            c.Add(Geo.Cylinder(0.55f, 0.55f, 0.6f, 1f, 16), shell, new Vector3(0, y0 + 3.55f, 0), Quaternion.identity);
            c.Box(new Vector3(0, y0 + 1.05f, 0), new Vector3(3f, 0.06f, 10.4f), Wood, 2f, false); // walkway
            foreach (var z in new[] { -3.9f, 3.9f })
            {
                c.Box(new Vector3(0, y0 + 0.4f, z), new Vector3(2.1f, 0.3f, 2.5f), DarkSteel, 2f, false);
                Wheelset(c, z - 0.9f, 0.46f, y0 + 0.46f);
                Wheelset(c, z + 0.9f, 0.46f, y0 + 0.46f);
            }
            return k.Finish(c, "TankCar");
        }

        /// <summary>A small tank locomotive with its tender behind (+Z is the front).</summary>
        public static GameObject Locomotive(this MapKit k, Vector3 pos, float yaw)
        {
            var c = k.Build(pos, yaw);
            const float y0 = 0.55f;
            var black = DarkSteel;
            c.Box(new Vector3(0, y0 + 0.9f, 0), new Vector3(2.4f, 0.5f, 11.5f), black, 2f);
            c.Add(Geo.Cylinder(0.85f, 0.85f, 6.4f, 2f, 28), black, new Vector3(0, y0 + 2.45f, -1.2f), Quaternion.Euler(90, 0, 0));
            c.Add(Geo.Cylinder(0.92f, 0.92f, 1.1f, 2f, 28), black, new Vector3(0, y0 + 2.45f, 5.2f), Quaternion.Euler(90, 0, 0));
            c.Add(Geo.Cylinder(0.26f, 0.32f, 1.2f, 1f, 16), black, new Vector3(0, y0 + 3.2f, 5.6f), Quaternion.identity);
            c.Add(Geo.Cylinder(0.42f, 0.36f, 0.7f, 1f, 16), black, new Vector3(0, y0 + 3.15f, 2.2f), Quaternion.identity);
            c.Box(new Vector3(0, y0 + 2.7f, -3.2f), new Vector3(2.7f, 2.7f, 2.6f), black, 2f);
            c.Box(new Vector3(0, y0 + 4.15f, -3.2f), new Vector3(2.95f, 0.12f, 3f), black, 2f);
            c.Box(new Vector3(0, y0 + 2.2f, -7.2f), new Vector3(2.7f, 2.1f, 4.8f), black, 2f);
            c.Add(Geo.Prism(new Vector3(2.4f, 0.6f, 4.2f), 1.5f), TexMat("Coal", "aerial_rocks_02", new Color(0.12f, 0.12f, 0.12f), 0.3f),
                new Vector3(0, y0 + 3.25f, -7.2f), Quaternion.identity, false);
            foreach (var z in new[] { 2.4f, 0.6f, -1.2f })
            foreach (var x in new[] { -0.82f, 0.82f })
                c.Add(Geo.Cylinder(0.78f, 0.78f, 0.12f, 1f, 24), black, new Vector3(x, y0 + 0.78f - 0.5f + 0.5f, z), Quaternion.Euler(0, 0, 90), false);
            foreach (var z in new[] { -5.8f, -8.6f })
                Wheelset(c, z, 0.46f, y0 + 0.46f);
            Wheelset(c, 4.6f, 0.46f, y0 + 0.46f);
            return k.Finish(c, "Locomotive");
        }

        // ---------------------------------------------------------------- military

        /// <summary>A curved wall of sandbags, three courses high, centred on c from angle a0 to a1 (degrees, 0 = +Z).</summary>
        public static GameObject Sandbags(this MapKit k, Vector3 center, float radius, float a0, float a1, int courses = 3)
        {
            var c = k.Build(center);
            var bag = Bag();
            for (var row = 0; row < courses; row++)
            {
                var step = 0.58f / radius * Mathf.Rad2Deg;
                for (var a = a0 + (row % 2) * step / 2; a <= a1; a += step)
                {
                    var dir = Quaternion.Euler(0, a, 0);
                    c.Add(bag, Sandbag, dir * (Vector3.forward * radius) + Vector3.up * (0.11f + row * 0.21f),
                        dir * Quaternion.Euler(k.R(-4, 4), 90 + k.R(-6, 6), k.R(-3, 3)), true);
                }
            }
            return k.Finish(c, "Sandbags");
        }

        /// <summary>A sandbag: a squashed cylinder lying along X, centred on its pivot.</summary>
        static Mesh Bag()
        {
            var m = Geo.Cylinder(0.17f, 0.17f, 0.56f, 0.8f, 12);
            var t = Matrix4x4.TRS(new Vector3(0.28f, 0, 0), Quaternion.Euler(0, 0, 90), new Vector3(0.64f, 1f, 1f));
            var n = t.inverse.transpose;
            var v = m.vertices; var nn = m.normals;
            for (var i = 0; i < v.Length; i++) { v[i] = t.MultiplyPoint3x4(v[i]); nn[i] = n.MultiplyVector(nn[i]).normalized; }
            m.vertices = v; m.normals = nn;
            m.RecalculateBounds();
            m.RecalculateTangents();
            return m;
        }

        /// <summary>A field gun pointing along yaw: shield, barrel, recuperator, wheels and split trail.</summary>
        public static GameObject FieldGun(this MapKit k, Vector3 pos, float yaw, float elevation = 18f)
        {
            var c = k.Build(pos, yaw);
            var steel = GunSteel;
            var tilt = Quaternion.Euler(-elevation, 0, 0);
            var pivot = new Vector3(0, 1.05f, 0.2f);
            c.Add(Geo.Cylinder(0.065f, 0.055f, 3.1f, 1f, 14), steel, pivot + tilt * new Vector3(0, 0.08f, -0.6f), tilt * Quaternion.Euler(90, 0, 0));
            c.Add(Geo.Cylinder(0.09f, 0.09f, 0.3f, 1f, 14), steel, pivot + tilt * new Vector3(0, 0.08f, 2.4f), tilt * Quaternion.Euler(90, 0, 0));
            c.Add(Geo.Cylinder(0.09f, 0.09f, 1.5f, 1f, 12), steel, pivot + tilt * new Vector3(0, -0.12f, -0.5f), tilt * Quaternion.Euler(90, 0, 0));
            c.Box(pivot + tilt * new Vector3(0, 0, -0.75f), new Vector3(0.32f, 0.3f, 0.6f), steel, 1f, true, tilt.eulerAngles);
            c.Box(new Vector3(0, 1.0f, 0.55f), new Vector3(1.9f, 1.25f, 0.04f), steel, 1.5f, true, new Vector3(-8, 0, 0));
            c.Box(new Vector3(0, 0.6f, 0.45f), new Vector3(1.6f, 0.12f, 0.12f), steel, 1f, false);
            foreach (var x in new[] { -0.85f, 0.85f })
            {
                c.Add(Geo.Cylinder(0.6f, 0.6f, 0.1f, 1f, 22), Wood, new Vector3(x + (x > 0 ? 0 : 0.1f), 0.6f, 0.45f), Quaternion.Euler(0, 0, x > 0 ? 90 : -90));
                c.Pipe(new Vector3(x * 0.25f, 0.55f, 0.3f), new Vector3(x * 1.1f, 0.12f, -2.6f), 0.07f, steel, 1f, true, 8);
            }
            return k.Finish(c, "FieldGun");
        }

        /// <summary>A wooden watchtower with a platform at height h.</summary>
        public static GameObject Watchtower(this MapKit k, Vector3 pos, float yaw, float h = 6f)
        {
            var c = k.Build(pos, yaw);
            const float half = 1.5f;
            foreach (var x in new[] { -half, half })
            foreach (var z in new[] { -half, half })
            {
                c.Pipe(new Vector3(x * 1.15f, 0, z * 1.15f), new Vector3(x, h + 1.1f, z), 0.1f, Wood, 1.5f, true, 8);
            }
            for (var y = 1.5f; y < h; y += 2.2f) // braces
            {
                c.Pipe(new Vector3(-half * 1.1f, y, -half * 1.1f), new Vector3(half * 1.1f, y + 1.6f, -half * 1.1f), 0.05f, Wood, 1.5f, false, 6);
                c.Pipe(new Vector3(half * 1.1f, y, half * 1.1f), new Vector3(-half * 1.1f, y + 1.6f, half * 1.1f), 0.05f, Wood, 1.5f, false, 6);
            }
            c.Box(new Vector3(0, h, 0), new Vector3(3.6f, 0.14f, 3.6f), Wood, 2f);
            foreach (var (p, s) in new[]
                     {
                         (new Vector3(0, h + 0.55f, -1.75f), new Vector3(3.6f, 0.9f, 0.06f)), (new Vector3(0, h + 0.55f, 1.75f), new Vector3(3.6f, 0.9f, 0.06f)),
                         (new Vector3(-1.75f, h + 0.55f, 0), new Vector3(0.06f, 0.9f, 3.6f)), (new Vector3(1.75f, h + 0.55f, 0), new Vector3(0.06f, 0.9f, 3.6f)),
                     })
                c.Box(p, s, Planks, 2f);
            c.Add(Geo.Prism(new Vector3(4.2f, 0.9f, 4.2f), 2f), Corrugated, new Vector3(0, h + 2.3f, 0), Quaternion.identity, false);
            return k.Finish(c, "Watchtower");
        }

        // ---------------------------------------------------------------- fence

        static Material chainLink;

        /// <summary>Chain-link mesh on steel posts with three strands of barbed wire, from a to b, with an optional gap.</summary>
        public static void Fence(this MapKit k, Vector3 a, Vector3 b, float gapFrom = -1f, float gapTo = -1f, float height = 2.4f)
        {
            chainLink ??= ChainLinkMaterial();
            var d = b - a;
            d.y = 0;
            var L = d.magnitude;
            var c = k.Build(a, Quaternion.LookRotation(d).eulerAngles.y);
            const float bay = 3f;
            var bays = Mathf.Max(1, Mathf.RoundToInt(L / bay));
            var step = L / bays;
            for (var i = 0; i < bays; i++)
            {
                float z0 = i * step, z1 = z0 + step;
                var inGap = gapFrom >= 0 && z1 > gapFrom && z0 < gapTo;
                var groundA = k.Height(a.x + (d.normalized * z0).x, a.z + (d.normalized * z0).z) - a.y;
                if (!inGap)
                {
                    c.Box(new Vector3(0, groundA + height / 2, (z0 + z1) / 2), new Vector3(0.01f, height, step), chainLink, 0.2f);
                    c.Pipe(new Vector3(0, groundA + height, z0), new Vector3(0, groundA + height, z1), 0.025f, Plate, 1f, false, 6);
                }
                if (!inGap || (z0 <= gapFrom + 0.01f))
                {
                    c.Pipe(new Vector3(0, groundA - 0.3f, z0), new Vector3(0, groundA + height + 0.1f, z0), 0.035f, Plate, 1f, true, 8);
                    c.Pipe(new Vector3(0, groundA + height + 0.1f, z0), new Vector3(0.35f, groundA + height + 0.45f, z0), 0.02f, Plate, 1f, false, 6);
                }
                if (!inGap)
                    for (var w = 0; w < 3; w++)
                        c.Pipe(new Vector3(0.1f + w * 0.11f, groundA + height + 0.18f + w * 0.11f, z0),
                            new Vector3(0.1f + w * 0.11f, groundA + height + 0.18f + w * 0.11f, z1), 0.006f, Rust, 1f, false, 4);
            }
            if (gapFrom >= 0) // the torn panel lying flat in the gap
                c.Box(new Vector3(-1.1f, k.Height(a.x, a.z) - a.y + 0.05f, (gapFrom + gapTo) / 2), new Vector3(height * 0.9f, 0.01f, gapTo - gapFrom), chainLink, 0.2f,
                    false, new Vector3(0, 0, 0));
            k.Finish(c, "Fence");
        }

        /// <summary>Galvanised diamond mesh, drawn once into a tiling alpha-tested texture.</summary>
        static Material ChainLinkMaterial()
        {
            var path = $"{Generated}/Textures/chain_link.png";
            if (!File.Exists(path))
            {
                Folder($"{Generated}/Textures");
                const int n = 128;
                var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
                for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f, v = (y + 0.5f) / n * 2f; // two diamonds per tile
                    var d1 = Mathf.Abs(Mathf.Repeat(u + v, 1f) - 0.5f);
                    var d2 = Mathf.Abs(Mathf.Repeat(u - v, 1f) - 0.5f);
                    var wire = Mathf.Max(Mathf.Clamp01(1f - (0.5f - d1) * 30f), Mathf.Clamp01(1f - (0.5f - d2) * 30f));
                    var shade = 0.55f + 0.25f * Mathf.Sin((u + v) * 25f);
                    tex.SetPixel(x, y, new Color(shade, shade, shade * 1.02f, wire));
                }
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.alphaIsTransparency = true;
                imp.mipMapsPreserveCoverage = true;
                imp.alphaTestReferenceValue = 0.4f;
                imp.SaveAndReimport();
            }
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "ChainLink" };
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.4f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.SetFloat("_Cull", 0f);
            m.SetFloat("_Metallic", 0.6f);
            m.SetFloat("_Smoothness", 0.45f);
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            m.SetOverrideTag("RenderType", "TransparentCutout");
            return Asset(m, $"{Generated}/Materials/ChainLink.mat");
        }
    }
}
