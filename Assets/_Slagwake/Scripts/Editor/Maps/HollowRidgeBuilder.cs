using UnityEngine;
using static Slagwake.Editor.BuildKit;
using static Slagwake.Editor.MapKit;
using static Slagwake.Editor.Structures;

namespace Slagwake.Editor
{
    /// <summary>
    /// Mission 3, Hollow Ridge, dawn. A forest road climbs north through pines to a crest where three field guns
    /// sit in sandbag pits around an old weather observatory; past the crest the ground falls away to the pass and
    /// the valley in morning fog. The winter sun is low in the south-east, shining up the valley. +Z is north.
    /// </summary>
    internal static class HollowRidgeBuilder
    {
        public const string SceneName = "M3_HollowRidge";
        static readonly (float x, float z)[] Guns = { (-55f, 62f), (0f, 72f), (55f, 58f) };
        static readonly Vector2 Observatory = new Vector2(0f, 112f);

        static float S(float e0, float e1, float x)
        {
            var t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3 - 2 * t);
        }

        /// <summary>The forest road's centre line.</summary>
        static float RoadX(float z) => 24f * Mathf.Sin(z / 42f) + 6f * Mathf.Sin(z / 13f);

        static float Raw(float x, float z)
        {
            var slope = 48f * S(-175f, 42f, z) + 5f * Fbm(x / 40f, z / 40f) - 2.5f;
            var plateau = z > 42f ? 2.5f * Fbm(x / 30f, z / 30f) : 0f;
            var drop = -95f * S(145f, 265f, z);
            var ex = Mathf.Max(Mathf.Abs(x) - 120f, 0f);
            var sides = S(0f, 140f, ex) * (40f + 150f * Fbm(x / 160f, z / 160f));
            return slope + plateau + drop + sides;
        }

        static float Height(float x, float z)
        {
            var h = Raw(x, z);
            if (z < 46f && z > -200f) // the road is cut level across the slope
            {
                var d = Mathf.Abs(x - RoadX(z));
                h = Mathf.Lerp(Raw(RoadX(z), z), h, S(3f, 7f, d));
            }
            foreach (var g in Guns) h = Flatten(h, x, z, g.x, g.z, 7f, 12f);
            h = Flatten(h, x, z, Observatory.x, Observatory.y - 6f, 22f, 32f);
            return h;
        }

        static float Flatten(float h, float x, float z, float cx, float cz, float r0, float r1)
        {
            var d = Mathf.Sqrt((x - cx) * (x - cx) + (z - cz) * (z - cz));
            return Mathf.Lerp(Raw(cx, cz), h, S(r0, r1, d));
        }

        public static string Build()
        {
            var k = new MapKit(SceneName, 1953);
            k.MakeTerrain(800f, -110f, 260f, Height,
                ("forest_ground_04", 5f), ("snow_02", 5f), ("rocky_terrain_02", 8f), ("brown_mud_leaves_01", 5f), ("gravel_stones", 4f));
            k.Paint((x, z, h, slope, w) =>
            {
                var n = Fbm(x / 12f, z / 12f);
                if (slope > 36f) { w[2] = 1f; w[1] = S(50f, 36f, slope) * 0.7f; return; }
                if (z < 46f && Mathf.Abs(x - RoadX(z)) < 3.2f) { w[3] = 1f; w[4] = 0.4f; w[1] = S(0.6f, 0.7f, n) * 0.4f; return; }
                if (z >= 46f) { w[1] = 1f; w[4] = S(0.55f, 0.7f, n) * 0.5f; w[2] = S(0.6f, 0.75f, Fbm(x / 6f, z / 6f)) * 0.5f; return; }
                w[0] = 1f;
                w[1] = S(0.48f, 0.66f, n) * 0.9f;
            });

            // winter morning: the sun low in the south-east comes up the valley (from due east the side walls shade the battery)
            k.Sky("qwantani_dawn_puresky", 0.9f, 34.7f - 150f, 0.75f);
            k.Sun(150f, 15f, new Color(1f, 0.74f, 0.56f), 2.2f);
            k.Ambient(new Color(0.36f, 0.42f, 0.54f), new Color(0.34f, 0.35f, 0.4f), new Color(0.12f, 0.12f, 0.14f));
            k.Fog(new Color(0.62f, 0.66f, 0.72f), 0.006f);
            k.Post(new Grade { exposure = 0.15f, contrast = 12f, saturation = -8f, temperature = -4f, bloom = 0.4f, vignette = 0.26f, grain = 0.2f });

            Forest(k);
            Battery(k);
            var radio = ObservatoryHill(k);
            Mission(k, radio);
            Dressing(k);
            Viewpoints(k);
            return k.Save();
        }

        static void Forest(MapKit k)
        {
            k.Forest(new Rect(-150, -200, 300, 250), 760, 4.6f, (x, z) => z < 40f && Mathf.Abs(x - RoadX(z)) > 5.5f && Fbm(x / 35f, z / 35f) > 0.33f);
            k.Forest(new Rect(-260, -200, 520, 420), 260, 7f, (x, z) => (Mathf.Abs(x) > 125f || z > 160f) && k.Height(x, z) < 120f);
            k.Forest(new Rect(-120, 40, 240, 100), 40, 9f, (x, z) => Mathf.Abs(x) > 70f || z > 128f);
            for (var i = 0; i < 70; i++)
            {
                var z = k.R(-190f, 40f);
                var x = k.R(-115f, 115f);
                if (Mathf.Abs(x - RoadX(z)) < 6f) continue;
                var id = k.Pick("rock_face_01", "rock_face_02", "rock_moss_set_01", "rock_moss_set_02", "fern_02", "fern_02", "shrub_02", "tree_stump_01", "dry_branches_medium_01");
                var big = id.StartsWith("rock");
                k.PropFit(id, k.T(x, z, big ? -0.3f : -0.05f), k.R(0, 360), big ? k.R(0.8f, 1.7f) : k.R(0.8f, 1.2f), big);
            }
            // fallen logs across the slope give cover on the way up
            for (var i = 0; i < 12; i++)
            {
                var z = k.R(-160f, 30f);
                var x = RoadX(z) + (k.Chance(0.5f) ? 1 : -1) * k.R(8f, 30f);
                var c = k.Build(k.T(x, z, 0.3f), k.R(0, 180));
                c.Add(Geo.Cylinder(0.35f, 0.3f, 7f, 1.5f, 14), TexMat("Bark", "pine_tree_01_bark", null, 0.4f), new Vector3(0, 0, -3.5f), Quaternion.Euler(90, 0, 0));
                k.Finish(c, "Log");
            }
            k.Ambience(k.Audio.WindLoop, 0.4f);
        }

        static void Battery(MapKit k)
        {
            foreach (var (x, z) in Guns)
            {
                var p = k.T(x, z);
                k.Sandbags(p, 4.6f, -150f, 150f);
                k.FieldGun(p, 0f, 24f);
                k.Prop("old_military_crate", p + new Vector3(-2.6f, 0, -2.2f), 70f);
                k.Prop("wooden_military_crate", p + new Vector3(2.4f, 0, -2.4f), 100f);
                k.Prop("ammo_box", p + new Vector3(1.8f, 0, 1.6f), 20f, 1f, false);
                k.Prop("ammo_box", p + new Vector3(2.1f, 0, 1.2f), 40f, 1f, false);
                k.Prop("stick_grenade", p + new Vector3(-2.2f, 0.3f, -2.1f), 30f, 1f, false);
            }
            // trench-line sandbags along the crest
            foreach (var (x, z, a0, a1) in new[] { (-28f, 50f, -60f, 60f), (28f, 48f, -60f, 60f), (-90f, 56f, -40f, 40f), (88f, 52f, -40f, 40f) })
                k.Sandbags(k.T(x, z - 14f), 14f, a0, a1, 2);
            k.Watchtower(k.T(-35f, 92f), 20f, 5f);
            k.Watchtower(k.T(40f, 95f), -15f, 5f);
        }

        /// <summary>Builds the observatory and returns where Veil's radio stands.</summary>
        static Vector3 ObservatoryHill(MapKit k)
        {
            var o = k.T(Observatory.x, Observatory.y);
            var plaster = TexMat("Plaster", "concrete_wall_008", new Color(0.86f, 0.85f, 0.8f), 0.6f);
            var copper = Plain("DomeCopper", new Color(0.3f, 0.45f, 0.4f), 0.35f); // weathered: green patina, not bare metal
            var c = k.Build(o);
            c.Add(Geo.Cylinder(7.4f, 7.4f, 0.8f, 2f, 48), Concrete, Vector3.zero, Quaternion.identity);
            c.Add(Geo.Cylinder(7f, 7f, 8f, 2.5f, 48), plaster, new Vector3(0, 0.8f, 0), Quaternion.identity);
            c.Add(Geo.Cylinder(7.25f, 7.25f, 0.35f, 1f, 48), Concrete, new Vector3(0, 8.8f, 0), Quaternion.identity);
            c.Add(Geo.Dome(7.1f, 2f, 48, 12), copper, new Vector3(0, 9.1f, 0), Quaternion.identity);
            c.Box(new Vector3(0, 13.4f, 2.2f), new Vector3(1.4f, 4.5f, 5.5f), DarkSteel, 1f, false, new Vector3(-38f, 0, 0)); // the shutter slot
            for (var i = 0; i < 8; i++)
            {
                var a = (i + 0.5f) * 45f;
                var dir = Quaternion.Euler(0, a, 0) * Vector3.forward;
                c.Box(dir * 7.02f + Vector3.up * 5.5f, new Vector3(1f, 1.6f, 0.08f), Glass, 1f, false, new Vector3(0, a, 0));
            }
            k.Finish(c, "Observatory");

            var annex = new BuildingSpec
            {
                size = new Vector3(16, 4.4f, 9), wall = plaster, trim = Concrete, roof = Concrete, interior = true, windowSpacing = 3.4f, litWindows = 0.3f,
            };
            annex.doors.Add((0, 3f, 1.8f, 2.4f));
            annex.doors.Add((3, 0f, 1.6f, 2.3f));
            var ap = o + new Vector3(-3f, 0, -12.5f);
            k.Building("ObservatoryAnnex", ap, 0f, annex);
            var desk = k.Prop("metal_office_desk", ap + new Vector3(-4.5f, 0.12f, 2.6f), 0f);
            var radio = k.Prop("vintage_radio_transceiver", desk.transform.position + new Vector3(0.2f, 0.79f, 0.1f), 180f, 1f, false);
            k.Prop("metal_stool_01", ap + new Vector3(-4.3f, 0.12f, 1.4f), 10f, 1f, false);
            k.Prop("steel_frame_shelves_01", ap + new Vector3(7.3f, 0.12f, 1.5f), 270f, 0.1f);
            k.Prop("wall_clock", ap + new Vector3(-4.5f, 2.4f, 4.15f), 180f, 1f, false);
            k.Prop("medical_box", ap + new Vector3(5f, 0.12f, -3.6f), 0f, 1f, false);
            k.Prop("metal_jerrycan_green", ap + new Vector3(6.4f, 0.12f, -3.7f), 30f, 1f, false);
            PointLight("AnnexLamp", k.Lights, ap + new Vector3(-2f, 3.6f, 0), new Color(1f, 0.8f, 0.55f), 12f, 12f, true);
            k.Prop("caged_hanging_light", ap + new Vector3(-2f, 4.3f, 0), 0f, 1f, false);

            // radio mast with its warning lamp, and the Legion flag
            var m = k.Build(o + new Vector3(16f, 0, -6f));
            for (var i = 0; i < 3; i++)
            {
                var a = Quaternion.Euler(0, i * 120f, 0);
                m.Pipe(a * new Vector3(0, 0, 0.9f), a * new Vector3(0, 30f, 0.25f), 0.06f, DarkSteel, 2f, i == 0, 8);
                for (var y = 1.5f; y < 29f; y += 2.5f)
                {
                    var t0 = y / 30f;
                    var b = Quaternion.Euler(0, (i + 1) * 120f, 0);
                    var r0 = Mathf.Lerp(0.9f, 0.25f, t0);
                    var r1 = Mathf.Lerp(0.9f, 0.25f, (y + 2.4f) / 30f);
                    m.Pipe(a * new Vector3(0, y, r0), b * new Vector3(0, y + 2.4f, r1), 0.025f, DarkSteel, 1f, false, 5);
                }
            }
            k.Finish(m, "RadioMast");
            var warn = Block("MastLamp", k.Props, o + new Vector3(16f, 30.3f, -6f), Vector3.one * 0.35f, Glow("RedLamp", new Color(1f, 0.1f, 0.05f), 8f), 1f, false);
            PointLight("MastLight", warn.transform, Vector3.zero, new Color(1f, 0.15f, 0.08f), 12f, 12f);
            var f = k.Build(o + new Vector3(-12f, 0, -20f));
            f.Pipe(Vector3.zero, new Vector3(0, 9f, 0), 0.06f, DarkSteel, 1f);
            f.Box(new Vector3(0.95f, 8.3f, 0), new Vector3(1.8f, 1.1f, 0.02f), Plain("LegionFlag", new Color(0.16f, 0.16f, 0.17f), 0.1f), 1f, false, new Vector3(0, 0, -6f));
            f.Box(new Vector3(0.95f, 8.3f, 0.015f), new Vector3(0.55f, 0.55f, 0.01f), Plain("LegionMark", new Color(0.55f, 0.08f, 0.06f), 0.1f), 1f, false, new Vector3(0, 0, -6f));
            k.Finish(f, "Flag");

            foreach (var (dx, dz, a0, a1) in new[] { (-14f, -24f, -80f, 80f), (14f, -24f, -80f, 80f) })
                k.Sandbags(o + new Vector3(dx, 0, dz), 3.2f, a0 + 180f, a1 + 180f);
            foreach (var p in new[] { new Vector3(-9f, 0, -4f), new Vector3(10f, 0, -2f), new Vector3(-20f, 0, -10f) })
            {
                k.Prop(k.Pick("old_military_crate", "wooden_military_crate"), o + p, k.R(0, 360));
                k.Prop(k.Pick("metal_jerrycan", "metal_jerrycan_green"), o + p + new Vector3(1.2f, 0, 0.4f), k.R(0, 360), 1f, false);
            }
            k.Prop("portable_generator", o + new Vector3(12f, 0, -9f), 200f);
            return radio.transform.position + Vector3.up * 0.25f;
        }

        static void Mission(MapKit k, Vector3 radioPos)
        {
            k.SpawnPlayer(k.T(RoadX(-182f), -182f), 0f);
            k.Bounds(new Vector2(-125, -195), new Vector2(125, 150));

            foreach (var (x, z, yaw) in new[] { (RoadX(-120f) + 2f, -120f, 180f), (-30f, -82f, 120f), (RoadX(-55f) - 3f, -55f, 160f), (-12f, -28f, 200f), (32f, -8f, 210f), (-26f, 14f, 170f) })
            {
                var p = k.T(x, z);
                k.Soldier(p, yaw, false, p, k.T(x + k.R(-12f, 12f), z + k.R(8f, 16f)));
            }
            var crews = new SoldierAI[6];
            for (var i = 0; i < 3; i++)
            {
                var p = k.T(Guns[i].x, Guns[i].z);
                crews[i * 2] = k.Soldier(p + new Vector3(-1.6f, 0, -1.5f), 180f);
                crews[i * 2 + 1] = k.Soldier(k.T(Guns[i].x + 3f, Guns[i].z - 6f), 200f);
            }
            k.Soldier(k.T(-30f, 74f), 90f, false, k.T(-30f, 74f), k.T(30f, 76f));
            var o = k.T(Observatory.x, Observatory.y);
            var guards = new[]
            {
                k.Soldier(o + new Vector3(-8f, 0, -22f), 180f), k.Soldier(o + new Vector3(9f, 0, -21f), 170f),
                k.Soldier(o + new Vector3(-5f, 0.12f, -12f), 90f), k.Soldier(o + new Vector3(-13f, 0, 4f), 200f),
                k.Soldier(o + new Vector3(12f, 0, 6f), 160f),
            };
            var reinforcements = k.Squad("Reinforcements",
                k.Soldier(k.T(-60f, 122f), 160f), k.Soldier(k.T(60f, 120f), 200f), k.Soldier(k.T(-40f, 138f), 170f), k.Soldier(k.T(42f, 136f), 190f));

            k.MakeDirector(2, "HOLLOW RIDGE", "Above the Kessel pass  ·  15 January 1951  ·  06:50",
                new[]
                {
                    Hale("Hollow Ridge. The battery is on the crest, around the old weather observatory."),
                    Hale("If those guns fire, the ash comes down on Varn. Climb through the trees and stay low."),
                },
                new[] { Hale("Kessel is ours. Come home, Elias.", 2f) });

            var climb = k.Objective<ReachObjective>("Climb through the pine forest under the battery", k.T(RoadX(36f), 36f));
            climb.radius = 9f;

            var names = new[] { "west", "centre", "east" };
            var done = new[]
            {
                new[] { Ward("One gun down.") },
                new[] { Veil("Sergeant Ward. You worked these mills once. You know what this valley owes us.", 6f) },
                new[] { Hale("That's the battery. Now Veil. He's in the observatory, on the radio to the guns in the pass.", 6f) },
            };
            for (var i = 0; i < 3; i++)
            {
                var p = k.T(Guns[i].x, Guns[i].z);
                var blast = k.Blast(p + Vector3.up * 1f);
                var charge = k.Charge(p, 6f, blast);
                var use = k.Use($"Destroy the gun positions: the {names[i]} gun ({i + 1} of 3)", p + new Vector3(0, 1.1f, -0.7f), "Hold E to set the charge", 2.5f);
                use.activateOnDone = i == 2 ? new[] { charge, reinforcements } : new[] { charge };
                use.onDone = done[i];
                if (i == 0) use.onStart = new[] { Hale("Three guns. A charge on each breech, then get clear.") };
            }

            var take = k.Objective<ClearObjective>("Take the observatory", o + new Vector3(0, 2f, -10f));
            take.soldiers = guards;

            var stop = k.Use("Stop Veil from radioing the fire order", radioPos, "Hold E to cut the radio", 2f);
            stop.onStart = new[] { Veil("All guns in the pass, this is Veil. Fire order stands. On my mark...") };
            stop.onDone = new[] { Ward("No more orders, Veil.") };
        }

        /// <summary>
        /// The forest floor: dry grass, ferns and scrub between the pines (none on the road or the snow patches),
        /// deadfall, stumps, roots and boulders, a telephone line up the road to the observatory, light snow, and the
        /// guns in the pass thudding to the north.
        /// </summary>
        static void Dressing(MapKit k)
        {
            bool Road(float x, float z) => z < 46f && Mathf.Abs(x - RoadX(z)) < 4f;
            float Bare(float x, float z) => S(0.56f, 0.42f, Fbm(x / 12f, z / 12f)); // the snow patches the terrain paint uses
            k.Cover(new Rect(-140, -200, 280, 360), 60f,
                ("grass", 1f, (x, z, slope) => Road(x, z) || slope > 30f ? 0f
                    : z < 44f ? 1.3f * Bare(x, z) * (0.3f + 0.7f * Fbm(x / 5f + 3f, z / 5f)) + (Mathf.Abs(x - RoadX(z)) < 7f ? 0.8f * Bare(x, z) : 0f)
                    : 0.25f * S(0.62f, 0.5f, Fbm(x / 12f, z / 12f))),
                ("fern_02", 1.2f, (x, z, slope) => z < 40f && !Road(x, z) && slope < 28f ? 0.12f * Bare(x, z) * S(0.45f, 0.65f, Fbm(x / 25f + 11f, z / 25f)) : 0f));
            k.Scatter(new Rect(-125, -195, 250, 238), 420, 32f, (x, z) => Mathf.Abs(x - RoadX(z)) > 6f,
                ("dead_tree_trunk", 0.9f, 1.3f, true, 0.05f), ("dead_tree_trunk_02", 0.8f, 1.1f, true, 0.2f), ("tree_stump_02", 0.8f, 1.2f, true, 0.12f),
                ("pine_roots", 0.9f, 1.3f, false, 0.02f), ("root_cluster_01", 0.6f, 0.9f, true, 0.15f), ("bark_debris_01", 1f, 1.5f, false, 0.02f),
                ("dry_branches_medium_01", 0.9f, 1.4f, false, 0.02f), ("boulder_01", 0.7f, 1.5f, true, 0.25f),
                ("namaqualand_boulder_02", 0.6f, 1.2f, true, 0.2f), ("fir_sapling", 0.8f, 1.4f, false, 0.02f));
            var line = new System.Collections.Generic.List<Vector2>();
            for (var z = -185f; z <= 40f; z += 15f) line.Add(new Vector2(RoadX(z) + 6.5f, z));
            line.Add(new Vector2(-16f, 96f));
            k.Wires(26f, line.ToArray());
            k.Weather("Snow", new Color(0.9f, 0.92f, 0.96f, 0.8f), 600f, new Vector2(0.025f, 0.05f), 0.9f, new Vector3(0.4f, 0f, 0.25f));
            k.Front(0f, new Color(1f, 0.62f, 0.38f), 0.35f, 0.5f);
        }

        static void Viewpoints(MapKit k)
        {
            k.Shot("m3_start", k.T(RoadX(-182f), -182f, 1.65f), k.T(RoadX(-150f), -150f, 6f));
            k.Shot("m3_forest", k.T(RoadX(-60f), -60f, 1.7f), k.T(RoadX(-25f), -25f, 4f));
            k.Shot("m3_gun", k.T(Guns[1].x - 6f, Guns[1].z - 12f, 1.7f), k.T(Guns[1].x, Guns[1].z, 1f));
            k.Shot("m3_observatory", k.T(-10f, 70f, 1.7f), k.T(Observatory.x, Observatory.y, 6f));
            k.Shot("m3_vista", k.T(RoadX(42f) + 10f, 42f, 2.5f), k.T(-30f, -170f, 0f));
            k.Shot("m3_aerial", new Vector3(-170f, 110f, -170f), new Vector3(0, 30f, 30f), 50f);
            k.Shot("m3_sun", new Vector3(0, 400, 0), new Vector3(0, 400, 0) + Direction(150f, 8.2f) * 100f, 40f);
        }
    }
}
