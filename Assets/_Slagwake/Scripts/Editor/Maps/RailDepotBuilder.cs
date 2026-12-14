using UnityEngine;
using static Slagwake.Editor.BuildKit;
using static Slagwake.Editor.MapKit;
using static Slagwake.Editor.Structures;

namespace Slagwake.Editor
{
    /// <summary>
    /// Mission 2, Brandt Rail Depot, dusk. Five tracks run east-west through a yard between wooded hills. The
    /// player comes in from the west along the sidings, takes the signal tower, throws the points and holds the
    /// yard round the ash train while the cars are uncoupled. +Z is north; the sun sets in the west-south-west.
    /// </summary>
    internal static class RailDepotBuilder
    {
        public const string SceneName = "M2_RailDepot";
        static readonly float[] Lines = { -12f, -7f, -2f, 3f, 8f };
        static readonly Color Sodium = new Color(1f, 0.6f, 0.3f);

        static float S(float e0, float e1, float x)
        {
            var t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3 - 2 * t);
        }

        static float Height(float x, float z)
        {
            // past the yard's ends the line runs on through shallow cuttings, so the hills close in only away from it
            // the cutting widens with depth, so its sides stay near 30 degrees instead of standing as cliffs
            var dx = Mathf.Max(Mathf.Abs(x - 5f) - 168f, 0f);
            var ex = dx * S(14f, 40f + 2f * dx, Mathf.Abs(z));
            var ez = Mathf.Max(Mathf.Abs(z) - 48f, 0f);
            var outside = Mathf.Sqrt(ex * ex + ez * ez);
            return S(0f, 170f, outside) * (14f + 80f * Fbm(x / 150f, z / 150f)) + S(0f, 20f, outside) * 3f * Fbm(x / 15f, z / 15f);
        }

        public static string Build()
        {
            var k = new MapKit(SceneName, 1952);
            k.MakeTerrain(800f, -5f, 240f, Height,
                ("gravel_stones", 4f), ("snow_02", 5f), ("forest_ground_04", 5f), ("rocky_terrain_02", 9f), ("brown_mud_leaves_01", 5f));
            k.Paint((x, z, h, slope, w) =>
            {
                var n = Fbm(x / 13f, z / 13f);
                if (slope > 38f) { w[3] = 1f; w[1] = S(50f, 38f, slope) * 0.7f; return; }
                var yard = Mathf.Abs(z) < 48f && x > -175f && x < 175f;
                if (yard)
                {
                    w[0] = 1f;
                    w[1] = S(0.5f, 0.66f, n) * (Mathf.Abs(z) > 20f ? 1f : 0.35f);
                    w[4] = S(0.62f, 0.72f, Fbm(x / 7f, z / 7f)) * 0.6f;
                    return;
                }
                w[1] = 1f;
                w[2] = S(0.55f, 0.7f, n) * 0.6f;
            });

            // dusk: low sun in the west-south-west, warm haze, long shadows across the tracks
            k.Sky("industrial_sunset_02_puresky", 1.0f, 35.9f - 262f, 0.7f);
            k.Sun(262f, 16f, new Color(1f, 0.62f, 0.38f), 2.1f);
            k.Ambient(new Color(0.4f, 0.44f, 0.54f), new Color(0.4f, 0.34f, 0.32f), new Color(0.12f, 0.1f, 0.09f));
            k.Fog(new Color(0.6f, 0.56f, 0.58f), 0.0038f);
            k.Post(new Grade { exposure = 0.05f, contrast = 14f, saturation = -6f, temperature = 5f, bloom = 0.5f, vignette = 0.28f, grain = 0.22f });

            Yard(k);
            Station(k);
            SignalTower(k);
            Sheds(k);
            Trains(k);
            Hills(k);
            Mission(k);
            Dressing(k);
            Viewpoints(k);
            return k.Save();
        }

        static void Yard(MapKit k)
        {
            foreach (var z in Lines) k.Track(new Vector3(-215, 0, z), new Vector3(180, 0, z));
            k.Track(new Vector3(70, 0, 8), new Vector3(90, 0, 15));
            k.Track(new Vector3(90, 0, 15), new Vector3(150, 0, 15));
            var stop = k.Build(new Vector3(151, 0, 15));
            stop.Box(new Vector3(0, 0.8f, 0), new Vector3(2.4f, 1.0f, 0.8f), Sleeper, 1.5f);
            stop.Box(new Vector3(-0.75f, 1.0f, -0.5f), new Vector3(0.25f, 0.25f, 0.4f), DarkSteel, 1f);
            stop.Box(new Vector3(0.75f, 1.0f, -0.5f), new Vector3(0.25f, 0.25f, 0.4f), DarkSteel, 1f);
            k.Finish(stop, "BufferStop");

            // semaphore signals
            var red = TexMat("SignalRed", "metal_plate", new Color(0.6f, 0.08f, 0.06f), 0.5f);
            foreach (var (x, z) in new[] { (-120f, -16f), (-30f, 12f), (60f, -16f), (120f, 12f) })
            {
                var c = k.Build(new Vector3(x, 0, z));
                c.Pipe(Vector3.zero, new Vector3(0, 7.5f, 0), 0.09f, DarkSteel, 2f);
                c.Box(new Vector3(0.75f, 7f, 0), new Vector3(1.4f, 0.28f, 0.05f), red, 1f, false, new Vector3(0, 0, 40f));
                c.Box(new Vector3(0, 6.6f, -0.08f), new Vector3(0.22f, 0.4f, 0.12f), DarkSteel, 1f, false);
                k.Finish(c, "Signal");
            }
            foreach (var x in new[] { -100f, -50f, 0f, 50f, 100f })
                k.Lamp("street_lamp_01", new Vector3(x, 0, 21f), 180f, Sodium, 30f, 20f);
            k.Ambience(k.Audio.WindLoop, 0.3f);
        }

        static void Station(MapKit k)
        {
            var p = k.Build(new Vector3(-20, 0, -17.3f));
            p.Box(new Vector3(0, 0.5f, 0), new Vector3(50f, 1.0f, 4.4f), Concrete, 2.5f);
            p.Box(new Vector3(0, 1.03f, 2.05f), new Vector3(50f, 0.08f, 0.35f), Plain("PlatformEdge", new Color(0.75f, 0.72f, 0.62f), 0.3f), 1f);
            foreach (var x in new[] { -27.5f, 27.5f }) // ramps at the ends
                p.Box(new Vector3(x, 0.45f, 0), new Vector3(5.6f, 0.2f, 4.4f), Concrete, 2.5f, true, new Vector3(0, 0, x < 0 ? -10f : 10f));
            k.Finish(p, "Platform");
            foreach (var x in new[] { -38f, -24f, -10f, 4f })
                k.Lamp("street_lamp_01", new Vector3(x, 1.0f, -18.6f), 0f, Sodium, 24f, 16f);

            var spec = new BuildingSpec
            {
                size = new Vector3(24, 7.4f, 10), floors = 2, wall = Brick, trim = Concrete, roof = Plate, roofKind = RoofKind.Gable,
                roofRise = 3f, litWindows = 0.45f, windowSpacing = 3f,
            };
            spec.doors.Add((2, 0f, 2.2f, 2.7f));
            spec.doors.Add((2, -7f, 1.6f, 2.5f));
            k.Building("Station", new Vector3(-20, 0, -27.3f), 0f, spec);
            k.Prop("wall_clock", new Vector3(-20, 3.2f, -22.1f), 180f, 2f, false);
            foreach (var (id, pos, yaw) in new[]
                     {
                         ("wooden_crate_02", new Vector3(-36f, 1.0f, -16.5f), 90f), ("hand_truck", new Vector3(-31f, 1.0f, -16.2f), 200f),
                         ("cardboard_box_01", new Vector3(-5f, 1.0f, -16.8f), 20f), ("metal_trash_can", new Vector3(-12f, 1.0f, -18.8f), 0f),
                         ("wooden_military_crate", new Vector3(6f, 1.0f, -16.6f), 85f),
                     })
                k.Prop(id, pos, yaw);
        }

        static void SignalTower(MapKit k)
        {
            var o = new Vector3(25, 0, 17);
            var basement = new BuildingSpec { size = new Vector3(6, 3.6f, 8), wall = Brick, trim = Concrete, roofKind = RoofKind.None, windowSpacing = 3f };
            basement.doors.Add((0, 0f, 1.2f, 2.2f));
            k.Building("SignalBase", o, 0f, basement);
            var cabin = new BuildingSpec
            {
                size = new Vector3(7, 3.2f, 9), wall = TexMat("CabinPaint", "weathered_plank_siding", new Color(0.55f, 0.5f, 0.38f), 0.4f),
                trim = Wood, roof = Corrugated, roofKind = RoofKind.Gable, roofRise = 1.6f, interior = true, windowW = 1.5f, windowH = 1.4f,
                sill = 1.0f, windowSpacing = 1.9f,
            };
            cabin.doors.Add((1, -3.2f, 1.2f, 2.2f));
            k.Building("SignalCabin", o + Vector3.up * 3.6f, 0f, cabin);

            // outside stair up the east face to a landing at the cabin door
            var st = k.Build(Vector3.zero);
            Vector3 a = new Vector3(29.4f, 0f, 6.6f), b = new Vector3(29.4f, 3.62f, 12.8f);
            var len = Vector3.Distance(a, b);
            var tilt = Quaternion.LookRotation(b - a);
            st.Add(WorldBox(new Vector3(1.3f, 0.12f, len), 1.5f), Wood, (a + b) / 2, tilt);
            for (var i = 0; i < 18; i++)
                st.Box(Vector3.Lerp(a, b, (i + 0.5f) / 18f) + Vector3.up * 0.08f, new Vector3(1.3f, 0.06f, 0.28f), Wood, 1f, false);
            st.Box(new Vector3(29.4f, 3.55f, 13.8f), new Vector3(1.6f, 0.14f, 2.2f), Wood, 1.5f);
            foreach (var x in new[] { 28.75f, 30.05f })
                st.Pipe(new Vector3(x, 0, 6.6f) + Vector3.up * 0.9f, new Vector3(x, 3.62f, 12.8f) + Vector3.up * 0.9f, 0.025f, DarkSteel, 1f, false, 6);
            st.Pipe(new Vector3(30.1f, 0, 14.8f), new Vector3(30.1f, 3.5f, 14.8f), 0.08f, Wood, 1f);
            k.Finish(st, "TowerStair");

            // the lever frame along the cabin's north wall
            var lf = k.Build(o + new Vector3(0, 3.72f, 3.6f));
            lf.Box(new Vector3(0, 0.45f, 0), new Vector3(4.6f, 0.9f, 0.5f), DarkSteel, 1.5f);
            var colours = new[] { new Color(0.6f, 0.08f, 0.06f), new Color(0.75f, 0.62f, 0.12f), new Color(0.1f, 0.2f, 0.5f), new Color(0.12f, 0.12f, 0.12f) };
            for (var i = 0; i < 12; i++)
            {
                var col = TexMat($"Lever{i % 4}", "metal_plate", colours[i % 4], 0.5f);
                lf.Box(new Vector3(-2f + i * 0.36f, 1.25f, -0.05f), new Vector3(0.06f, 1.0f, 0.06f), col, 1f, false, new Vector3(i == 6 ? -25f : 12f, 0, 0));
            }
            k.Finish(lf, "LeverFrame");
            PointLight("CabinLamp", k.Lights, o + new Vector3(0, 6.2f, 0), new Color(1f, 0.78f, 0.5f), 10f, 10f, true);
            k.Prop("metal_stool_01", o + new Vector3(1.2f, 3.72f, 1.8f), 20f, 1f, false);
            k.Prop("vintage_radio_transceiver", o + new Vector3(-2.6f, 3.72f, -3.6f), 0f, 1f, false);
        }

        static void Sheds(MapKit k)
        {
            var freight = new BuildingSpec
            {
                size = new Vector3(32, 6, 12), wall = Planks, plinth = Brick, plinthHeight = 1.2f, roof = Corrugated, roofKind = RoofKind.Gable,
                roofRise = 2.6f, windowSides = new[] { false, false, false, false }, wallTex = 2f,
            };
            foreach (var u in new[] { -10f, 0f, 10f }) freight.doors.Add((2, u, 3f, 3.2f));
            k.Building("FreightShed", new Vector3(-75, 0, -30), 0f, freight);
            var dock = k.Build(new Vector3(-75, 0, -22.5f));
            dock.Box(new Vector3(0, 0.55f, 0), new Vector3(32f, 1.1f, 3f), Concrete, 2.5f);
            dock.Box(new Vector3(-17.5f, 0.5f, 0), new Vector3(3.2f, 0.2f, 3f), Concrete, 2.5f, true, new Vector3(0, 0, -18f));
            k.Finish(dock, "Dock");

            var engine = new BuildingSpec
            {
                size = new Vector3(44, 8.5f, 14), wall = BrickOld, trim = Concrete, roof = CorrugatedGrey, roofKind = RoofKind.Gable, roofRise = 3.5f,
                interior = true, sill = 3.2f, windowH = 2.6f, windowW = 1.8f, windowSpacing = 4.4f, litWindows = 0.4f,
            };
            engine.doors.Add((3, 0f, 4.8f, 6.2f));
            engine.doors.Add((0, 12f, 2f, 2.6f));
            k.Building("EngineShed", new Vector3(55, 0, 34), 0f, engine);
            k.Track(new Vector3(8, 0, 34), new Vector3(74, 0, 34));
            k.Locomotive(new Vector3(62, 0.12f, 34), 270f);
            PointLight("ShedLamp", k.Lights, new Vector3(50, 6.5f, 34), new Color(1f, 0.75f, 0.5f), 40f, 20f);
            PointLight("ShedLamp", k.Lights, new Vector3(68, 6.5f, 34), new Color(1f, 0.75f, 0.5f), 40f, 20f);

            // water tower
            var wt = k.Build(new Vector3(-5, 0, 27));
            foreach (var (x, z) in new[] { (-2.4f, -2.4f), (2.4f, -2.4f), (-2.4f, 2.4f), (2.4f, 2.4f) })
                wt.Pipe(new Vector3(x * 1.2f, 0, z * 1.2f), new Vector3(x, 9f, z), 0.22f, DarkSteel, 2f);
            wt.Add(Geo.Cylinder(3.4f, 3.4f, 4.5f, 2f, 32), Wood, new Vector3(0, 9f, 0), Quaternion.identity);
            for (var y = 9.4f; y < 13.4f; y += 1f) wt.Add(Geo.Cylinder(3.45f, 3.45f, 0.08f, 1f, 32), DarkSteel, new Vector3(0, y, 0), Quaternion.identity, false);
            wt.Add(Geo.Cylinder(3.7f, 0.25f, 1.6f, 2f, 32), Corrugated, new Vector3(0, 13.5f, 0), Quaternion.identity, false);
            wt.Pipe(new Vector3(0, 9.5f, -3.3f), new Vector3(0, 7f, -7.4f), 0.2f, DarkSteel, 1f, false, 10);
            k.Finish(wt, "WaterTower");

            foreach (var p in new[] { new Vector3(-48, 0, 16), new Vector3(-10, 0, 16), new Vector3(20, 0, -20), new Vector3(85, 0, -20), new Vector3(110, 0, 24), new Vector3(-100, 0, 16) })
            {
                k.Prop(k.Pick("old_military_crate", "wooden_military_crate", "wooden_crate_02"), p, k.R(0, 360));
                k.Prop(k.Pick("Barrel_01", "barrel_03"), p + new Vector3(1.3f, 0, 0.5f), 0f);
                k.Prop("concrete_road_barrier", p + new Vector3(0, 0, 2.2f), k.R(-15, 15));
                if (k.Chance(0.5f)) k.Prop("wooden_barrels_01", p + new Vector3(-3.5f, 0, 0), k.R(0, 360), 0.8f);
            }
            foreach (var p in new[] { new Vector3(40, 0, 22), new Vector3(70, 0, 22) })
                k.Sandbags(p, 2.6f, 120f, 240f);
        }

        static void Trains(MapKit k)
        {
            var ash = TexMat("AshCar", "metal_plate", new Color(0.32f, 0.33f, 0.3f), 0.5f);
            k.Locomotive(new Vector3(103, 0, -2), 90f);
            foreach (var x in new[] { 86f, 74f, 62f }) k.TankCar(new Vector3(x, 0, -2), 90f, ash);
            k.Boxcar(new Vector3(48.5f, 0, -2), 90f);
            k.Boxcar(new Vector3(35.5f, 0, -2), 90f, open: true);
            foreach (var (x, z) in new[] { (-118f, -7f), (-104.5f, -7f), (-91f, -7f), (-58f, 3f), (-44.5f, 3f), (-20f, 8f), (-6.5f, 8f), (95f, 8f), (130f, -12f) })
                k.Boxcar(new Vector3(x, 0, z), 90f, k.Chance(0.5f) ? BoxcarPaint : TexMat("BoxcarGrey", "weathered_plank_siding", new Color(0.45f, 0.43f, 0.4f), 0.5f), k.Chance(0.3f));
            k.TankCar(new Vector3(118, 0, 3), 90f);
            k.TankCar(new Vector3(-75, 0, -12), 90f);
        }

        static void Hills(MapKit k)
        {
            var n = k.Forest(new Rect(-260, -200, 520, 400), 650, 5f, (x, z) => Mathf.Abs(z) > 54f && k.Height(x, z) > 2f && k.Height(x, z) < 90f);
            k.Forest(new Rect(-260, -40, 70, 80), 40, 5f, (x, z) => Mathf.Abs(z) > 22f && x < -185f);
            for (var i = 0; i < 24; i++)
            {
                var x = k.R(-200, 200);
                var z = k.Chance(0.5f) ? k.R(52, 110) : k.R(-110, -52);
                k.PropFit(k.Pick("rock_face_01", "rock_face_02", "rock_moss_set_02"), k.T(x, z, -0.4f), k.R(0, 360), k.R(0.8f, 1.6f));
            }
            Debug.Log($"Rail depot: {n} pines");
        }

        static void Mission(MapKit k)
        {
            k.SpawnPlayer(k.T(-158f, -27f), 70f);
            k.Bounds(new Vector2(-172, -50), new Vector2(165, 50));

            k.Soldier(new Vector3(-70, 0, -21), 90f, false, new Vector3(-70, 0, -21), new Vector3(-90, 0, -16));
            k.Soldier(new Vector3(-58, 0, -40), 0f);
            k.Soldier(new Vector3(-25, 1.0f, -16.5f), 90f, false, new Vector3(-25, 1.0f, -16.5f), new Vector3(0, 1.0f, -16.5f));
            k.Soldier(new Vector3(-8, 1.0f, -18.5f), 270f);
            k.Soldier(new Vector3(-30, 0, -36), 0f);
            var t1 = k.Soldier(new Vector3(24f, 3.7f, 18f), 180f);
            var t2 = k.Soldier(new Vector3(26f, 3.7f, 15.5f), 200f);
            var t3 = k.Soldier(new Vector3(29f, 0, 10f), 220f);
            var t4 = k.Soldier(new Vector3(20f, 0, 11f), 200f, false, new Vector3(20f, 0, 11f), new Vector3(10f, 0, 14f));
            k.Soldier(new Vector3(40, 0, -5), 90f, false, new Vector3(40, 0, -5), new Vector3(80, 0, -5));
            k.Soldier(new Vector3(70, 0, 5.5f), 270f);
            k.Soldier(new Vector3(92, 0, -9), 0f, false, new Vector3(92, 0, -9), new Vector3(110, 0, -9));
            k.Soldier(new Vector3(36, 0.12f, 34), 90f);
            k.Soldier(new Vector3(48, 0, 24), 180f);

            var waves = k.Waves("YardReinforcements",
                new[] { new Vector3(160, 0, 10), new Vector3(160, 0, -6), new Vector3(85, 0, 44), new Vector3(30, 0, -44), new Vector3(120, 0, 40), new Vector3(-10, 0, 40) },
                3, 4, 4, 5);

            k.MakeDirector(1, "BRANDT RAIL DEPOT", "Brandt  ·  14 January 1951  ·  16:40",
                new[]
                {
                    Hale("Brandt depot. The ash train is loading on the main line."),
                    Hale("Come in along the sidings and keep the wagons between you and the platform."),
                },
                new[]
                {
                    Hale("Veil's gone up to the old observatory on Hollow Ridge. He has guns up there, and the guns have ash.", 1f),
                    Hale("It ends there."),
                });

            var reach = k.Objective<ReachObjective>("Reach the depot through the sidings", new Vector3(-55, 0, -14));
            reach.radius = 7f;

            var clear = k.Objective<ClearObjective>("Clear the signal tower", new Vector3(25, 3.7f, 17));
            clear.soldiers = new[] { t1, t2, t3, t4 };
            clear.onStart = new[] { Hale("The signal tower runs the points. Take it.") };

            var points = k.Use("Throw the points so the ash cars go onto the dead-end spur", new Vector3(25f, 4.7f, 20.3f), "Hold E to throw the points", 2.5f);
            points.onDone = new[]
            {
                Ward("Points are over. Those cars are going nowhere."),
                Hale("Hold the yard. The engineers are coming in to uncouple them."),
            };

            var hold = k.Objective<HoldObjective>("Hold the yard until the cars are uncoupled", new Vector3(62, 0, 2));
            hold.seconds = 80f;
            hold.radius = 38f;
            hold.reinforcements = waves;
            hold.onStart = new[] { Veil("Kill the man in the yard. The train leaves on time.", 2f) };
            hold.onDone = new[] { Hale("Cars are uncoupled. That ash isn't going anywhere.") };
        }

        /// <summary>
        /// Weeds in the gravel off the tracks, dry grass and scrub on the bare patches of the snowy hills, junk by the
        /// sheds, a car by the station, the telegraph line along the yard, light snow at dusk and the front to the east.
        /// </summary>
        static void Dressing(MapKit k)
        {
            float N(float x, float z) => Fbm(x / 13f, z / 13f); // the noise the terrain paint uses
            k.Cover(new Rect(-230, -110, 420, 220), 60f,
                ("grass", 1f, (x, z, slope) => Mathf.Abs(z) > 15f && Mathf.Abs(z) < 47f ? 0.7f * S(0.5f, 0.4f, N(x, z))
                    : Mathf.Abs(z) >= 47f && slope < 34f ? 1.2f * S(0.55f, 0.7f, N(x, z)) : 0f));
            k.Scatter(new Rect(-220, -105, 400, 210), 160, 30f, (x, z) => Mathf.Abs(z) > 50f,
                ("tree_stump_02", 0.8f, 1.2f, true, 0.12f), ("dead_tree_trunk", 0.9f, 1.3f, true, 0.05f), ("dry_branches_medium_01", 0.9f, 1.4f, false, 0.02f),
                ("boulder_01", 0.7f, 1.4f, true, 0.25f), ("namaqualand_boulder_02", 0.6f, 1.1f, true, 0.2f), ("bark_debris_01", 1f, 1.5f, false, 0.02f));
            foreach (var p in new[] { new Vector3(-60, 0, -40), new Vector3(-92, 0, -20), new Vector3(-58, 0, -20), new Vector3(36, 0, 24), new Vector3(76, 0, 24), new Vector3(-36, 0, -36), new Vector3(0, 0, -36) })
                k.Litter(p, 3.5f, 5, "wooden_bucket_02", "metal_toolbox", "oil_tin", "can_rusted", "rusted_wheel_rim_02", "wicker_basket_01", "wooden_bucket_01");
            k.PropFit("covered_car", k.T(-14f, -38.5f), 92f);
            k.PropFit("industrial_storage_cart", k.T(40f, 23.5f), 8f);
            k.PropFit("portable_welding_cart", k.T(70f, 24f), 200f);
            k.Wires(32f, new Vector2(-215f, 18.5f), new Vector2(175f, 18.5f));
            k.Weather("Snow", new Color(0.92f, 0.86f, 0.84f, 0.75f), 450f, new Vector2(0.025f, 0.05f), 0.9f, new Vector3(-0.5f, 0f, 0.2f));
            k.Front(80f, new Color(1f, 0.6f, 0.35f), 0.3f, 0.45f);
        }

        static void Viewpoints(MapKit k)
        {
            k.Shot("m2_start", k.T(-158f, -27f, 1.65f), new Vector3(-60, 4, -8));
            k.Shot("m2_platform", new Vector3(-48, 2.7f, -17), new Vector3(0, 3, -12));
            k.Shot("m2_tower", new Vector3(6, 1.7f, -2), new Vector3(25, 5, 17));
            k.Shot("m2_train", new Vector3(28, 1.7f, -15), new Vector3(95, 3, -2));
            k.Shot("m2_aerial", new Vector3(-150, 70, -150), new Vector3(20, 0, 0), 50f);
            k.Shot("m2_sun", new Vector3(0, 400, 0), new Vector3(0, 400, 0) + Direction(262f, 2.3f) * 100f, 40f);
        }
    }
}
