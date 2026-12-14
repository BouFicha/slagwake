using UnityEngine;
using static Slagwake.Editor.BuildKit;
using static Slagwake.Editor.MapKit;
using static Slagwake.Editor.Structures;

namespace Slagwake.Editor
{
    /// <summary>
    /// Mission 1, Kessel Steelworks, night. The player comes up from the river, through a torn fence, across a yard
    /// lit by sodium lamps and searchlights, to the shipping office (the manifest), then the blast furnace's gas
    /// main (the charge), and out north through the glowing slag yard. +Z is north.
    /// </summary>
    internal static class SteelworksBuilder
    {
        public const string SceneName = "M1_Steelworks";
        static readonly Color Sodium = new Color(1f, 0.58f, 0.26f);
        static readonly Color Molten = new Color(1f, 0.45f, 0.14f);

        static float S(float e0, float e1, float x)
        {
            var t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3 - 2 * t);
        }

        static readonly (float x, float z, float r, float h)[] Heaps =
            { (-66, 66, 15, 6.5f), (-20, 84, 9, 4f), (-76, 92, 11, 5f), (-60, 42, 8, 3f) };

        static float Height(float x, float z)
        {
            float ex = Mathf.Max(Mathf.Abs(x) - 88f, 0f), en = Mathf.Max(z - 104f, 0f), es = Mathf.Max(-z - 180f, 0f);
            var outside = Mathf.Sqrt(ex * ex + en * en + es * es);
            var h = S(30f, 280f, outside) * (25f + 125f * Fbm(x / 170f, z / 170f)) + S(0f, 25f, outside) * 4f * Fbm(x / 18f, z / 18f);
            if (z < -92f) h += -3.8f * S(-92f, -124f, z) + 7.5f * S(-150f, -178f, z) * (Mathf.Abs(x) < 400 ? 1 : 1);
            foreach (var m in Heaps)
            {
                var d = Mathf.Sqrt((x - m.x) * (x - m.x) + (z - m.z) * (z - m.z));
                h += m.h * S(m.r, 0f, d) * (0.85f + 0.3f * Fbm(x / 6f, z / 6f));
            }
            return h;
        }

        static float DistToSegment(float x, float z, float ax, float az, float bx, float bz)
        {
            var p = new Vector2(x, z);
            var a = new Vector2(ax, az);
            var ab = new Vector2(bx, bz) - a;
            var t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return (p - (a + ab * t)).magnitude;
        }

        static bool OnRoad(float x, float z) =>
            DistToSegment(x, z, 2, -92, 2, 52) < 4f || DistToSegment(x, z, -88, -26, 88, -26) < 3.5f || DistToSegment(x, z, 2, -48, 42, -48) < 3f;

        public static string Build()
        {
            var k = new MapKit(SceneName, 1951);
            k.MakeTerrain(800f, -12f, 260f, Height,
                ("gravel_stones", 4f), ("asphalt_02", 6f), ("snow_02", 5f), ("brown_mud_leaves_01", 5f), ("aerial_rocks_02", 7f), ("rocky_terrain_02", 9f));
            k.Paint((x, z, h, slope, w) =>
            {
                var yard = Mathf.Abs(x) < 88f && z > -92f && z < 104f;
                var n = Fbm(x / 14f, z / 14f);
                if (slope > 30f) { w[5] = 1f; w[2] = S(45f, 30f, slope) * 0.6f; return; }
                if (yard)
                {
                    if (OnRoad(x, z)) { w[1] = 1f; w[2] = S(0.62f, 0.75f, n) * 0.4f; return; }
                    var slag = x < -12f && z > 34f;
                    if (slag) { w[4] = 1f; w[0] = S(0.55f, 0.4f, n) * 0.5f; return; }
                    w[0] = 1f;
                    w[2] = S(0.52f, 0.68f, n) * 0.9f;
                    return;
                }
                if (z < -92f && h < -0.8f) { w[3] = 1f; w[2] = S(-1.6f, -0.9f, h) * 0.5f; return; }
                w[2] = 1f;
                w[5] = S(0.6f, 0.75f, n) * 0.4f;
            });
            k.Water(new Vector3(0, -2.5f, -150f), new Vector2(900f, 60f));

            // night: moon low in the south-west, cold ambient, sodium and fire for warmth
            k.Sky("kloppenheim_02_puresky", 0.45f, 35.7f - 225f, 0.12f);
            k.Sun(225f, 42f, new Color(0.6f, 0.68f, 0.88f), 0.8f, 0.85f);
            k.Ambient(new Color(0.09f, 0.11f, 0.16f), new Color(0.07f, 0.08f, 0.1f), new Color(0.03f, 0.03f, 0.035f));
            k.Fog(new Color(0.075f, 0.085f, 0.11f), 0.0085f);
            k.Post(new Grade
            {
                exposure = 0.95f, contrast = 16f, saturation = -10f, temperature = -3f, bloom = 0.7f, vignette = 0.32f, grain = 0.3f,
                lift = new Vector4(0.99f, 1f, 1.03f, 0f),
            });

            Perimeter(k);
            Office(k);
            Mill(k);
            Furnace(k);
            SlagYard(k);
            RailSpur(k);
            YardDressing(k);
            Mission(k);
            Dressing(k);
            Viewpoints(k);
            return k.Save();
        }

        // ---------------------------------------------------------------- fence, towers, lamps

        static void Perimeter(MapKit k)
        {
            k.Fence(new Vector3(-88, 0, -92), new Vector3(88, 0, -92), 56.5f, 61.5f);
            k.Fence(new Vector3(88, 0, -92), new Vector3(88, 0, 104));
            k.Fence(new Vector3(-88, 0, 104), new Vector3(-88, 0, -92));
            k.Fence(new Vector3(88, 0, 104), new Vector3(-88, 0, 104), 130f, 138f);
            k.Prop("large_iron_gate", new Vector3(-51.5f, 0, 105.5f), 70f);

            k.Watchtower(new Vector3(8, 0, -84), 0f);
            k.Searchlight(new Vector3(8, 6.1f, -84), 180f, 13f, 100f, 12f, 0f);
            k.Watchtower(new Vector3(-72, 0, 97), 30f);
            k.Searchlight(new Vector3(-72, 6.1f, 97), 150f, 17f, 80f, 10f, 0.4f);

            foreach (var z in new[] { -80f, -56f, -32f, -6f, 18f, 42f })
                k.Lamp("street_lamp_01", new Vector3(7.2f, 0, z), 270f, Sodium, 38f, 22f);
            foreach (var x in new[] { -72f, -22f, 28f, 66f })
                k.Lamp("street_lamp_01", new Vector3(x, 0, -30.5f), 0f, Sodium, 38f, 22f);
            k.Ambience(k.Audio.WindLoop, 0.22f);
        }

        // ---------------------------------------------------------------- the shipping office

        static void Office(MapKit k)
        {
            var spec = new BuildingSpec
            {
                size = new Vector3(16, 7.4f, 10), floors = 2, wall = BrickOld, trim = Concrete, roof = Concrete, interior = true,
                litWindows = 0.3f, windowSpacing = 3.2f,
            };
            spec.doors.Add((3, 0f, 1.8f, 2.4f));
            spec.doors.Add((1, 2.5f, 1.6f, 2.3f));
            k.Building("ShippingOffice", new Vector3(50, 0, -48), 0f, spec);
            k.PropFit("modular_fire_escape", new Vector3(50, 0, -42.3f), 0f, 0.75f);

            var desk = k.Prop("metal_office_desk", new Vector3(54.5f, 0.12f, -50.5f), 90f);
            k.Prop("metal_office_desk", new Vector3(47f, 0.12f, -51.5f), 0f);
            k.Prop("vintage_radio_transceiver", new Vector3(47.4f, 0.91f, -51.5f), 180f, 1f, false);
            k.Prop("metal_stool_01", new Vector3(53.2f, 0.12f, -50.5f), 30f, 1f, false);
            k.Prop("steel_frame_shelves_01", new Vector3(57.2f, 0.12f, -45.2f), 270f, 0.1f);
            k.Prop("steel_frame_shelves_01", new Vector3(57.2f, 0.12f, -47.6f), 270f, 0.1f);
            k.Prop("metal_tool_chest", new Vector3(44.2f, 0.12f, -45f), 90f);
            k.Prop("cardboard_box_01", new Vector3(56.5f, 0.12f, -52f), 15f, 1f, false);
            k.Prop("cardboard_box_01", new Vector3(56.2f, 0.47f, -52.1f), -20f, 1f, false);
            k.Prop("wall_clock", new Vector3(50f, 2.2f, -52.65f), 0f, 1f, false);
            var lamp = PointLight("OfficeLamp", k.Lights, new Vector3(51, 3.1f, -48), new Color(1f, 0.78f, 0.52f), 14f, 12f, true);
            lamp.gameObject.AddComponent<LightFlicker>().amount = 0.06f;
            k.Prop("caged_hanging_light", new Vector3(51, 3.6f, -48), 0f, 1f, false);
            // the manifest: a bound folder on the desk
            var manifest = Block("AshManifest", k.Props, desk.transform.position + new Vector3(0.1f, 0.8f, 0.2f), new Vector3(0.24f, 0.03f, 0.32f),
                Plain("Manifest", new Color(0.62f, 0.55f, 0.4f), 0.2f), 0.5f, false, 12f);
            manifest.name = "AshManifest";

            k.Lamp("street_lamp_02", new Vector3(41.6f, 3.2f, -46.2f), 90f, Sodium, 22f, 14f);
            k.Lamp("street_lamp_02", new Vector3(41.6f, 3.2f, -49.8f), 90f, Sodium, 22f, 14f);
            foreach (var (p, yaw) in new[] { (new Vector3(39f, 0, -44f), 10f), (new Vector3(38.5f, 0, -52f), 80f), (new Vector3(61f, 0, -55f), 0f) })
            {
                k.Prop("wooden_crate_02", p, yaw);
                k.Prop("Barrel_01", p + new Vector3(0.9f, 0, 0.9f), 0f);
            }
            k.Prop("concrete_road_barrier", new Vector3(30f, 0, -44f), 90f);
            k.Prop("concrete_road_barrier", new Vector3(30f, 0, -52f), 90f);
            k.Prop("metal_trash_can", new Vector3(59.5f, 0, -42.2f), 0f);
        }

        // ---------------------------------------------------------------- the rolling mill

        static void Mill(MapKit k)
        {
            var spec = new BuildingSpec
            {
                size = new Vector3(26, 12, 72), wall = Corrugated, plinth = Brick, plinthHeight = 3.6f, roof = CorrugatedGrey,
                roofKind = RoofKind.Sawtooth, roofRise = 3.2f, sawBay = 9f, interior = true, sill = 6f, windowH = 3.4f,
                windowW = 2.6f, windowSpacing = 6f, litWindows = 0.5f, wallTex = 2f, roofTex = 2f,
            };
            spec.doors.Add((0, 0f, 7f, 7f));
            spec.doors.Add((2, 0f, 7f, 7f));
            spec.doors.Add((1, -18f, 4.5f, 4.5f));
            spec.doors.Add((1, 14f, 4.5f, 4.5f));
            k.Building("RollingMill", new Vector3(-40, 0, -2), 0f, spec);
            k.Searchlight(new Vector3(-36f, 15.6f, -37.4f), 160f, 24f, 80f, 14f, 0.7f);

            // inside: two rolling stands, coils, billets, the crane overhead, hanging lamps
            var c = k.Build(new Vector3(-40, 0, -2));
            foreach (var z in new[] { -14f, 10f })
            {
                c.Box(new Vector3(-4, 2.2f, z), new Vector3(3.2f, 4.4f, 2.4f), MachinePaint, 2f);
                c.Box(new Vector3(4, 2.2f, z), new Vector3(3.2f, 4.4f, 2.4f), MachinePaint, 2f);
                foreach (var y in new[] { 1.6f, 2.6f })
                    c.Pipe(new Vector3(-5.6f, y, z), new Vector3(5.6f, y, z), 0.45f, Rust, 2f);
                c.Box(new Vector3(0, 0.45f, z - 5), new Vector3(1.6f, 0.9f, 8f), Rust, 2f); // roller table
                c.Box(new Vector3(0, 0.45f, z + 5), new Vector3(1.6f, 0.9f, 8f), Rust, 2f);
            }
            for (var i = 0; i < 6; i++) // coils
                c.Add(Geo.Cylinder(0.85f, 0.85f, 1.3f, 1.5f, 20), Rust, new Vector3(8.5f, 0.85f, -28f + i * 2.4f), Quaternion.Euler(0, 0, 90));
            for (var i = 0; i < 4; i++) // billet stacks
                c.Box(new Vector3(-9, 0.35f + i * 0.5f, 26f), new Vector3(3.5f, 0.45f, 6f), DarkSteel, 2f);
            c.Box(new Vector3(-9.5f, 0.6f, -26f), new Vector3(2.2f, 1.2f, 7f), DarkSteel, 2f);
            k.Finish(c, "MillPlant");
            k.Prop("overhead_crane", new Vector3(-40, 11f, -6f), 0f, 2.0f, false);
            k.Prop("overhead_crane", new Vector3(-40, 11f, 18f), 0f, 2.0f, false);
            for (var z = -28f; z <= 28f; z += 14f)
            {
                k.Prop("hanging_industrial_lamp", new Vector3(-40, 11.4f, z - 2), 0f, 1.2f, false);
                PointLight("MillLamp", k.Lights, new Vector3(-40, 9.6f, z - 2), new Color(1f, 0.72f, 0.45f), 55f, 24f);
            }
            k.Smoke(new Vector3(-40, 0.3f, -21f), new Color(0.7f, 0.7f, 0.72f, 0.35f), 4f, new Vector2(1.5f, 6f), 1.2f, 7f, new Vector3(0.1f, 0.4f, 0.1f), 20f);
            foreach (var (id, p, yaw) in new[]
                     {
                         ("tool_cart", new Vector3(-48f, 0.12f, -30f), 20f), ("worn_metal_rack", new Vector3(-52.5f, 0.12f, -20f), 90f),
                         ("worn_metal_rack", new Vector3(-52.5f, 0.12f, -17f), 90f), ("metal_tool_chest", new Vector3(-28.5f, 0.12f, 4f), 270f),
                         ("old_military_crate", new Vector3(-30f, 0.12f, 20f), 10f), ("Barrel_02", new Vector3(-29f, 0.12f, 24f), 0f),
                         ("hand_truck", new Vector3(-50f, 0.12f, 22f), 150f), ("propane_tank", new Vector3(-51.5f, 0.12f, 6f), 0f),
                     })
                k.Prop(id, p, yaw);
            k.Lamp("street_lamp_02", new Vector3(-26.4f, 4f, -16.8f), 270f, Sodium, 22f, 14f);
            k.Ambience(k.Audio.FactoryLoop, 0.35f, new Vector3(-40, 3, 0), 70f);
        }

        // ---------------------------------------------------------------- blast furnace, stoves, gas main

        static void Furnace(MapKit k)
        {
            var f = new Vector3(25, 0, 48);
            var c = k.Build(f);
            c.Add(Geo.Cylinder(8.5f, 8f, 6.5f, 2.5f, 40), Brick, Vector3.zero, Quaternion.identity);
            c.Add(Geo.Cylinder(7.2f, 7.6f, 4f, 2f, 40), Rust, new Vector3(0, 6.5f, 0), Quaternion.identity);
            c.Add(Geo.Cylinder(7.6f, 5.2f, 20f, 2f, 40), Rust, new Vector3(0, 10.5f, 0), Quaternion.identity);
            c.Add(Geo.Cylinder(6.8f, 6.8f, 0.35f, 2f, 40), Plate, new Vector3(0, 30.5f, 0), Quaternion.identity);
            c.Add(Geo.Cylinder(4.6f, 2.4f, 4f, 2f, 32), DarkSteel, new Vector3(0, 30.85f, 0), Quaternion.identity);
            for (var i = 0; i < 8; i++) // bands round the shaft
                c.Add(Geo.Cylinder(7.5f - i * 0.28f, 7.5f - i * 0.28f, 0.25f, 1f, 40), DarkSteel, new Vector3(0, 11f + i * 2.4f, 0), Quaternion.identity, false);
            foreach (var (dx, dz) in new[] { (2.6f, 2.6f), (-2.6f, 2.6f), (2.6f, -2.6f), (-2.6f, -2.6f) })
                c.Pipe(new Vector3(dx, 33f, dz), new Vector3(dx * 0.35f, 42f, dz * 0.35f), 0.6f, Rust, 2f);
            c.Add(Geo.Cylinder(1.4f, 1.4f, 2.2f, 1.5f, 20), Rust, new Vector3(0, 41.5f, 0), Quaternion.identity);
            c.Pipe(new Vector3(0, 43.6f, 0), new Vector3(0, 50f, 0), 0.4f, DarkSteel, 1.5f);
            c.Pipe(new Vector3(0.6f, 42.5f, 0.4f), new Vector3(19f, 21f, 12f), 1.2f, Rust, 2f); // downcomer
            foreach (var (dx, dz) in new[] { (-5.5f, -5.5f), (5.5f, -5.5f), (-5.5f, 5.5f), (5.5f, 5.5f) }) // shaft columns
                c.Pipe(new Vector3(dx * 1.45f, 0, dz * 1.45f), new Vector3(dx * 1.05f, 30.5f, dz * 1.05f), 0.35f, DarkSteel, 2f);
            k.Finish(c, "BlastFurnace");
            // the flare burning off top gas, and smoke
            k.Fire(f + new Vector3(0, 50.2f, 0), 2.2f);
            PointLight("FlareLight", k.Lights, f + new Vector3(0, 52f, 0), Molten, 350f, 90f).gameObject.AddComponent<LightFlicker>();
            k.Smoke(f + new Vector3(0, 51f, 0), new Color(0.26f, 0.22f, 0.2f, 0.8f), 5f, new Vector2(3f, 14f), 3f, 16f, new Vector3(1.6f, 1f, 0.6f), 10f);
            k.Smoke(f + new Vector3(0, 35f, 0), new Color(0.45f, 0.42f, 0.4f, 0.5f), 3f, new Vector2(4f, 12f), 1.5f, 12f, new Vector3(1.2f, 0.6f, 0.4f), 30f);

            // dust catcher on legs
            var d = k.Build(new Vector3(44, 0, 60));
            d.Add(Geo.Cylinder(3.5f, 3.5f, 9f, 2f, 32), Rust, new Vector3(0, 9f, 0), Quaternion.identity);
            d.Add(Geo.Cylinder(0.7f, 3.5f, 3f, 2f, 32), Rust, new Vector3(0, 6f, 0), Quaternion.identity);
            d.Add(Geo.Cylinder(3.5f, 1.2f, 2.2f, 2f, 32), Rust, new Vector3(0, 18f, 0), Quaternion.identity);
            foreach (var (dx, dz) in new[] { (-3f, -3f), (3f, -3f), (-3f, 3f), (3f, 3f) })
                d.Pipe(new Vector3(dx, 0, dz), new Vector3(dx * 0.9f, 10f, dz * 0.9f), 0.3f, DarkSteel, 2f);
            k.Finish(d, "DustCatcher");

            // gas main: from the dust catcher down and south, then east along the hot blast stoves
            var g = k.Build(Vector3.zero);
            var route = new[] { new Vector3(47.5f, 14f, 60f), new Vector3(56f, 14f, 60f), new Vector3(56f, 7f, 60f), new Vector3(56f, 7f, 36f), new Vector3(82f, 7f, 36f) };
            for (var i = 0; i + 1 < route.Length; i++)
            {
                g.Pipe(route[i], route[i + 1], 0.9f, Rust, 2f);
                g.Add(Geo.Cylinder(1.05f, 1.05f, 0.25f, 1f, 24), DarkSteel, route[i + 1] - (route[i + 1] - route[i]).normalized * 0.12f,
                    Quaternion.FromToRotation(Vector3.up, route[i + 1] - route[i]), false); // flanges
            }
            foreach (var p in new[] { new Vector3(56, 0, 52), new Vector3(56, 0, 44), new Vector3(62, 0, 36), new Vector3(70, 0, 36), new Vector3(78, 0, 36) })
            {
                g.Box(p + new Vector3(0, 3.1f, 0), new Vector3(0.4f, 6.2f, 0.4f), DarkSteel, 2f);
                g.Box(p + new Vector3(0, 6.15f, 0), new Vector3(2.4f, 0.3f, 0.5f), DarkSteel, 2f, true, new Vector3(0, p.x > 57 ? 90 : 0, 0));
            }
            // the valve station the charge goes on
            g.Pipe(new Vector3(56f, 6.2f, 46f), new Vector3(56f, 1.0f, 46f), 0.42f, Rust, 1.5f);
            g.Add(Geo.Cylinder(0.75f, 0.75f, 0.9f, 1f, 20), DarkSteel, new Vector3(56f, 0.1f, 46f), Quaternion.identity);
            g.Pipe(new Vector3(56f, 1.0f, 46f), new Vector3(56f, 1.45f, 46f), 0.05f, DarkSteel, 1f, false, 8);
            g.Add(Geo.Cylinder(0.5f, 0.5f, 0.06f, 1f, 24), TexMat("ValvePaint", "metal_plate", new Color(0.55f, 0.12f, 0.08f), 0.5f),
                new Vector3(56f, 1.45f, 46f), Quaternion.identity, false);
            foreach (var x in new[] { 62f, 71f, 80f }) // drops into the stoves
                g.Pipe(new Vector3(x, 7f, 36f), new Vector3(x, 7f, 31.2f), 0.6f, Rust, 2f);
            k.Finish(g, "GasMain");

            // hot blast stoves and their chimney
            var st = k.Build(Vector3.zero);
            foreach (var x in new[] { 62f, 71f, 80f })
            {
                st.Add(Geo.Cylinder(3.6f, 3.6f, 24f, 2.5f, 36), Rust, new Vector3(x, 0, 28f), Quaternion.identity);
                st.Add(Geo.Dome(3.6f, 2.5f, 36, 8), Rust, new Vector3(x, 24f, 28f), Quaternion.identity);
                for (var y = 3f; y < 24f; y += 4.2f)
                    st.Add(Geo.Cylinder(3.68f, 3.68f, 0.2f, 1f, 36), DarkSteel, new Vector3(x, y, 28f), Quaternion.identity, false);
            }
            st.Add(Geo.Cylinder(2.4f, 1.7f, 46f, 2.5f, 28), Brick, new Vector3(71f, 0, 14f), Quaternion.identity);
            k.Finish(st, "Stoves");
            k.Smoke(new Vector3(71f, 46.5f, 14f), new Color(0.3f, 0.28f, 0.27f, 0.7f), 4f, new Vector2(2.5f, 10f), 2.5f, 14f, new Vector3(1.4f, 0.8f, 0.5f), 8f);

            // cast house: an open shed where the iron runs out glowing into the ladle
            var h = k.Build(new Vector3(25, 0, 33));
            for (var x = -10f; x <= 10f; x += 5f)
            foreach (var z in new[] { -6f, 6f })
                h.Box(new Vector3(x, 4.5f, z), new Vector3(0.45f, 9f, 0.45f), DarkSteel, 2f);
            h.Add(Geo.Prism(new Vector3(14.5f, 2.8f, 22.5f), 2f), Corrugated, new Vector3(0, 9f, 0), Quaternion.Euler(0, 90, 0), false);
            h.Box(new Vector3(0, 0.25f, 3f), new Vector3(1.2f, 0.5f, 7f), Brick, 1.5f);
            h.Box(new Vector3(0, 0.52f, 3f), new Vector3(0.45f, 0.06f, 7f), Glow("MoltenIron", Molten, 14f), 1f, false);
            h.Add(Geo.Cylinder(1.5f, 2.0f, 2.6f, 1.5f, 24), Rust, new Vector3(0, 0, -3f), Quaternion.identity);
            h.Add(Geo.Cylinder(1.9f, 1.9f, 0.05f, 1f, 24), Glow("MoltenIron", Molten, 14f), new Vector3(0, 2.45f, -3f), Quaternion.identity, false);
            k.Finish(h, "CastHouse");
            var castLight = PointLight("CastLight", k.Lights, new Vector3(25, 3.5f, 32), Molten, 70f, 40f, true);
            castLight.gameObject.AddComponent<LightFlicker>();
            k.Embers(new Vector3(25, 2.4f, 30), 30f, 1.6f);
            k.Smoke(new Vector3(25, 2.5f, 30), new Color(0.5f, 0.45f, 0.42f, 0.45f), 4f, new Vector2(1.6f, 8f), 2f, 8f, new Vector3(0.3f, 0.8f, 0.2f), 15f);

            // skip incline up the furnace's north side
            var s = k.Build(Vector3.zero);
            Vector3 a = new Vector3(4, 0, 66), b = new Vector3(19, 33, 54);
            foreach (var side in new[] { -1.2f, 1.2f })
            {
                var off = Vector3.Cross((b - a).normalized, Vector3.up).normalized * side;
                s.Pipe(a + off, b + off, 0.2f, DarkSteel, 2f);
                for (var t = 0.15f; t < 0.95f; t += 0.2f)
                {
                    var p = Vector3.Lerp(a, b, t) + off;
                    s.Pipe(new Vector3(p.x, 0, p.z), p, 0.15f, DarkSteel, 2f);
                }
            }
            k.Finish(s, "SkipIncline");

            k.PropFit("flood_lights", new Vector3(42f, 0, 22f), 200f);
            SpotLight("FurnaceFlood", k.Lights, new Vector3(42f, 2.2f, 22f), new Vector3(-28f, -35f, 0), new Color(0.95f, 0.85f, 0.7f), 260f, 70f, 60f);
            foreach (var (id, p, yaw) in new[]
                     {
                         ("propane_tank", new Vector3(50f, 0, 40f), 0f), ("small_lpg_tank", new Vector3(51f, 0, 41.2f), 0f),
                         ("old_military_compressor", new Vector3(48f, 0, 30f), 90f), ("portable_generator", new Vector3(40f, 0, 52f), 30f),
                         ("metal_tool_chest", new Vector3(58.5f, 0, 47.5f), 270f), ("Barrel_02", new Vector3(54f, 0, 49f), 0f),
                         ("Barrel_01", new Vector3(54.8f, 0, 50.1f), 0f), ("wooden_crate_02", new Vector3(36f, 0, 24f), 70f),
                     })
                k.Prop(id, p, yaw);
            k.Ambience(k.Audio.FactoryLoop, 0.7f, new Vector3(25, 4, 40), 150f);
        }

        // ---------------------------------------------------------------- slag yard

        static void SlagYard(MapKit k)
        {
            k.Track(new Vector3(14, 0, 58), new Vector3(-47, 0, 58));
            var glow = Glow("SlagGlow", new Color(1f, 0.33f, 0.07f), 9f);
            foreach (var x in new[] { -16f, -26f, -38f })
            {
                var c = k.Build(new Vector3(x, 0, 58), 90f);
                c.Box(new Vector3(0, 1.0f, 0), new Vector3(2.2f, 0.4f, 4.2f), DarkSteel, 2f);
                c.Add(Geo.Cylinder(1.25f, 1.85f, 2.0f, 1.5f, 24), Rust, new Vector3(0, 1.2f, 0), Quaternion.identity);
                c.Add(Geo.Cylinder(1.8f, 1.8f, 0.05f, 1f, 24), glow, new Vector3(0, 3.05f, 0), Quaternion.identity, false);
                k.Finish(c, "SlagPot");
                PointLight("SlagLight", k.Lights, new Vector3(x, 4f, 58), new Color(1f, 0.4f, 0.12f), 30f, 16f).gameObject.AddComponent<LightFlicker>().amount = 0.15f;
                k.Smoke(new Vector3(x, 3.1f, 58), new Color(0.6f, 0.58f, 0.56f, 0.3f), 2.5f, new Vector2(1.4f, 6f), 1.4f, 6f, new Vector3(0.5f, 0.3f, 0.2f));
            }
            // fresh slag poured down the big heap, still glowing
            foreach (var (p, yaw) in new[] { (new Vector3(-58f, 0, 60f), 40f), (new Vector3(-70f, 0, 80f), 150f) })
            {
                var top = k.T(p.x, p.z);
                var pour = Block("SlagPour", k.Props, top + Vector3.up * 0.05f, new Vector3(3.2f, 0.35f, 10f), glow, 1f, false, yaw,
                    new Vector3(-14f, yaw, 0));
                PointLight("PourLight", pour.transform, Vector3.up * 2f, new Color(1f, 0.38f, 0.1f), 45f, 22f).gameObject.AddComponent<LightFlicker>().amount = 0.2f;
                k.Smoke(top + Vector3.up * 0.4f, new Color(0.55f, 0.52f, 0.5f, 0.35f), 3f, new Vector2(2f, 8f), 1f, 8f, new Vector3(0.6f, 0.4f, 0.2f), 25f);
            }
            for (var i = 0; i < 10; i++)
            {
                var x = k.R(-84f, -20f);
                var z = k.R(36f, 100f);
                if (Mathf.Abs(z - 58f) < 3f || Mathf.Abs(x + 46f + (z - 100f) * 0.4f) < 6f) continue;
                k.Prop(k.Pick("old_tyre", "Barrel_02", "barrel_03", "rusted_wheel_rim_01"), k.T(x, z), k.R(0, 360), 1f, false);
            }
        }

        // ---------------------------------------------------------------- rail spur with the ash cars

        static void RailSpur(MapKit k)
        {
            k.Track(new Vector3(87, 0, -20), new Vector3(-24, 0, -20));
            k.Boxcar(new Vector3(36, 0, -20), 90f);
            k.Boxcar(new Vector3(49.5f, 0, -20), 90f, open: true);
            k.TankCar(new Vector3(62.5f, 0, -20), 90f, TexMat("AshCar", "metal_plate", new Color(0.32f, 0.33f, 0.3f), 0.5f));
            k.TankCar(new Vector3(75.5f, 0, -20), 90f, TexMat("AshCar", "metal_plate", new Color(0.32f, 0.33f, 0.3f), 0.5f));
        }

        // ---------------------------------------------------------------- yard clutter and cover

        static void YardDressing(MapKit k)
        {
            var clusters = new[]
            {
                new Vector3(-20, 0, -70), new Vector3(20, 0, -66), new Vector3(-8, 0, -40), new Vector3(16, 0, -8), new Vector3(-12, 0, 14),
                new Vector3(30, 0, 8), new Vector3(70, 0, -2), new Vector3(70, 0, -60), new Vector3(-70, 0, -60), new Vector3(-12, 0, 40),
            };
            foreach (var p in clusters)
            {
                k.Prop(k.Pick("old_military_crate", "wooden_military_crate", "wooden_crate_02"), p, k.R(0, 360));
                k.Prop(k.Pick("Barrel_01", "Barrel_02", "barrel_03"), p + new Vector3(k.R(1f, 1.6f), 0, k.R(-0.8f, 0.8f)), k.R(0, 360));
                k.Prop(k.Pick("Barrel_01", "Barrel_02"), p + new Vector3(k.R(1.8f, 2.4f), 0, k.R(0.2f, 1f)), k.R(0, 360));
                if (k.Chance(0.6f)) k.Prop(k.Pick("metal_jerrycan", "metal_jerrycan_green", "cement_bag"), p + new Vector3(-0.9f, 0, 0.6f), k.R(0, 360), 1f, false);
                if (k.Chance(0.5f)) k.Prop("concrete_road_barrier_02", p + new Vector3(0, 0, -2.6f), k.R(-10, 10));
            }
            // a brazier where the patrol warms its hands by the fence
            k.Prop("barrel_stove", new Vector3(-14, 0, -82), 0f);
            k.Embers(new Vector3(-14, 0.9f, -82), 8f, 0.2f);
            k.Fire(new Vector3(-14, 0.85f, -82), 0.35f);
            PointLight("Brazier", k.Lights, new Vector3(-14, 1.4f, -82), new Color(1f, 0.52f, 0.2f), 16f, 10f, true).gameObject.AddComponent<LightFlicker>();
            k.Prop("utility_box_01", new Vector3(6.4f, 0, -60f), 270f);
            k.Prop("utility_box_01", new Vector3(-60f, 0, -29.5f), 0f);
            k.Prop("hand_truck", new Vector3(44f, 0, -60f), 40f);
        }

        // ---------------------------------------------------------------- soldiers and objectives

        static void Mission(MapKit k)
        {
            k.SpawnPlayer(k.T(-29.5f, -108f), 0f);
            k.Bounds(new Vector2(-92, -121), new Vector2(92, 112));

            k.Soldier(new Vector3(-6, 0, -80), 270f, false, new Vector3(-6, 0, -80), new Vector3(-56, 0, -78));
            k.Soldier(new Vector3(8, 0, -79), 0f);
            k.Soldier(new Vector3(3, 0, -40), 0f, false, new Vector3(3, 0, -40), new Vector3(3, 0, 6));
            k.Soldier(new Vector3(39.5f, 0, -44f), 270f);
            k.Soldier(k.Ground(new Vector3(47f, 0.2f, -49f)), 90f, false, k.Ground(new Vector3(47f, 0.2f, -49f)), k.Ground(new Vector3(54f, 0.2f, -45f)));
            k.Soldier(new Vector3(36, 0, -62), 90f, false, new Vector3(36, 0, -62), new Vector3(64, 0, -62));
            k.Soldier(new Vector3(-40, 0.12f, -25), 0f, false, new Vector3(-40, 0.12f, -25), new Vector3(-40, 0.12f, 20));
            k.Soldier(new Vector3(-48, 0.12f, 6), 90f);
            k.Soldier(new Vector3(-33, 0.12f, 25), 180f, false, new Vector3(-33, 0.12f, 25), new Vector3(-48, 0.12f, 30));
            k.Soldier(new Vector3(-23, 0, -10), 90f);
            k.Soldier(new Vector3(50, 0, 40), 0f, false, new Vector3(50, 0, 40), new Vector3(64, 0, 46));
            k.Soldier(new Vector3(30, 0, 30), 180f);
            k.Soldier(new Vector3(40, 0, 66), 200f);
            k.Soldier(k.T(-50, 75), 120f, false, k.T(-50, 75), k.T(-32, 92));
            k.Soldier(k.T(-62, 97), 160f);
            k.Soldier(k.T(-26, 48), 300f);
            var reinforcements = k.Squad("Reinforcements",
                k.Soldier(new Vector3(70, 0, 86), 200f), k.Soldier(new Vector3(76, 0, 74), 220f),
                k.Soldier(new Vector3(18, 0, 92), 180f), k.Soldier(k.T(-12, 96), 200f));

            var blastValve = k.Blast(new Vector3(56f, 1f, 46f));
            var blastMain = k.Blast(new Vector3(56f, 7f, 58f));
            var blastCatcher = k.Blast(new Vector3(44f, 12f, 60f));
            var charge = k.Charge(new Vector3(56f, 1f, 46f), 9f, blastValve, blastMain, blastCatcher);

            k.MakeDirector(0, "KESSEL STEELWORKS", "Kessel valley  ·  14 January 1951  ·  02:10",
                new[]
                {
                    Hale("Ward, Hale. Your section is down. You're the only one inside the wire."),
                    Hale("The mission stands. Get into the yard and find the shipping office."),
                },
                new[] { Hale("The manifest says three cars of ash leave Brandt at sundown. Get to that train, Sergeant.", 1f) });

            var fence = k.Objective<ReachObjective>("Get inside the yard through the broken fence", new Vector3(-29.5f, 0, -86f));
            fence.radius = 4.5f;
            fence.onDone = new[] { Ward("I'm through the wire.") };

            var manifestPos = GameObject.Find("AshManifest").transform.position;
            var manifest = k.Use("Find the shipping office and take the ash manifest", manifestPos, "Hold E to take the manifest", 1.6f);
            manifest.onStart = new[] { Hale("The shipping office is east of the main road. Two storeys, brick.") };
            manifest.onDone = new[]
            {
                Ward("Got the manifest. Three cars of ash, booked for Brandt."),
                Hale("Then this furnace doesn't burn another night. Charge on the gas main, by the stoves."),
            };
            manifest.deactivateOnDone = new[] { GameObject.Find("AshManifest") };

            var main = k.Use("Set a charge on the blast furnace's gas main", new Vector3(56f, 1.25f, 46f), "Hold E to set the charge", 3f);
            main.activateOnDone = new[] { charge, reinforcements };
            main.onDone = new[]
            {
                Hale("Charge is set. Get clear before it goes."),
                Veil("Saboteur in the yard. Every man to the furnace. Find him.", 9f),
            };

            var exit = k.Objective<ReachObjective>("Get out through the slag yard", new Vector3(-46f, 0, 108f));
            exit.radius = 5f;
            exit.onStart = new[] { Hale("Out through the slag yard. North gate. Don't stop.", 10f) };
        }

        /// <summary>
        /// Weeds in the yard gravel and thick along the fences, rushes on the river bank, junk around the crate
        /// stacks, a car by the office, power lines along both roads, snow and furnace ash falling through the lamp
        /// light, and the front flashing to the south beyond the river.
        /// </summary>
        static void Dressing(MapKit k)
        {
            float N(float x, float z) => Fbm(x / 14f, z / 14f); // the noise the terrain paint uses
            bool Yard(float x, float z) => Mathf.Abs(x) < 88f && z > -92f && z < 104f;
            bool Slag(float x, float z) => x < -12f && z > 34f;
            bool Fence(float x, float z) => Mathf.Abs(x) > 80f || z > 96f || z < -84f;
            k.Cover(new Rect(-100, -130, 200, 245), 60f,
                ("grass", 1f, (x, z, slope) => Yard(x, z) ? (OnRoad(x, z) || Slag(x, z) ? 0f : (Fence(x, z) ? 1.2f : 0.25f) * S(0.5f, 0.38f, N(x, z)))
                    : z < -92f && z > -122f && k.Height(x, z) > -1.6f ? 1.3f * S(0.55f, 0.4f, Fbm(x / 9f, z / 9f)) : 0f));
            foreach (var p in new[]
                     {
                         new Vector3(-20, 0, -70), new Vector3(20, 0, -66), new Vector3(-8, 0, -40), new Vector3(16, 0, -8), new Vector3(-12, 0, 14),
                         new Vector3(30, 0, 8), new Vector3(70, 0, -2), new Vector3(70, 0, -60), new Vector3(-70, 0, -60), new Vector3(-12, 0, 40),
                     })
                k.Litter(p, 4f, 5, "can_rusted", "oil_tin", "rusted_wheel_rim_02", "wooden_bucket_02", "metal_toolbox", "can_rusted");
            k.PropFit("covered_car", new Vector3(23.5f, 0f, -55f), 90f);
            k.PropFit("industrial_storage_cart", new Vector3(-22f, 0f, -18f), 30f);
            k.PropFit("portable_welding_cart", new Vector3(-20f, 0f, 22f), 250f);
            k.PropFit("industrial_storage_cart", new Vector3(62f, 0f, -36f), 100f);
            k.Wires(28f, new Vector2(10.5f, -88f), new Vector2(10.5f, 50f));
            k.Wires(30f, new Vector2(-84f, -34.5f), new Vector2(84f, -34.5f));
            k.Weather("Snow", new Color(0.62f, 0.66f, 0.74f, 0.8f), 800f, new Vector2(0.02f, 0.045f), 1f, new Vector3(0.5f, 0f, 0.3f));
            k.Weather("Ash", new Color(0.2f, 0.19f, 0.18f, 0.9f), 220f, new Vector2(0.015f, 0.035f), 0.5f, new Vector3(0.8f, 0f, 0.4f));
            k.Front(200f, new Color(1f, 0.55f, 0.3f), 0.55f, 0.55f);
        }

        static void Viewpoints(MapKit k)
        {
            k.Shot("m1_start", k.T(-29.5f, -108f, 1.65f), new Vector3(-18, 5, -40));
            k.Shot("m1_breach", new Vector3(-34, 1.7f, -86), new Vector3(10, 6, -20));
            k.Shot("m1_office", new Vector3(24, 1.7f, -58), new Vector3(50, 4, -47));
            k.Shot("m1_mill", new Vector3(-36, 1.8f, -30), new Vector3(-42, 5, 20));
            k.Shot("m1_furnace", new Vector3(2, 1.7f, 4), new Vector3(30, 20, 48));
            k.Shot("m1_slag", new Vector3(-16, 1.8f, 36), new Vector3(-52, 4, 96));
            k.Shot("m1_aerial", new Vector3(-140, 75, -170), new Vector3(10, 0, 10), 50f);
            k.Shot("m1_moon", new Vector3(0, 400, 0), new Vector3(0, 400, 0) + Direction(225f, 17f) * 100f, 40f);
        }
    }
}
