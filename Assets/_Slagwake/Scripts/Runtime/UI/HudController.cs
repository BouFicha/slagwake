using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Slagwake
{
    /// <summary>Binds Hud.uxml to the player, weapon and wave spawner. Reads state each frame; no game logic here.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class HudController : MonoBehaviour
    {
        const int HealthSegments = 10;
        const float HitMarkerTime = 0.12f;
        const float DamageArcTime = 0.9f;

        Label healthNum, healthMax, ammoNum, ammoMax, weaponName, waveTitle, bannerTitle, bannerSub;
        VisualElement healthBar, dashFill, rivets, foes, hitMarker, damageArc, vignette, banner, wave;
        readonly List<VisualElement> healthSegs = new List<VisualElement>();
        readonly List<VisualElement> rivetPips = new List<VisualElement>();
        readonly List<VisualElement> foePips = new List<VisualElement>();

        PlayerController player;
        Health playerHealth;
        HitscanWeapon weapon;
        WaveSpawner spawner;
        Texture2D vignetteTexture;
        float hitLeft, damageLeft, bannerLeft;
        bool bannerSticky;
        int waveTotal;

        void OnEnable()
        {
            var root = GetComponent<UIDocument>().rootVisualElement;
            healthNum = root.Q<Label>("health-num");
            healthMax = root.Q<Label>("health-max");
            ammoNum = root.Q<Label>("ammo-num");
            ammoMax = root.Q<Label>("ammo-max");
            weaponName = root.Q<Label>("weapon-name");
            waveTitle = root.Q<Label>("wave-title");
            bannerTitle = root.Q<Label>("banner-title");
            bannerSub = root.Q<Label>("banner-sub");
            healthBar = root.Q("health-bar");
            dashFill = root.Q("dash-fill");
            rivets = root.Q("rivets");
            foes = root.Q("foes");
            hitMarker = root.Q("hit-marker");
            damageArc = root.Q("damage-arc");
            vignette = root.Q("vignette");
            banner = root.Q("banner");
            wave = root.Q("wave");

            healthSegs.Clear();
            healthBar.Clear();
            for (var i = 0; i < HealthSegments; i++)
            {
                var seg = new VisualElement();
                seg.AddToClassList("bar-seg");
                healthBar.Add(seg);
                healthSegs.Add(seg);
            }
            if (!vignetteTexture) vignetteTexture = MakeVignette(128);
            vignette.style.backgroundImage = vignetteTexture;
        }

        void Start() => Bind();

        void OnDestroy()
        {
            Unbind();
            if (vignetteTexture) Destroy(vignetteTexture);
        }

        void Bind()
        {
            player = PlayerController.Current;
            if (!player) return;
            playerHealth = player.GetComponent<Health>();
            weapon = player.GetComponentInChildren<HitscanWeapon>();
            spawner = FindFirstObjectByType<WaveSpawner>();

            playerHealth.Damaged += OnPlayerDamaged;
            if (weapon)
            {
                weapon.HitConfirmed += OnHitConfirmed;
                weaponName.text = weapon.Data.displayName.ToUpperInvariant();
                BuildPips(rivets, rivetPips, weapon.State.Magazine, "rivet");
            }
            if (spawner)
            {
                spawner.WaveStarted += OnWaveStarted;
                spawner.Cleared += OnCleared;
            }
            else wave.AddToClassList("hidden");
        }

        void Unbind()
        {
            if (playerHealth) playerHealth.Damaged -= OnPlayerDamaged;
            if (weapon) weapon.HitConfirmed -= OnHitConfirmed;
            if (spawner)
            {
                spawner.WaveStarted -= OnWaveStarted;
                spawner.Cleared -= OnCleared;
            }
        }

        void Update()
        {
            var dt = Time.unscaledDeltaTime; // HUD animates through hit-stop
            if (!player) return;

            var pool = playerHealth.Pool;
            healthNum.text = Mathf.CeilToInt(pool.Current).ToString();
            healthMax.text = "/ " + Mathf.CeilToInt(pool.Max);
            var lit = Mathf.CeilToInt(pool.Fraction * HealthSegments);
            for (var i = 0; i < healthSegs.Count; i++) healthSegs[i].EnableInClassList("off", i >= lit);
            vignette.style.opacity = pool.Fraction < 0.35f ? Mathf.Lerp(0.55f, 0.15f, pool.Fraction / 0.35f) : 0f;

            dashFill.style.width = Length.Percent((1f - player.Motor.DashCooldown01) * 100f);

            if (weapon)
            {
                var s = weapon.State;
                ammoNum.text = s.Ammo.ToString();
                ammoMax.text = "/ " + s.Magazine;
                var shown = s.Reloading ? Mathf.FloorToInt(s.Reload01 * s.Magazine) : s.Ammo;
                for (var i = 0; i < rivetPips.Count; i++) rivetPips[i].EnableInClassList("spent", i >= shown);
                rivets.EnableInClassList("reloading", s.Reloading);
                weaponName.text = s.Reloading ? "RELOADING" : weapon.Data.displayName.ToUpperInvariant();
            }

            if (spawner && spawner.Runner != null && waveTotal > 0)
            {
                var remaining = spawner.Alive + spawner.Runner.PendingSpawns;
                for (var i = 0; i < foePips.Count; i++) foePips[i].EnableInClassList("dead", i >= remaining);
            }

            hitLeft -= dt;
            hitMarker.style.opacity = Mathf.Clamp01(hitLeft / HitMarkerTime);
            damageLeft -= dt;
            damageArc.style.opacity = Mathf.Clamp01(damageLeft / DamageArcTime);
            if (bannerLeft > 0f)
            {
                bannerLeft -= dt;
                if (bannerLeft <= 0f) banner.AddToClassList("hidden");
            }
        }

        void OnHitConfirmed(HitResult r)
        {
            hitLeft = r.Killed ? HitMarkerTime * 2f : HitMarkerTime;
            hitMarker.EnableInClassList("kill", r.Killed);
        }

        void OnPlayerDamaged(Hit hit, HitResult _)
        {
            // Angle of the incoming shot relative to where the camera looks, on the ground plane.
            var cam = player.Camera.transform;
            var from = -hit.Direction;
            var fwd = new Vector3(cam.forward.x, 0f, cam.forward.z);
            var dir = new Vector3(from.x, 0f, from.z);
            if (dir.sqrMagnitude < 0.01f) return; // from below or above (hazards): no direction to show
            var angle = Vector3.SignedAngle(fwd, dir, Vector3.up);
            damageArc.style.rotate = new Rotate(angle);
            damageLeft = DamageArcTime;
        }

        void OnWaveStarted(int index, int total)
        {
            waveTitle.text = $"WAVE {index + 1} / {total}";
            waveTotal = 0;
            foreach (var g in spawner.CurrentWave.groups) waveTotal += g.count;
            BuildPips(foes, foePips, waveTotal, "foe");
            ShowBanner($"WAVE {index + 1}", "", 1.4f, false);
        }

        void OnCleared() => ShowBanner("ARENA CLEARED", "", 3f, false);

        public void ShowBanner(string title, string sub, float seconds, bool danger)
        {
            if (bannerSticky && seconds > 0f) return; // end-of-run screen wins over wave announcements
            bannerSticky = seconds <= 0f;
            bannerTitle.text = title;
            bannerSub.text = sub;
            bannerTitle.EnableInClassList("danger", danger);
            banner.RemoveFromClassList("hidden");
            bannerLeft = seconds; // <= 0 keeps it up
        }

        static void BuildPips(VisualElement parent, List<VisualElement> list, int count, string cls)
        {
            parent.Clear();
            list.Clear();
            for (var i = 0; i < count; i++)
            {
                var p = new VisualElement();
                p.AddToClassList(cls);
                parent.Add(p);
                list.Add(p);
            }
        }

        /// <summary>Radial alpha ramp, transparent centre to opaque edge; tinted molten in USS.</summary>
        static Texture2D MakeVignette(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var dx = (x + 0.5f) / size * 2f - 1f;
                var dy = (y + 0.5f) / size * 2f - 1f;
                var a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 1.35f, Mathf.Sqrt(dx * dx + dy * dy)));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
