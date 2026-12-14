using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using static Slagwake.Editor.BuildKit;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace Slagwake.Editor
{
    /// <summary>
    /// What every mission map is made of: a fresh scene, terrain painted by rules, an HDRI sky with a matching sun
    /// or moon, fog and grading, props and lamps, soldiers, the player, HUD and mission director, a baked NavMesh
    /// and check shots. The three map builders only say where things go.
    /// </summary>
    internal sealed class MapKit
    {
        public const string SceneDir = Root + "/Scenes";

        public readonly string Name;
        public readonly string Dir;
        public readonly AudioLibrary Audio = AudioLibrary.Load();
        public readonly Transform Top, World, Props, Lights, Actors, Mission, Shots;
        public Terrain Terrain;
        public PlayerController Player;
        public HudController Hud;
        public MissionDirector Director;

        readonly Random rng;
        readonly List<Objective> objectives = new List<Objective>();
        int pieces;

        public MapKit(string name, int seed)
        {
            Name = name;
            Dir = $"{Generated}/Maps/{name}";
            rng = new Random(seed);
            AssetDatabase.DeleteAsset(Dir);
            Folder(Dir + "/Meshes");
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Top = new GameObject(name).transform;
            World = Child("World", Top).transform;
            Props = Child("Props", Top).transform;
            Lights = Child("Lights", Top).transform;
            Actors = Child("Actors", Top).transform;
            Mission = Child("Mission", Top).transform;
            Shots = Child("Shots", Top).transform;
            Shots.gameObject.tag = "EditorOnly";
        }

        public float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        public bool Chance(float p) => rng.NextDouble() < p;
        public T Pick<T>(params T[] items) => items[rng.Next(items.Length)];
        public string MeshDir => Dir + "/Meshes";
        public string NextName(string stem) => $"{stem}_{pieces++}";

        // ---------------------------------------------------------------- terrain

        /// <summary>Square terrain centred on the origin; height(x, z) in metres.</summary>
        public Terrain MakeTerrain(float size, float minY, float maxY, Func<float, float, float> height, params (string tex, float tile)[] layers)
        {
            const int res = 513;
            var data = new TerrainData { heightmapResolution = res };
            data.size = new Vector3(size, maxY - minY, size);
            var h = new float[res, res];
            for (var zi = 0; zi < res; zi++)
            for (var xi = 0; xi < res; xi++)
                h[zi, xi] = Mathf.InverseLerp(minY, maxY, height(-size / 2 + xi * size / (res - 1), -size / 2 + zi * size / (res - 1)));
            data.SetHeights(0, 0, h);
            data.alphamapResolution = 512;
            data.baseMapResolution = 1024;
            data.terrainLayers = layers.Select(l => Layer(l.tex, l.tile)).ToArray();
            AssetDatabase.CreateAsset(data, $"{Dir}/Terrain.asset");

            var go = Terrain.CreateTerrainGameObject(data);
            go.name = "Terrain";
            go.transform.SetParent(World, false);
            go.transform.position = new Vector3(-size / 2, minY, -size / 2);
            Terrain = go.GetComponent<Terrain>();
            var mat = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit")) { name = "TerrainLit" };
            mat.EnableKeyword("_NORMALMAP");
            mat.EnableKeyword("_MASKMAP");
            Terrain.materialTemplate = Asset(mat, $"{Dir}/TerrainLit.mat");
            Terrain.drawInstanced = true;
            Terrain.heightmapPixelError = 3f;
            Terrain.basemapDistance = 220f;
            Terrain.treeDistance = 0f;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic);
            return Terrain;
        }

        static TerrainLayer Layer(string texId, float tile) => Asset(new TerrainLayer
        {
            diffuseTexture = PhTex($"Textures/{texId}", "_diff_"),
            normalMapTexture = PhTex($"Textures/{texId}", "_nor_gl_"),
            maskMapTexture = PhTex($"Textures/{texId}", "_ms_"),
            tileSize = new Vector2(tile, tile),
            normalScale = 0.6f, // full strength turns every pebble into a hot spot under a low sun
            diffuseRemapMax = texId switch
            {
                // both rock sets are olive-brown; pull them to the grey of alpine stone
                "rocky_terrain_02" => new Vector4(1f, 1f, 2.4f, 1f),
                "aerial_rocks_02" => new Vector4(0.85f, 1f, 1.7f, 1f),
                _ => Vector4.one,
            },
        }, $"{Generated}/TerrainLayers/{texId}.terrainlayer");

        /// <summary>Paint the splat map: fill(x, z, height, slopeDegrees, weights) sets one weight per layer.</summary>
        public void Paint(Action<float, float, float, float, float[]> fill)
        {
            var data = Terrain.terrainData;
            var res = data.alphamapResolution;
            var n = data.terrainLayers.Length;
            var maps = new float[res, res, n];
            var w = new float[n];
            var origin = Terrain.transform.position;
            for (var zi = 0; zi < res; zi++)
            for (var xi = 0; xi < res; xi++)
            {
                float nx = (xi + 0.5f) / res, nz = (zi + 0.5f) / res;
                Array.Clear(w, 0, n);
                fill(origin.x + nx * data.size.x, origin.z + nz * data.size.z, origin.y + data.GetInterpolatedHeight(nx, nz),
                    data.GetSteepness(nx, nz), w);
                var sum = w.Sum();
                for (var k = 0; k < n; k++) maps[zi, xi, k] = sum > 0 ? w[k] / sum : (k == 0 ? 1 : 0);
            }
            data.SetAlphamaps(0, 0, maps);
        }

        public float Height(float x, float z) => Terrain ? Terrain.SampleHeight(new Vector3(x, 0, z)) + Terrain.transform.position.y : 0f;

        /// <summary>A point on the terrain (up metres above it).</summary>
        public Vector3 T(float x, float z, float up = 0f) => new Vector3(x, Height(x, z) + up, z);

        /// <summary>The first surface below p + 2 m (floors, decks, terrain).</summary>
        public Vector3 Ground(Vector3 p)
        {
            Physics.SyncTransforms();
            return Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var hit, 60f, ~0, QueryTriggerInteraction.Ignore)
                ? hit.point
                : T(p.x, p.z);
        }

        /// <summary>Smooth 2D value noise in [0, 1].</summary>
        public static float Noise(float x, float z) => Mathf.PerlinNoise(x + 1000.3f, z + 2000.7f);

        public static float Fbm(float x, float z, int octaves = 4)
        {
            float sum = 0, amp = 0.5f, f = 1;
            for (var i = 0; i < octaves; i++, amp *= 0.5f, f *= 2.03f) sum += amp * Noise(x * f, z * f);
            return sum;
        }

        // ---------------------------------------------------------------- sky, light and grading

        /// <summary>The HDRI as skybox and reflections. rotation turns the sky so its sun or moon sits where we light from.</summary>
        public Cubemap Sky(string hdri, float exposure, float rotation, float reflections)
        {
            var file = Directory.GetFiles($"{PH}/HDRI", hdri + "*.hdr").First().Replace('\\', '/');
            var cube = AssetDatabase.LoadAssetAtPath<Cubemap>(file);
            var mat = new Material(Shader.Find("Skybox/Cubemap")) { name = "Sky" };
            mat.SetTexture("_Tex", cube);
            mat.SetFloat("_Exposure", exposure);
            mat.SetFloat("_Rotation", rotation);
            mat.SetColor("_Tint", new Color(0.5f, 0.5f, 0.5f));
            RenderSettings.skybox = Asset(mat, $"{Dir}/Sky.mat");
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = SkyReflection.Make(file, rotation, $"{Dir}/Reflection.hdr");
            RenderSettings.reflectionIntensity = reflections;
            return cube;
        }

        /// <summary>Directional light from azimuth (degrees clockwise from north, +Z) and elevation.</summary>
        public Light Sun(float azimuth, float elevation, Color color, float intensity, float shadowStrength = 1f)
        {
            var l = Child("Sun", Lights).AddComponent<Light>();
            l.type = LightType.Directional;
            l.color = color;
            l.intensity = intensity;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = shadowStrength;
            l.transform.rotation = Quaternion.LookRotation(-Direction(azimuth, elevation));
            RenderSettings.sun = l;
            return l;
        }

        public static Vector3 Direction(float azimuth, float elevation)
        {
            float a = azimuth * Mathf.Deg2Rad, e = elevation * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Cos(a) * Mathf.Cos(e));
        }

        public void Ambient(Color sky, Color equator, Color ground)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = sky;
            RenderSettings.ambientEquatorColor = equator;
            RenderSettings.ambientGroundColor = ground;
        }

        public void Fog(Color color, float density)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = color;
            RenderSettings.fogDensity = density;
        }

        public sealed class Grade
        {
            public float exposure, contrast = 10f, saturation = -10f, temperature, tint, bloom = 0.35f, vignette = 0.28f,
                grain = 0.25f;
            public Color filter = Color.white;
            public Vector4 lift = new Vector4(1, 1, 1, 0), gamma = new Vector4(1, 1, 1, 0), gain = new Vector4(1, 1, 1, 0);
        }

        public Volume Post(Grade g)
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.Add<Tonemapping>().mode.Override(TonemappingMode.ACES);
            var ca = profile.Add<ColorAdjustments>();
            ca.postExposure.Override(g.exposure);
            ca.contrast.Override(g.contrast);
            ca.saturation.Override(g.saturation);
            ca.colorFilter.Override(g.filter);
            var wb = profile.Add<WhiteBalance>();
            wb.temperature.Override(g.temperature);
            wb.tint.Override(g.tint);
            var lgg = profile.Add<LiftGammaGain>();
            lgg.lift.Override(g.lift);
            lgg.gamma.Override(g.gamma);
            lgg.gain.Override(g.gain);
            var bloom = profile.Add<Bloom>();
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(g.bloom);
            bloom.scatter.Override(0.7f);
            var v = profile.Add<Vignette>();
            v.intensity.Override(g.vignette);
            v.smoothness.Override(0.45f);
            var grain = profile.Add<FilmGrain>();
            grain.type.Override(FilmGrainLookup.Medium3);
            grain.intensity.Override(g.grain);
            grain.response.Override(0.85f);
            var path = $"{Dir}/Post.asset";
            AssetDatabase.CreateAsset(profile, path);
            foreach (var c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
            var vol = Child("PostFx", World).AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 1f;
            vol.sharedProfile = profile;
            return vol;
        }

        // ---------------------------------------------------------------- props and structures

        public GameObject Prop(string id, Vector3 pos, float yaw = 0f, float scale = 1f, bool collider = true, Transform parent = null) =>
            Place(Model(id), parent ? parent : Props, pos, yaw, scale, collider);

        /// <summary>Place a model whose pivot is odd: its bounds' bottom centre lands on pos.</summary>
        public GameObject PropFit(string id, Vector3 pos, float yaw = 0f, float scale = 1f, bool collider = true)
        {
            var go = Place(Model(id), Props, pos, yaw, scale, false);
            var b = BoundsOf(go);
            go.transform.position += pos - new Vector3(b.center.x, b.min.y, b.center.z);
            if (collider) FitBox(go);
            return go;
        }

        public GameObject Tree(Vector3 pos, float scale)
        {
            var go = Place(BakedModel($"Trees/{Pick("pine_a", "pine_b", "pine_c")}.glb"), Props, pos, R(0, 360), scale, collider: false);
            var trunk = go.AddComponent<CapsuleCollider>();
            trunk.radius = 0.28f / scale;
            trunk.height = 7f / scale;
            trunk.center = new Vector3(0, 3.5f / scale, 0);
            return go;
        }

        public Combiner Build(Vector3 origin, float yaw = 0f) => new Combiner(origin, yaw);

        public GameObject Finish(Combiner c, string name, Transform parent = null) => c.Build(NextName(name), parent ? parent : World, MeshDir);

        /// <summary>The centre of a model's topmost geometry (a lamp's head), in world space.</summary>
        public static Vector3 TopCenter(GameObject go, float band = 0.5f)
        {
            var pts = new List<Vector3>();
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>())
                if (mf.sharedMesh) pts.AddRange(mf.sharedMesh.vertices.Select(v => mf.transform.TransformPoint(v)));
            if (pts.Count == 0) return go.transform.position;
            var top = pts.Max(p => p.y);
            var head = pts.Where(p => p.y > top - band).ToList();
            return new Vector3(head.Average(p => p.x), top, head.Average(p => p.z));
        }

        Material bulbMat;

        /// <summary>A lamp model with a point light under its head and a glowing bulb for bloom.</summary>
        public Light Lamp(string model, Vector3 pos, float yaw, Color color, float intensity, float range, bool shadows = false,
            float drop = 0.45f)
        {
            var go = Prop(model, pos, yaw);
            var head = TopCenter(go) + Vector3.down * drop;
            bulbMat ??= Glow("LampBulb", new Color(1f, 0.75f, 0.45f), 6f);
            var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(bulb.GetComponent<Collider>());
            bulb.name = "Bulb";
            bulb.transform.SetParent(go.transform, true);
            bulb.transform.position = head;
            bulb.transform.localScale = Vector3.one * 0.16f;
            bulb.GetComponent<Renderer>().sharedMaterial = bulbMat;
            bulb.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            var l = PointLight("Light", go.transform, Vector3.zero, color, intensity, range, shadows);
            l.transform.position = head + Vector3.down * 0.15f;
            return l;
        }

        Material beamMat;

        /// <summary>A searchlight on a stand: shadowed spot light and a faint shaft in the fog, sweeping.</summary>
        public Light Searchlight(Vector3 pos, float yaw, float pitch, float arc, float period, float phase)
        {
            var pivot = Child("Searchlight", Lights, pos);
            pivot.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var stand = new Combiner(Vector3.zero);
            foreach (var a in new[] { 0f, 120f, 240f })
                stand.Pipe(Quaternion.Euler(0, a, 0) * new Vector3(0, 0, 0.55f), new Vector3(0, 0.95f, 0), 0.03f, Structures.DarkSteel, 1f, false, 6);
            stand.Add(Geo.Cylinder(0.06f, 0.06f, 0.25f, 1f, 10), Structures.DarkSteel, new Vector3(0, 0.95f, 0), Quaternion.identity, false);
            var standGo = stand.Build(NextName("SearchlightStand"), pivot.transform, MeshDir, false);
            standGo.transform.localPosition = Vector3.zero;
            standGo.transform.localRotation = Quaternion.identity;
            var head = Child("Head", pivot.transform, Vector3.up * 1.25f);
            head.transform.localRotation = Quaternion.Euler(pitch, 0, 0);
            var drum = new Combiner(Vector3.zero);
            drum.Add(Geo.Cylinder(0.36f, 0.36f, 0.75f, 1f, 24), Structures.DarkSteel, new Vector3(0, 0, -0.45f), Quaternion.Euler(90, 0, 0), false);
            drum.Add(Geo.Cylinder(0.33f, 0.33f, 0.02f, 1f, 24), Glow("SearchlightLens", new Color(0.9f, 0.95f, 1f), 12f),
                new Vector3(0, 0, 0.31f), Quaternion.Euler(90, 0, 0), false);
            drum.Pipe(new Vector3(-0.42f, 0, 0), new Vector3(0.42f, 0, 0), 0.04f, Structures.DarkSteel, 1f, false, 8);
            var drumGo = drum.Build(NextName("SearchlightDrum"), head.transform, MeshDir, false);
            drumGo.transform.localPosition = Vector3.zero;
            drumGo.transform.localRotation = Quaternion.identity;
            var l = head.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = new Color(0.86f, 0.9f, 1f);
            l.intensity = 4000f; // a carbon-arc lamp: still bright where it lands 60 m away
            l.range = 120f;
            l.spotAngle = 13f;
            l.innerSpotAngle = 7f;
            l.shadows = LightShadows.Soft;
            beamMat ??= Particle("SearchlightBeam", new Color(0.75f, 0.82f, 1f, 0.022f), true, BeamFalloff());
            var beam = Child("Beam", head.transform);
            beam.AddComponent<MeshFilter>().sharedMesh = Geo.Save(Geo.Beam(80f, Mathf.Tan(6.5f * Mathf.Deg2Rad) * 80f), $"{MeshDir}/{NextName("beam")}.asset");
            var r = beam.AddComponent<MeshRenderer>();
            r.sharedMaterial = beamMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            var s = pivot.AddComponent<Sweep>();
            s.arc = arc;
            s.period = period;
            s.phase = phase;
            return l;
        }

        /// <summary>Alpha along a beam: rises over the first metres, then fades out with distance.</summary>
        static Texture2D BeamFalloff()
        {
            var path = $"{Generated}/Textures/beam_falloff.png";
            if (!File.Exists(path))
            {
                Folder($"{Generated}/Textures");
                var tex = new Texture2D(4, 128, TextureFormat.RGBA32, false);
                for (var y = 0; y < 128; y++)
                {
                    var k = (y + 0.5f) / 128f;
                    var a = Mathf.Pow(1f - k, 1.8f) * Mathf.Clamp01(k * 12f);
                    for (var x = 0; x < 4; x++) tex.SetPixel(x, y, new Color(1, 1, 1, a));
                }
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.wrapMode = TextureWrapMode.Clamp;
                imp.alphaIsTransparency = true;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        Material smokeMat, emberMat, fireMat;

        /// <summary>Open flame: a gas flare, a brazier, a burning wreck.</summary>
        public ParticleSystem Fire(Vector3 pos, float scale)
        {
            fireMat ??= Particle("Fire", new Color(1f, 0.5f, 0.18f, 1f), true, SoftDot());
            var ps = Smoke(pos, new Color(1f, 0.55f, 0.2f, 1f), 26f * scale, new Vector2(0.9f * scale, 0.25f * scale), 1.8f * scale, 0.8f,
                new Vector3(0.3f, 0.6f, 0.1f) * scale, 14f);
            ps.name = "Fire";
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = fireMat;
            var shape = ps.shape;
            shape.radius = 0.25f * scale;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.6f * scale;
            noise.frequency = 1.2f;
            return ps;
        }

        /// <summary>A looping column of smoke or steam.</summary>
        public ParticleSystem Smoke(Vector3 pos, Color color, float rate, Vector2 size, float rise, float lifetime, Vector3 wind, float spread = 8f)
        {
            smokeMat ??= Particle("Smoke", Color.white, false, SoftDot(), lit: true);
            var go = Child("Smoke", Lights, pos);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.7f, lifetime);
            main.startSpeed = new ParticleSystem.MinMaxCurve(rise * 0.7f, rise);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.x * 1.4f);
            main.startColor = color;
            main.startRotation = new ParticleSystem.MinMaxCurve(0, Mathf.PI * 2);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.CeilToInt(rate * lifetime * 1.2f);
            var em = ps.emission;
            em.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = spread;
            shape.radius = 0.5f;
            shape.rotation = new Vector3(-90, 0, 0);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = wind.x;
            vel.y = wind.y;
            vel.z = wind.z;
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 1, 1, size.y / size.x));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.15f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0, 1) });
            col.color = g;
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = smokeMat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.sortingFudge = 10f;
            return ps;
        }

        /// <summary>Rising sparks (furnace mouths, burning wrecks).</summary>
        public ParticleSystem Embers(Vector3 pos, float rate, float radius)
        {
            emberMat ??= Particle("Ember", new Color(1f, 0.55f, 0.2f, 1f), true, SoftDot());
            var ps = Smoke(pos, new Color(1f, 0.6f, 0.25f, 1f), rate, new Vector2(0.06f, 0.02f), 2.5f, 2.2f, new Vector3(0.4f, 0.8f, 0.2f), 25f);
            ps.name = "Embers";
            ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = emberMat;
            var shape = ps.shape;
            shape.radius = radius;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.8f;
            noise.frequency = 0.6f;
            return ps;
        }

        /// <summary>A still, dark river surface.</summary>
        public GameObject Water(Vector3 center, Vector2 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
            go.name = "Water";
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(World, false);
            go.transform.position = center;
            go.transform.localScale = new Vector3(size.x / 10f, 1, size.y / 10f);
            go.GetComponent<Renderer>().sharedMaterial = Plain("RiverWater", new Color(0.015f, 0.022f, 0.026f), 0.96f);
            return go;
        }

        /// <summary>Invisible walls around the playable area.</summary>
        public void Bounds(Vector2 min, Vector2 max, float height = 80f)
        {
            var parent = Child("Bounds", World).transform;
            var c = (min + max) / 2;
            var s = max - min;
            foreach (var (pos, size) in new[]
                     {
                         (new Vector3(c.x, 0, min.y), new Vector3(s.x, height * 2, 1)), (new Vector3(c.x, 0, max.y), new Vector3(s.x, height * 2, 1)),
                         (new Vector3(min.x, 0, c.y), new Vector3(1, height * 2, s.y)), (new Vector3(max.x, 0, c.y), new Vector3(1, height * 2, s.y)),
                     })
                Child("Wall", parent, pos).AddComponent<BoxCollider>().size = size;
        }

        /// <summary>A 2D looping sound bed (wind, distant works) or a positional loop when pos is given.</summary>
        public AudioSource Ambience(AudioClip clip, float volume, Vector3? pos = null, float maxDistance = 80f)
        {
            if (!clip) return null;
            var go = Child(clip.name, Lights, pos ?? Vector3.zero);
            var a = go.AddComponent<AudioSource>();
            a.clip = clip;
            a.loop = true;
            a.playOnAwake = true;
            a.volume = volume;
            a.spatialBlend = pos.HasValue ? 1f : 0f;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.maxDistance = maxDistance;
            a.minDistance = maxDistance * 0.15f;
            return a;
        }

        /// <summary>An explosion that goes off when the object is switched on, with sound and a lingering fire.</summary>
        public GameObject Blast(Vector3 pos, bool fire = true)
        {
            var root = Child("Blast", Mission, pos);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ContentBuilder.PrefabDir}/Fx/Explosion.prefab");
            var fx = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
            var pooled = fx.GetComponent<PooledFx>();
            Set(pooled, "lifetime", 600f);
            var so = new SerializedObject(pooled);
            so.FindProperty("playOnEnable").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            var a = fx.AddComponent<AudioSource>();
            a.clip = Audio.Explosion;
            a.playOnAwake = false;
            a.spatialBlend = 0.85f;
            a.maxDistance = 400f;
            a.rolloffMode = AudioRolloffMode.Linear;
            PrefabUtility.RecordPrefabInstancePropertyModifications(pooled);
            if (fire)
            {
                Smoke(pos + Vector3.up, new Color(0.08f, 0.075f, 0.07f, 0.85f), 7f, new Vector2(2f, 9f), 3f, 9f, new Vector3(0.8f, 0.5f, 0.3f), 12f)
                    .transform.SetParent(root.transform, true);
                Embers(pos + Vector3.up * 0.5f, 14f, 1.2f).transform.SetParent(root.transform, true);
                var glow = PointLight("FireGlow", root.transform, Vector3.up * 1.2f, new Color(1f, 0.5f, 0.2f), 8f, 14f);
                glow.gameObject.AddComponent<LightFlicker>();
            }
            root.SetActive(false);
            return root;
        }

        /// <summary>A timed charge: once its objective is done, the blast goes off after delay seconds.</summary>
        public GameObject Charge(Vector3 pos, float delay, params GameObject[] blasts)
        {
            var go = Child("Charge", Mission, pos);
            var d = go.AddComponent<DelayedActivate>();
            d.delay = delay;
            d.targets = blasts;
            go.SetActive(false);
            return go;
        }

        // ---------------------------------------------------------------- ground cover, debris, wires, weather

        readonly Dictionary<string, (Mesh mesh, Material[] mats, Quaternion rot, Vector3 scale)[]> sets =
            new Dictionary<string, (Mesh, Material[], Quaternion, Vector3)[]>();

        /// <summary>
        /// The single pieces of a Poly Haven set (its variants stand side by side in one model): mesh, materials and
        /// the piece's own turn and scale. Lower LODs are left out.
        /// </summary>
        public (Mesh mesh, Material[] mats, Quaternion rot, Vector3 scale)[] Pieces(string id)
        {
            if (sets.TryGetValue(id, out var p)) return p;
            var root = Model(id).transform;
            p = root.GetComponentsInChildren<MeshFilter>(true)
                .Where(f => f.sharedMesh && (!f.name.Contains("_LOD") || f.name.EndsWith("_LOD0")))
                .Select(f => (f.sharedMesh, f.GetComponent<MeshRenderer>().sharedMaterials, Quaternion.Inverse(root.rotation) * f.transform.rotation,
                    f.transform.lossyScale))
                .ToArray();
            if (p.Length == 0) throw new Exception($"{id} has no meshes");
            return sets[id] = p;
        }

        /// <summary>Is the ground at (x, z) open: no building, track, prop or trunk standing on it?</summary>
        public bool Open(float x, float z) =>
            !Physics.Raycast(new Vector3(x, Height(x, z) + 40f, z), Vector3.down, out var hit, 41f, ~0, QueryTriggerInteraction.Ignore)
            || hit.collider is TerrainCollider;

        public float Slope(float x, float z)
        {
            var d = Terrain.terrainData;
            return d.GetSteepness((x - Terrain.transform.position.x) / d.size.x, (z - Terrain.transform.position.z) / d.size.z);
        }

        /// <summary>One piece of a set standing on the ground at p: turned, scaled and sunk by sink metres.</summary>
        public GameObject Piece(string id, int index, Vector3 p, float yaw, float scale, bool collider, float sink = 0f)
        {
            var (mesh, mats, rot, s) = Pieces(id)[index];
            var go = new GameObject(mesh.name);
            go.transform.SetParent(Props, false);
            go.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, yaw, 0f) * rot);
            go.transform.localScale = s * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats;
            go.transform.position += Vector3.up * (p.y - r.bounds.min.y - sink);
            if (collider) FitBox(go);
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        /// <summary>Pieces of the given sets scattered over area where allowed, open and no steeper than maxSlope.</summary>
        public int Scatter(Rect area, int count, float maxSlope, Func<float, float, bool> allowed,
            params (string id, float min, float max, bool collider, float sink)[] kinds)
        {
            Physics.SyncTransforms();
            var placed = 0;
            for (var tries = 0; tries < count * 4 && placed < count; tries++)
            {
                float x = R(area.xMin, area.xMax), z = R(area.yMin, area.yMax);
                if (!allowed(x, z) || Slope(x, z) > maxSlope || !Open(x, z)) continue;
                var (id, min, max, collider, sink) = kinds[rng.Next(kinds.Length)];
                var scale = R(min, max);
                Piece(id, rng.Next(Pieces(id).Length), T(x, z), R(0f, 360f), scale, collider, sink * scale);
                placed++;
            }
            return placed;
        }

        /// <summary>Small whole props (tins, buckets, tools) dropped around a spot where the ground is open.</summary>
        public void Litter(Vector3 center, float radius, int count, params string[] ids)
        {
            Physics.SyncTransforms();
            for (int placed = 0, tries = 0; placed < count && tries < count * 6; tries++)
            {
                var p = center + Quaternion.Euler(0f, R(0f, 360f), 0f) * Vector3.forward * R(0.4f, radius);
                if (!Open(p.x, p.z)) continue;
                PropFit(Pick(ids), T(p.x, p.z), R(0f, 360f), 1f, false);
                placed++;
            }
        }

        /// <summary>
        /// Grass, ferns and low shrubs as terrain detail meshes, drawn instanced out to distance metres. Each kind is a
        /// Poly Haven set whose pieces all become prototypes, with a rule for how many clumps grow per square metre at
        /// (x, z, slope). Nothing grows where something solid stands.
        /// </summary>
        public void Cover(Rect area, float distance, params (string id, float scale, Func<float, float, float, float> perSquareMetre)[] kinds)
        {
            const int res = 1024;
            var data = Terrain.terrainData;
            data.SetDetailResolution(res, 32);
            data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
            var protos = new List<DetailPrototype>();
            var first = new int[kinds.Length];
            var counts = new int[kinds.Length];
            for (var k = 0; k < kinds.Length; k++)
            {
                first[k] = protos.Count;
                if (kinds[k].id == "grass")
                {
                    // grass as the terrain's own waving cards (tools/bake_assets.py grass): dense for little cost
                    var cards = Directory.GetFiles($"{Baked}/Grass", "*.png").Select(AssetDatabase.LoadAssetAtPath<Texture2D>).ToArray();
                    if (cards.Length == 0) throw new Exception("no grass cards: run python tools/bake_assets.py grass");
                    foreach (var card in cards)
                    {
                        var h = kinds[k].scale;
                        var aspect = card.width / (float)card.height;
                        protos.Add(new DetailPrototype
                        {
                            prototypeTexture = card, renderMode = DetailRenderMode.Grass, minHeight = 0.45f * h, maxHeight = 0.8f * h,
                            minWidth = 0.45f * h * aspect, maxWidth = 0.8f * h * aspect, noiseSpread = 0.35f,
                            healthyColor = new Color(0.82f, 0.8f, 0.74f), dryColor = new Color(0.66f, 0.6f, 0.52f),
                        });
                    }
                    counts[k] = cards.Length;
                    continue;
                }
                var set = Pieces(kinds[k].id);
                // tens of thousands are drawn: the scans' big clumps (thousands of triangles each) stay out
                var light = Enumerable.Range(0, set.Length).Where(i => Tris(set[i].mesh) <= 1500).ToArray();
                if (light.Length == 0) throw new Exception($"{kinds[k].id}: every piece is over 1500 triangles");
                counts[k] = light.Length;
                foreach (var i in light)
                {
                    var proto = new DetailPrototype
                    {
                        usePrototypeMesh = true, prototype = DetailPiece(kinds[k].id, i), renderMode = DetailRenderMode.VertexLit, useInstancing = true,
                        minWidth = 0.8f * kinds[k].scale, maxWidth = 1.25f * kinds[k].scale, minHeight = 0.8f * kinds[k].scale,
                        maxHeight = 1.3f * kinds[k].scale, noiseSpread = 0.3f, healthyColor = Color.white, dryColor = Color.white,
                    };
                    if (!proto.Validate(out var why)) throw new Exception($"{kinds[k].id} piece {i}: {why}");
                    protos.Add(proto);
                }
            }
            data.detailPrototypes = protos.ToArray();
            var maps = protos.Select(_ => new int[res, res]).ToArray();
            var origin = Terrain.transform.position;
            var cell = data.size.x / res;
            Physics.SyncTransforms();
            for (var zi = 0; zi < res; zi++)
            for (var xi = 0; xi < res; xi++)
            {
                float x = origin.x + (xi + 0.5f) * cell, z = origin.z + (zi + 0.5f) * cell;
                if (!area.Contains(new Vector2(x, z))) continue;
                var slope = data.GetSteepness((xi + 0.5f) / res, (zi + 0.5f) / res);
                bool? open = null;
                for (var k = 0; k < kinds.Length; k++)
                {
                    var expected = kinds[k].perSquareMetre(x, z, slope) * cell * cell;
                    var n = (int)expected + (rng.NextDouble() < expected - (int)expected ? 1 : 0);
                    if (n == 0) continue;
                    open ??= Open(x, z);
                    if (!open.Value) break;
                    for (var j = 0; j < n; j++) maps[first[k] + rng.Next(counts[k])][zi, xi]++;
                }
            }
            for (var i = 0; i < maps.Length; i++) data.SetDetailLayer(0, 0, i, maps[i]);
            data.wavingGrassTint = Color.white;
            data.wavingGrassStrength = 0.2f;
            data.wavingGrassAmount = 0.25f;
            data.wavingGrassSpeed = 0.35f;
            Terrain.detailObjectDistance = distance;
            Terrain.detailObjectDensity = 1f;
        }

        static readonly Color Winter = new Color(0.92f, 0.86f, 0.7f); // January: what green the scans keep goes toward straw

        static int Tris(Mesh m)
        {
            var n = 0;
            for (var i = 0; i < m.subMeshCount; i++) n += (int)m.GetIndexCount(i) / 3;
            return n;
        }

        /// <summary>A set piece as a detail prefab: its turn and scale baked into the mesh, instancing on, winter tint.</summary>
        static GameObject DetailPiece(string id, int index)
        {
            var dir = $"{Generated}/Details";
            Folder(dir);
            var root = Model(id).transform;
            var f = root.GetComponentsInChildren<MeshFilter>(true).Where(m => m.sharedMesh && (!m.name.Contains("_LOD") || m.name.EndsWith("_LOD0"))).ElementAt(index);
            var rot = Quaternion.Inverse(root.rotation) * f.transform.rotation;
            var xf = Matrix4x4.TRS(Vector3.zero, rot, f.transform.lossyScale);
            var src = f.sharedMesh;
            var mesh = Object.Instantiate(src);
            mesh.name = $"{id}_{index}";
            mesh.vertices = src.vertices.Select(v => xf.MultiplyPoint3x4(v)).ToArray();
            mesh.normals = src.normals.Select(n => (rot * n).normalized).ToArray();
            mesh.tangents = src.tangents.Select(t => { var d = rot * new Vector3(t.x, t.y, t.z); return new Vector4(d.x, d.y, d.z, t.w); }).ToArray();
            mesh.RecalculateBounds();
            Geo.Save(mesh, $"{dir}/{mesh.name}.asset");
            var go = new GameObject(mesh.name);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = f.GetComponent<MeshRenderer>().sharedMaterials.Select(m =>
            {
                var copy = new Material(m) { name = $"Detail_{m.name}", enableInstancing = true };
                if (copy.HasProperty("baseColorFactor")) copy.SetColor("baseColorFactor", copy.GetColor("baseColorFactor") * Winter);
                return Asset(copy, $"{dir}/{copy.name}.mat");
            }).ToArray();
            var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{dir}/{mesh.name}.prefab");
            Object.DestroyImmediate(go);
            return prefab;
        }

        Material insulator;

        /// <summary>
        /// A telegraph or power line along a path of (x, z) points: wooden poles every spacing metres (none where
        /// something solid stands) and three wires sagging between the crossarms.
        /// </summary>
        public GameObject Wires(float spacing, params Vector2[] path)
        {
            Physics.SyncTransforms();
            var spots = new List<Vector2>();
            var carry = 0f;
            for (var i = 0; i + 1 < path.Length; i++)
            {
                var seg = path[i + 1] - path[i];
                var len = seg.magnitude;
                var d = carry;
                for (; d < len; d += spacing) spots.Add(path[i] + seg * (d / len));
                carry = d - len;
            }
            spots = spots.Where(s => Open(s.x, s.y)).ToList();
            insulator ??= Plain("Insulator", new Color(0.72f, 0.74f, 0.7f), 0.7f);
            var origin = T(spots[0].x, spots[0].y);
            var c = Build(origin);
            var arms = new List<Vector3[]>();
            for (var i = 0; i < spots.Count; i++)
            {
                var along = (spots[Mathf.Min(i + 1, spots.Count - 1)] - spots[Mathf.Max(i - 1, 0)]).normalized;
                var side = new Vector3(along.y, 0f, -along.x);
                var foot = T(spots[i].x, spots[i].y) - origin;
                c.Pipe(foot + Vector3.down * 0.4f, foot + Vector3.up * 7.7f, 0.11f, Structures.Sleeper, 3f, true, 8);
                c.Box(foot + Vector3.up * 7.3f, new Vector3(1.9f, 0.1f, 0.1f), Structures.Sleeper, 1f, false, new Vector3(0f, Mathf.Atan2(-side.z, side.x) * Mathf.Rad2Deg, 0f));
                var ends = new[] { foot + Vector3.up * 7.35f - side * 0.8f, foot + Vector3.up * 7.7f, foot + Vector3.up * 7.35f + side * 0.8f };
                foreach (var e in ends) c.Pipe(e, e + Vector3.up * 0.14f, 0.035f, insulator, 1f, false, 6);
                arms.Add(ends.Select(e => e + Vector3.up * 0.13f).ToArray());
            }
            for (var i = 0; i + 1 < arms.Count; i++)
            for (var w = 0; w < 3; w++)
            {
                Vector3 a = arms[i][w], b = arms[i + 1][w];
                var sag = 0.018f * (b - a).magnitude;
                const int segments = 10;
                Vector3 At(int s) => Vector3.Lerp(a, b, s / (float)segments) + Vector3.down * (4f * sag * s / segments * (1f - s / (float)segments));
                for (var s = 0; s < segments; s++) c.Pipe(At(s), At(s + 1), 0.009f, Structures.DarkSteel, 1f, false, 4);
            }
            return Finish(c, "Wires");
        }

        /// <summary>
        /// Snow or ash falling around the player: a box of flakes kept over the camera, falling in world space and
        /// stopped by roofs. Call after SpawnPlayer, so the air is already full where the player starts. The flakes
        /// glow faintly by themselves: lit ones vanish in the dark between the lamps.
        /// </summary>
        public ParticleSystem Weather(string name, Color color, float rate, Vector2 size, float fall, Vector3 wind)
        {
            var mat = Particle(name, color, false, SoftDot());
            var go = Child(name, Lights, (Player ? Player.transform.position : Vector3.zero) + Vector3.up * 12f);
            go.AddComponent<FollowCamera>();
            var ps = go.AddComponent<ParticleSystem>();
            var life = 24f / fall;
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = life;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.CeilToInt(rate * life * 1.1f);
            var em = ps.emission;
            em.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(36f, 1f, 36f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = wind.x;
            vel.y = -fall;
            vel.z = wind.z;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.35f;
            noise.frequency = 0.25f;
            noise.scrollSpeed = 0.3f;
            noise.quality = ParticleSystemNoiseQuality.Low;
            var collision = ps.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.World;
            collision.quality = ParticleSystemCollisionQuality.Low;
            collision.lifetimeLoss = 1f;
            collision.collidesWith = ~((1 << Layers.Player) | (1 << Layers.Enemy) | (1 << Layers.Viewmodel) | (1 << Layers.Projectile));
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = mat;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            return ps;
        }

        /// <summary>The war beyond the hills, toward azimuth: low flashes that light the scene from that side, thunder later.</summary>
        public DistantGuns Front(float azimuth, Color color, float glow, float volume)
        {
            var go = Child("Front", Lights);
            go.transform.rotation = Quaternion.LookRotation(-Direction(azimuth, 4f));
            var light = go.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            light.enabled = false;
            var thunder = go.AddComponent<AudioSource>();
            thunder.playOnAwake = false;
            thunder.spatialBlend = 0f;
            thunder.volume = volume;
            go.AddComponent<AudioLowPassFilter>().cutoffFrequency = 650f;
            var guns = go.AddComponent<DistantGuns>();
            guns.glow = light;
            guns.thunder = thunder;
            guns.booms = new[] { Audio.Explosion };
            guns.glowIntensity = glow;
            return guns;
        }

        // ---------------------------------------------------------------- actors and mission

        static GameObject Prefab(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{ContentBuilder.PrefabDir}/{name}.prefab");

        public PlayerController SpawnPlayer(Vector3 pos, float yaw)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Prefab("Player"), Actors);
            go.transform.SetPositionAndRotation(pos + Vector3.up * 0.05f, Quaternion.Euler(0, yaw, 0));
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            var hudGo = Child("HUD", Mission);
            var doc = hudGo.AddComponent<UIDocument>();
            doc.panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>($"{Root}/UI/HudPanel.asset");
            doc.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>($"{Root}/UI/Hud.uxml");
            Hud = hudGo.AddComponent<HudController>();
            var pauseGo = Child("Pause", Mission);
            var pause = pauseGo.AddComponent<UIDocument>();
            pause.panelSettings = doc.panelSettings;
            pause.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>($"{Root}/UI/Pause.uxml");
            pause.sortingOrder = 10;
            pauseGo.AddComponent<PauseMenu>();
            return Player = go.GetComponent<PlayerController>();
        }

        public SoldierAI Soldier(Vector3 pos, float yaw, bool alerted = false, params Vector3[] patrol)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(Prefab("AshLegionSoldier"), Actors);
            go.name = NextName("Legion");
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            PrefabUtility.RecordPrefabInstancePropertyModifications(go.transform);
            var ai = go.GetComponent<SoldierAI>();
            ai.startAlerted = alerted;
            if (patrol.Length > 0)
            {
                var route = Child(go.name + "_Route", Actors).transform;
                ai.patrol = patrol.Select((p, i) => Child($"P{i}", route, p).transform).ToArray();
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(ai);
            return ai;
        }

        /// <summary>Soldiers that only appear when an objective switches them on (reinforcements).</summary>
        public GameObject Squad(string name, params SoldierAI[] members)
        {
            var g = Child(name, Actors);
            foreach (var m in members)
            {
                m.transform.SetParent(g.transform, true);
                m.startAlerted = true;
                PrefabUtility.RecordPrefabInstancePropertyModifications(m);
            }
            g.SetActive(false);
            return g;
        }

        /// <summary>Reinforcements for a hold: waves of hunters from the given points, off until the objective starts them.</summary>
        public WaveSpawner Waves(string name, Vector3[] points, params int[] counts)
        {
            var hunter = Prefab("AshLegionHunter").GetComponent<Enemy>();
            var set = ScriptableObject.CreateInstance<WaveSet>();
            set.waves = counts.Select(c => new Wave { delayBefore = 3f, groups = new[] { new SpawnGroup { prefab = hunter, count = c, interval = 1.4f } } }).ToArray();
            AssetDatabase.CreateAsset(set, $"{Dir}/{name}.asset");
            var go = Child(name, Mission);
            var spawner = go.AddComponent<WaveSpawner>();
            Set(spawner, "waves", set);
            SetArray(spawner, "spawnPoints", points.Select((p, i) => (Object)Child($"Spawn{i}", go.transform, p).transform).ToArray());
            var so = new SerializedObject(spawner);
            so.FindProperty("startOnAwake").boolValue = false;
            so.FindProperty("minDistanceFromPlayer").floatValue = 35f;
            so.ApplyModifiedPropertiesWithoutUndo();
            go.SetActive(false);
            return spawner;
        }

        /// <summary>Pines scattered where allowed(x, z) says, at least spacing apart.</summary>
        public int Forest(Rect area, int count, float spacing, Func<float, float, bool> allowed)
        {
            var placed = new List<Vector2>();
            for (var tries = 0; tries < count * 12 && placed.Count < count; tries++)
            {
                var p = new Vector2(R(area.xMin, area.xMax), R(area.yMin, area.yMax));
                if (!allowed(p.x, p.y) || placed.Any(q => (q - p).sqrMagnitude < spacing * spacing)) continue;
                var nx = (p.x - Terrain.transform.position.x) / Terrain.terrainData.size.x;
                var nz = (p.y - Terrain.transform.position.z) / Terrain.terrainData.size.z;
                if (Terrain.terrainData.GetSteepness(nx, nz) > 34f) continue;
                placed.Add(p);
                Tree(T(p.x, p.y, -0.15f), R(0.8f, 1.25f));
            }
            return placed.Count;
        }

        public static RadioLine Hale(string text, float delay = 0f) => new RadioLine { speaker = "MAJ. HALE", text = text, delay = delay };
        public static RadioLine Veil(string text, float delay = 0f) => new RadioLine { speaker = "VEIL (LOUDSPEAKER)", text = text, delay = delay };
        public static RadioLine Ward(string text, float delay = 0f) => new RadioLine { speaker = "SGT. WARD", text = text, delay = delay };

        public MissionDirector MakeDirector(int index, string title, string sub, RadioLine[] intro, RadioLine[] outro)
        {
            var go = Child("Director", Mission);
            var radio = go.AddComponent<AudioSource>();
            radio.playOnAwake = false;
            radio.spatialBlend = 0f;
            radio.volume = 0.6f;
            Director = go.AddComponent<MissionDirector>();
            Set(Director, "hud", Hud);
            Set(Director, "radio", radio);
            Set(Director, "radioClick", Audio.RadioClick);
            Director.missionIndex = index;
            Director.missionTitle = title;
            Director.missionSub = sub;
            Director.intro = intro;
            Director.outro = outro;
            return Director;
        }

        public T Objective<T>(string text, Vector3 pos) where T : Objective
        {
            var go = Child($"{objectives.Count + 1:00}_{typeof(T).Name.Replace("Objective", "")}", Mission, pos);
            var o = go.AddComponent<T>();
            o.text = text;
            objectives.Add(o);
            return o;
        }

        public UseObjective Use(string text, Vector3 pos, string prompt, float hold = 2f)
        {
            var o = Objective<UseObjective>(text, pos);
            o.prompt = prompt;
            o.holdSeconds = hold;
            o.useClip = Audio.UseClick;
            return o;
        }

        // ---------------------------------------------------------------- shots and save

        /// <summary>A named viewpoint for check renders (editor only, stripped from builds).</summary>
        public void Shot(string name, Vector3 pos, Vector3 lookAt, float fov = 55f)
        {
            var go = Child(name, Shots, pos);
            go.transform.LookAt(lookAt);
            var cam = go.AddComponent<Camera>();
            cam.fieldOfView = fov;
            cam.farClipPlane = 2000f;
            cam.enabled = false;
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        }

        /// <summary>Save the scene; a mission also gets its objectives wired and its NavMesh baked.</summary>
        public string Save(bool mission = true)
        {
            Folder(SceneDir);
            var path = $"{SceneDir}/{Name}.unity";
            if (!mission)
            {
                EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), path);
                return path;
            }
            Director.objectives = objectives.ToArray();
            var nav = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset")[0]);
            var agent = nav.FindProperty("m_Settings").GetArrayElementAtIndex(0);
            agent.FindPropertyRelative("agentRadius").floatValue = 0.35f; // doors are 1.6 m: a 0.5 m agent barely fits
            agent.FindPropertyRelative("agentClimb").floatValue = 0.45f;
            agent.FindPropertyRelative("agentSlope").floatValue = 40f;
            nav.ApplyModifiedPropertiesWithoutUndo();
            var surface = Top.gameObject.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.All;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.layerMask = ~((1 << Layers.Player) | (1 << Layers.Enemy) | (1 << Layers.Viewmodel) | (1 << Layers.Projectile));
            Physics.SyncTransforms();
            surface.BuildNavMesh();
            AssetDatabase.CreateAsset(surface.navMeshData, $"{Dir}/NavMesh.asset");
            EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), path);
            return path;
        }
    }
}
