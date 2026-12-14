using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace Slagwake
{
    /// <summary>
    /// Binds Hud.uxml to the player, weapons and health, and gives missions a small API: objective (with a compass
    /// marker), radio subtitles, title cards, interaction prompts and end banners. Reads state each frame; no rules.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class HudController : MonoBehaviour
    {
        const float CompassWidth = 560f;
        const float CompassSpan = 120f; // degrees visible across the strip
        const float PxPerDegree = CompassWidth / CompassSpan;
        const float HitMarkerTime = 0.14f;
        const float DamageArcTime = 0.9f;

        Label ammoNum, ammoReserve, weaponName, ammoHint, objective, compassDist, promptText, subtitleSpeaker, subtitleText,
            titleMain, titleSub, bannerTitle, bannerSub;
        VisualElement root, compassStrip, compassGoal, crossTicks, cross, hitMarker, damageArc, vignette, scope, rounds,
            prompt, promptFill, subtitle, title, banner;
        readonly List<VisualElement> roundPips = new List<VisualElement>();

        public static HudController Current { get; private set; }

        PlayerController player;
        Health playerHealth;
        WeaponHolder holder;
        HitscanWeapon shownWeapon;
        Transform goal;
        Texture2D vignetteTexture, scopeTexture;
        float hitLeft, damageLeft, damageFlash, subtitleLeft, titleLeft, titleTotal, bannerLeft, promptSeen;
        bool bannerSticky;

        void OnEnable()
        {
            Current = this;
            root = GetComponent<UIDocument>().rootVisualElement;
            ammoNum = root.Q<Label>("ammo-num");
            ammoReserve = root.Q<Label>("ammo-reserve");
            weaponName = root.Q<Label>("weapon-name");
            ammoHint = root.Q<Label>("ammo-hint");
            objective = root.Q<Label>("objective");
            compassDist = root.Q<Label>("compass-dist");
            promptText = root.Q<Label>("prompt-text");
            subtitleSpeaker = root.Q<Label>("subtitle-speaker");
            subtitleText = root.Q<Label>("subtitle-text");
            titleMain = root.Q<Label>("title-main");
            titleSub = root.Q<Label>("title-sub");
            bannerTitle = root.Q<Label>("banner-title");
            bannerSub = root.Q<Label>("banner-sub");
            compassStrip = root.Q("compass-strip");
            compassGoal = root.Q("compass-goal");
            cross = root.Q("cross");
            crossTicks = root.Q("cross-ticks");
            hitMarker = root.Q("hit-marker");
            damageArc = root.Q("damage-arc");
            vignette = root.Q("vignette");
            scope = root.Q("scope");
            rounds = root.Q("rounds");
            prompt = root.Q("prompt");
            promptFill = root.Q("prompt-fill");
            subtitle = root.Q("subtitle");
            title = root.Q("title");
            banner = root.Q("banner");

            BuildCompass();
            if (!vignetteTexture) vignetteTexture = MakeVignette(128);
            vignette.style.backgroundImage = vignetteTexture;
            // a 3:1 sheet scaled to cover: its height fits the screen, so the lens stays round and whole on any
            // aspect up to 3:1, and the black around it reaches the edges (a background colour would fill the lens too)
            if (!scopeTexture) scopeTexture = MakeScope(2400, 800);
            scope.style.backgroundImage = scopeTexture;
            scope.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
        }

        void OnDisable()
        {
            if (Current == this) Current = null;
        }

        void Start() => Bind();

        void OnDestroy()
        {
            Unbind();
            if (vignetteTexture) Destroy(vignetteTexture);
            if (scopeTexture) Destroy(scopeTexture);
        }

        void Bind()
        {
            player = PlayerController.Current;
            if (!player) return;
            playerHealth = player.GetComponent<Health>();
            holder = player.GetComponentInChildren<WeaponHolder>(true);
            playerHealth.Damaged += OnPlayerDamaged;
            if (holder)
                foreach (var w in holder.Weapons) w.HitConfirmed += OnHitConfirmed;
        }

        void Unbind()
        {
            if (playerHealth) playerHealth.Damaged -= OnPlayerDamaged;
            if (holder)
                foreach (var w in holder.Weapons) w.HitConfirmed -= OnHitConfirmed;
        }

        // ---------------------------------------------------------------- mission API

        /// <summary>Objective line under the compass; target adds a compass marker with distance. Null text hides it.</summary>
        public void SetObjective(string text, Transform target)
        {
            objective.text = text ?? "";
            objective.EnableInClassList("hidden", string.IsNullOrEmpty(text));
            goal = target;
        }

        public void ShowSubtitle(string speaker, string text, float seconds)
        {
            subtitleSpeaker.text = speaker.ToUpperInvariant();
            subtitleText.text = text;
            subtitle.RemoveFromClassList("hidden");
            subtitleLeft = seconds;
        }

        /// <summary>Mission title card: fades in and out over the given time.</summary>
        public void ShowTitle(string main, string sub, float seconds)
        {
            titleMain.text = main.ToUpperInvariant();
            titleSub.text = sub;
            title.RemoveFromClassList("hidden");
            titleLeft = titleTotal = seconds;
        }

        /// <summary>Call every frame while the player looks at something usable.</summary>
        public void ShowPrompt(string text, float progress01)
        {
            promptText.text = text;
            promptFill.style.width = Length.Percent(Mathf.Clamp01(progress01) * 100f);
            prompt.RemoveFromClassList("hidden");
            promptSeen = Time.unscaledTime;
        }

        public void ShowBanner(string titleText, string sub, float seconds, bool danger)
        {
            if (bannerSticky && seconds > 0f) return; // the end-of-mission banner wins over anything temporary
            bannerSticky = seconds <= 0f;
            bannerTitle.text = titleText;
            bannerSub.text = sub;
            bannerTitle.EnableInClassList("danger", danger);
            banner.RemoveFromClassList("hidden");
            bannerLeft = seconds; // <= 0 keeps it up
        }

        public void HideBanner()
        {
            bannerSticky = false;
            banner.AddToClassList("hidden");
        }

        /// <summary>Hide the whole HUD (menus, cutscenes).</summary>
        public void SetVisible(bool on) => root.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>Clean footage: everything off but the scope picture.</summary>
        public void SetClean(bool on)
        {
            foreach (var child in root.Children())
                if (child != scope) child.style.display = on ? DisplayStyle.None : DisplayStyle.Flex;
        }

        // ---------------------------------------------------------------- per frame

        // after every Update: the scope overlay must flip on the same frame the gun hides or shows
        void LateUpdate()
        {
            var dt = Time.unscaledDeltaTime;
            if (!player) return;

            // health: no bar, only a red edge that grows as you get hurt, plus a flash per hit
            var frac = playerHealth.Pool.Fraction;
            damageFlash = Mathf.Max(0f, damageFlash - dt * 1.6f);
            vignette.style.opacity = Mathf.Clamp01(Mathf.InverseLerp(0.75f, 0.1f, frac) * 0.8f + damageFlash);

            if (holder)
            {
                var w = holder.Current;
                var s = w.State;
                if (w != shownWeapon)
                {
                    shownWeapon = w;
                    weaponName.text = w.Data.displayName.ToUpperInvariant();
                    BuildRounds(s.Magazine);
                }
                ammoNum.text = s.Ammo.ToString();
                ammoReserve.text = "/ " + s.Reserve;
                var shown = s.Reloading ? Mathf.FloorToInt(s.Reload01 * s.Magazine) : s.Ammo;
                for (var i = 0; i < roundPips.Count; i++) roundPips[i].EnableInClassList("spent", i >= shown);
                var hint = s.Reloading ? "RELOADING" : s.Ammo == 0 && s.Reserve == 0 ? "NO AMMUNITION" : s.Ammo == 0 ? "RELOAD" : null;
                ammoHint.text = hint ?? "";
                ammoHint.EnableInClassList("hidden", hint == null);

                scope.EnableInClassList("hidden", !holder.Scoped);
                cross.style.opacity = 1f - holder.Aim01;
                crossTicks.style.scale = new Scale(Vector3.one * (1f + (player.Motor.Sprinting ? 0.8f : 0f)));
            }

            UpdateCompass();

            hitLeft -= dt;
            hitMarker.style.opacity = Mathf.Clamp01(hitLeft / HitMarkerTime);
            damageLeft -= dt;
            damageArc.style.opacity = Mathf.Clamp01(damageLeft / DamageArcTime);

            if (subtitleLeft > 0f && (subtitleLeft -= dt) <= 0f) subtitle.AddToClassList("hidden");
            if (titleLeft > 0f)
            {
                titleLeft -= dt;
                var age = titleTotal - titleLeft;
                title.style.opacity = Mathf.Clamp01(Mathf.Min(age / 1.2f, titleLeft / 1.2f));
                if (titleLeft <= 0f) title.AddToClassList("hidden");
            }
            if (bannerLeft > 0f && (bannerLeft -= dt) <= 0f) banner.AddToClassList("hidden");
            if (Time.unscaledTime - promptSeen > 0.1f) prompt.AddToClassList("hidden");
        }

        void UpdateCompass()
        {
            var cam = player.Camera.transform;
            var yaw = Mathf.Repeat(cam.eulerAngles.y, 360f);
            compassStrip.style.left = CompassWidth * 0.5f - yaw * PxPerDegree;

            if (!goal)
            {
                compassGoal.AddToClassList("hidden");
                return;
            }
            var to = goal.position - cam.position;
            var flatFwd = new Vector3(cam.forward.x, 0f, cam.forward.z);
            var delta = Vector3.SignedAngle(flatFwd, new Vector3(to.x, 0f, to.z), Vector3.up);
            var x = Mathf.Clamp(delta, -CompassSpan * 0.5f + 3f, CompassSpan * 0.5f - 3f) * PxPerDegree + CompassWidth * 0.5f;
            compassGoal.style.left = x;
            compassDist.text = $"{Mathf.RoundToInt(to.magnitude)} m";
            compassGoal.RemoveFromClassList("hidden");
        }

        void BuildCompass()
        {
            compassStrip.Clear();
            string[] names = { "N", "NE", "E", "SE", "S", "SW", "W", "NW" };
            for (var a = -180; a <= 540; a += 15)
            {
                var deg = (a % 360 + 360) % 360;
                var mark = new VisualElement();
                mark.AddToClassList("compass-mark");
                mark.style.left = a * PxPerDegree;
                var tick = new VisualElement();
                tick.AddToClassList("compass-tick");
                var cardinal = deg % 90 == 0;
                if (deg % 45 == 0) tick.AddToClassList("major");
                mark.Add(tick);
                var label = new Label(deg % 45 == 0 ? names[deg / 45] : deg % 30 == 0 ? deg.ToString() : "");
                label.AddToClassList("compass-label");
                label.AddToClassList(cardinal ? "cardinal" : "minor");
                mark.Add(label);
                compassStrip.Add(mark);
            }
        }

        void BuildRounds(int count)
        {
            rounds.Clear();
            roundPips.Clear();
            for (var i = 0; i < count; i++)
            {
                var p = new VisualElement();
                p.AddToClassList("round");
                rounds.Add(p);
                roundPips.Add(p);
            }
        }

        void OnHitConfirmed(HitResult r)
        {
            hitLeft = r.Killed ? HitMarkerTime * 2.5f : HitMarkerTime;
            hitMarker.EnableInClassList("kill", r.Killed);
        }

        void OnPlayerDamaged(Hit hit, HitResult result)
        {
            damageFlash = Mathf.Clamp01(damageFlash + result.Dealt / 60f);
            // Angle of the incoming shot relative to where the camera looks, on the ground plane.
            var cam = player.Camera.transform;
            var from = -hit.Direction;
            var fwd = new Vector3(cam.forward.x, 0f, cam.forward.z);
            var dir = new Vector3(from.x, 0f, from.z);
            if (dir.sqrMagnitude < 0.01f) return;
            damageArc.style.rotate = new Rotate(Vector3.SignedAngle(fwd, dir, Vector3.up));
            damageLeft = DamageArcTime;
        }

        // ---------------------------------------------------------------- generated textures

        /// <summary>Radial alpha ramp, transparent centre to opaque edge; tinted red in USS.</summary>
        static Texture2D MakeVignette(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            for (var y = 0; y < size; y++)
            for (var x = 0; x < size; x++)
            {
                var dx = (x + 0.5f) / size * 2f - 1f;
                var dy = (y + 0.5f) / size * 2f - 1f;
                var a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 1.3f, Mathf.Sqrt(dx * dx + dy * dy)));
                px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        /// <summary>A period telescopic sight: round field of view, thin crosshair and a pointed post from below.</summary>
        static Texture2D MakeScope(int width, int size)
        {
            var tex = new Texture2D(width, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[width * size];
            var cx = width * 0.5f;
            var c = size * 0.5f;
            var radius = size * 0.47f;
            for (var y = 0; y < size; y++)
            for (var x = 0; x < width; x++)
            {
                float dx = x + 0.5f - cx, dy = y + 0.5f - c;
                var r = Mathf.Sqrt(dx * dx + dy * dy);
                var outside = Mathf.Clamp01((r - radius + 3f) / 6f);                 // soft lens edge
                var shade = Mathf.Clamp01((r - radius * 0.7f) / (radius * 0.3f)) * 0.55f; // dark ring inside the lens
                float line = 0f;
                var ax = Mathf.Abs(dx);
                var ay = Mathf.Abs(dy);
                if (ay < 1.2f && ax > size * 0.035f) line = 1f;                       // horizontal hairs
                if (ax < 1.2f && dy > size * 0.035f) line = 1f;                       // upper vertical hair
                if (dy < 0f && ax < Mathf.Lerp(1f, size * 0.012f, Mathf.Clamp01(-dy / (size * 0.1f)))) line = 1f; // post
                var a = Mathf.Max(outside, Mathf.Max(line, shade * shade));
                px[y * width + x] = new Color32(0, 0, 0, (byte)(Mathf.Clamp01(a) * 255));
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }
    }
}
