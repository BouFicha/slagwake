using System;
using System.Collections.Generic;
using UnityEngine;

namespace Slagwake
{
    /// <summary>
    /// Runs one mission: title card, radio, objectives in order, then MISSION COMPLETE (saves progress, moves on)
    /// or MISSION FAILED (retry or menu).
    /// </summary>
    public sealed class MissionDirector : MonoBehaviour
    {
        [SerializeField] HudController hud;
        [Tooltip("0 = Kessel Steelworks, 1 = Brandt Rail Depot, 2 = Hollow Ridge.")]
        public int missionIndex;
        public string missionTitle = "Mission";
        [Tooltip("Place, date and time on the title card.")]
        public string missionSub = "";
        public RadioLine[] intro = Array.Empty<RadioLine>();
        public Objective[] objectives = Array.Empty<Objective>();
        public RadioLine[] outro = Array.Empty<RadioLine>();
        public float completeDelay = 9f;
        [SerializeField] AudioSource radio;
        [SerializeField] AudioClip radioClick;

        public static MissionDirector Current { get; private set; }
        public Objective Objective => index >= 0 && index < objectives.Length ? objectives[index] : null;
        public bool Over { get; private set; }
        public bool Won { get; private set; }
        public int Kills { get; private set; }
        public event Action<bool> Finished;

        readonly Queue<RadioLine> radioQueue = new Queue<RadioLine>();
        PlayerController player;
        Health playerHealth;
        float radioWait, started, endAt = -1f;
        int index = -1;

        void OnEnable() => Current = this;

        void OnDisable()
        {
            if (Current == this) Current = null;
            Enemy.AnyDied -= OnEnemyDied;
        }

        void Start()
        {
            player = PlayerController.Current;
            playerHealth = player.GetComponent<Health>();
            playerHealth.Died += OnPlayerDied;
            Enemy.AnyDied += OnEnemyDied;
            started = Time.time;
            hud.ShowTitle(missionTitle, missionSub, 7f);
            Queue(intro, 2.5f);
            Advance();
        }

        void OnEnemyDied(Enemy _) => Kills++;

        void Update()
        {
            PlayRadio(Time.deltaTime);
            if (Over)
            {
                if (endAt > 0f && Time.unscaledTime >= endAt) AfterEnd();
                return;
            }
            var o = Objective;
            if (o == null) return;
            if (o.Tick(player, Time.deltaTime))
            {
                o.End();
                Queue(o.onDone, 0.4f);
                Advance();
            }
            else hud.SetObjective(o.Status, o.Marker);
        }

        void Advance()
        {
            index++;
            var o = Objective;
            if (o == null)
            {
                Complete();
                return;
            }
            o.Begin();
            Queue(o.onStart, 0.8f);
            hud.SetObjective(o.Status, o.Marker);
        }

        void Complete()
        {
            Over = Won = true;
            hud.SetObjective(null, null);
            Queue(outro, 0.5f);
            GameProgress.Unlock(missionIndex + 1);
            var t = Mathf.FloorToInt(Time.time - started);
            hud.ShowBanner("MISSION COMPLETE", $"{missionTitle}   ·   {Kills} enemies down   ·   {t / 60}:{t % 60:00}", 0f, false);
            endAt = Time.unscaledTime + completeDelay;
            Finished?.Invoke(true);
        }

        void OnPlayerDied(Hit _)
        {
            if (Over) return;
            Over = true;
            player.Frozen = true;
            hud.SetObjective(null, null);
            hud.ShowBanner("MISSION FAILED", "Press Fire to try again   ·   Esc for the main menu", 0f, true);
            endAt = Time.unscaledTime + 1.5f;
            Finished?.Invoke(false);
        }

        void AfterEnd()
        {
            if (Won)
            {
                endAt = -1f;
                GameFlow.LoadMission(missionIndex + 1); // past the last mission this goes to the ending
                return;
            }
            var input = player.Inputs;
            if (input.FirePressed || input.JumpPressed) GameFlow.Retry();
            else if (input.PausePressed) GameFlow.LoadMenu();
        }

        // ---------------------------------------------------------------- radio

        void Queue(RadioLine[] lines, float firstDelay)
        {
            for (var i = 0; i < lines.Length; i++)
            {
                var l = lines[i];
                if (i == 0) l.delay = Mathf.Max(l.delay, firstDelay);
                radioQueue.Enqueue(l);
            }
        }

        void PlayRadio(float dt)
        {
            if (radioWait > 0f)
            {
                radioWait -= dt;
                return;
            }
            if (radioQueue.Count == 0) return;
            var line = radioQueue.Peek();
            if (line.delay > 0f)
            {
                line.delay -= dt;
                radioQueue.Dequeue();
                var rest = radioQueue.ToArray();
                radioQueue.Clear();
                radioQueue.Enqueue(line);
                foreach (var r in rest) radioQueue.Enqueue(r);
                return;
            }
            radioQueue.Dequeue();
            var seconds = Mathf.Clamp(1.6f + line.text.Length * 0.055f, 2.5f, 9f);
            hud.ShowSubtitle(line.speaker, line.text, seconds);
            if (radio && radioClick) radio.PlayOneShot(radioClick);
            radioWait = seconds + 0.3f;
        }
    }
}
