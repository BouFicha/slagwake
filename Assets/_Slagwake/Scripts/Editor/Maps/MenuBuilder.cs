using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;
using static Slagwake.Editor.BuildKit;
using static Slagwake.Editor.MapKit;
using static Slagwake.Editor.Structures;

namespace Slagwake.Editor
{
    /// <summary>
    /// The main menu scene: a slow drift high over the Kessel valley at dusk, the works smoking far below, with the
    /// title, the menu, the intro crawl and the ending on top.
    /// </summary>
    internal static class MenuBuilder
    {
        public const string SceneName = "MainMenu";

        static float S(float e0, float e1, float x)
        {
            var t = Mathf.Clamp01((x - e0) / (e1 - e0));
            return t * t * (3 - 2 * t);
        }

        static float RiverX(float z) => 18f * Mathf.Sin(z / 90f);

        static float Height(float x, float z)
        {
            var d = Mathf.Abs(x - RiverX(z));
            // a carved bed keeps the river one stream instead of puddles wherever the noise dips under the water
            return S(25f, 230f, d) * (60f + 120f * Fbm(x / 140f, z / 140f)) + 6f * Fbm(x / 30f, z / 30f) + S(250f, 400f, z) * 80f - 4f
                   - 5f * S(16f, 5f, d);
        }

        public static string Build()
        {
            var k = new MapKit(SceneName, 1950);
            k.MakeTerrain(900f, -20f, 300f, Height, ("snow_02", 6f), ("forest_ground_04", 6f), ("rocky_terrain_02", 10f), ("gravel_stones", 5f));
            k.Paint((x, z, h, slope, w) =>
            {
                if (slope > 40f) { w[2] = 1f; w[0] = S(52f, 40f, slope) * 0.7f; return; }
                if (Mathf.Abs(x - RiverX(z)) < 20f) { w[3] = 1f; w[0] = 0.5f; return; }
                w[0] = 1f;
                w[1] = S(0.55f, 0.7f, Fbm(x / 12f, z / 12f)) * 0.6f;
            });
            k.Water(new Vector3(0, -2.6f, 150f), new Vector2(60f, 900f));
            k.Sky("industrial_sunset_02_puresky", 1.0f, 35.9f - 215f, 0.7f);
            k.Sun(215f, 13f, new Color(1f, 0.62f, 0.38f), 2f);
            k.Ambient(new Color(0.4f, 0.44f, 0.54f), new Color(0.4f, 0.34f, 0.32f), new Color(0.12f, 0.1f, 0.09f));
            k.Fog(new Color(0.6f, 0.56f, 0.58f), 0.003f);
            k.Post(new Grade { exposure = 0.1f, contrast = 14f, saturation = -8f, temperature = 5f, bloom = 0.5f, vignette = 0.38f, grain = 0.25f });
            k.Forest(new Rect(-400, -300, 800, 700), 700, 6f, (x, z) => Mathf.Abs(x - RiverX(z)) > 26f && k.Height(x, z) < 150f);

            // the works on the valley floor
            var works = new Vector3(RiverX(260f) + 40f, 0, 260f);
            works.y = k.Height(works.x, works.z);
            var hall = new BuildingSpec { size = new Vector3(30, 14, 70), wall = Corrugated, plinth = Brick, plinthHeight = 4f, roof = CorrugatedGrey,
                roofKind = RoofKind.Sawtooth, roofRise = 3f, litWindows = 0.6f, sill = 6f, windowH = 3f, windowSpacing = 6f };
            k.Building("WorksHall", works, 10f, hall);
            var c = k.Build(works + new Vector3(30f, 0, 10f));
            foreach (var (dx, dz, h) in new[] { (0f, 0f, 55f), (12f, 6f, 48f), (24f, -4f, 52f) })
                c.Add(Geo.Cylinder(2.6f, 1.8f, h, 2.5f, 24), Brick, new Vector3(dx, 0, dz), Quaternion.identity);
            c.Add(Geo.Cylinder(7f, 5f, 26f, 2.5f, 32), Rust, new Vector3(-18f, 0, 30f), Quaternion.identity);
            k.Finish(c, "WorksStacks");
            foreach (var (dx, dz, h) in new[] { (0f, 0f, 55f), (12f, 6f, 48f), (24f, -4f, 52f) })
                k.Smoke(works + new Vector3(30f + dx, h, 10f + dz), new Color(0.32f, 0.3f, 0.3f, 0.8f), 3f, new Vector2(5f, 26f), 3f, 22f, new Vector3(3f, 1.5f, 1f), 8f);
            PointLight("WorksGlow", k.Lights, works + new Vector3(12f, 6f, 40f), new Color(1f, 0.5f, 0.18f), 400f, 80f);

            // camera, UI and sound
            var camGo = new GameObject("MenuCamera");
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 42f;
            cam.farClipPlane = 3000f;
            var data = camGo.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camGo.AddComponent<AudioListener>();
            var drift = camGo.AddComponent<MenuCamera>();
            drift.a = k.T(-70f, -40f, 55f);
            drift.b = k.T(-40f, 10f, 50f);
            drift.lookAt = works + new Vector3(10f, 25f, 0f);
            camGo.transform.position = drift.a;
            camGo.transform.LookAt(drift.lookAt);

            var ui = Child("Menu", k.Mission);
            var doc = ui.AddComponent<UIDocument>();
            doc.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>($"{Root}/UI/HudPanel.asset");
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>($"{Root}/UI/Menu.uxml");
            var clicks = ui.AddComponent<AudioSource>();
            clicks.playOnAwake = false;
            var menu = ui.AddComponent<MainMenu>();
            Set(menu, "ui", clicks);
            Set(menu, "clickClip", k.Audio.UseClick);
            menu.credits = CreditsText();
            k.Ambience(k.Audio.MenuMusic, 0.55f);
            k.Ambience(k.Audio.WindLoop, 0.18f);

            k.Shot("menu_view", drift.a, drift.lookAt, 42f);
            return k.Save(mission: false);
        }

        /// <summary>CREDITS.md as plain text for the credits screen.</summary>
        static string CreditsText()
        {
            var md = File.Exists("CREDITS.md") ? File.ReadAllText("CREDITS.md") : "";
            var lines = md.Split('\n').Select(l => l.TrimEnd())
                .Where(l => !l.StartsWith("This file is generated"))
                .Select(l => Regex.Replace(l, @"\[([^\]]+)\]\([^)]+\)", "$1").Replace("`", "").Replace("**", ""))
                .Select(l => l.StartsWith("## ") ? "\n" + l.Substring(3).ToUpperInvariant() : l.StartsWith("# ") ? "" : l.Replace("- ", "    "));
            return "SLAGWAKE\nA game set in an invented country. Every place and person in it is made up.\n\nBuilt with Unity.\n" + string.Join("\n", lines).Trim();
        }
    }
}
