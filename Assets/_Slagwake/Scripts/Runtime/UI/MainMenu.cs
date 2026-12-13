using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace Slagwake
{
    /// <summary>
    /// The front end: the intro crawl (first launch of a session), the title and main list, mission select,
    /// settings and credits; after the last mission, the ending and the credits.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MainMenu : MonoBehaviour
    {
        [SerializeField] AudioSource ui;
        [SerializeField] AudioClip clickClip;
        [TextArea(10, 40)] public string credits = "";

        static readonly string[] Intro =
        {
            "Varnhal, 1951.",
            "Six years of peace. Then, in one night, the Ash Legion took the Kessel valley and its steelworks.",
            "They burn slag into ash, a poison that drifts on the wind, and they are loading it into shells.",
            "The army sent one recon section up the valley ahead of the main force.",
            "Operation Slagwake. By morning, one man is left.",
        };

        static readonly string[] Ending =
        {
            "Hollow Ridge, 07:40.",
            "The guns on the ridge are silent. The ash cars stand on a dead-end spur at Brandt. The Kessel furnace is cold.",
            "The sun comes up over a clean valley.",
            "\"Kessel is ours. Come home, Elias.\"",
        };

        static readonly string[] When = { "NIGHT  ·  02:10", "DUSK  ·  16:40", "DAWN  ·  06:50" };

        static readonly string[] Brief =
        {
            "Your section is gone. Get through the wire, take the ash manifest from the shipping office and set a charge on the furnace's gas main.",
            "The ash train loads at the last depot before the pass. Take the signal tower, throw the points onto the dead-end spur and hold the yard.",
            "Veil's battery sits on the crest around the old observatory. Climb through the pines, destroy the guns and stop the fire order.",
        };

        static bool introSeen;

        VisualElement root, shade, main, missions, settings, creditsScreen, crawl, fade, current;
        Label crawlLine;
        string[] lines;
        int lineIndex;
        float lineLeft, lineLength;
        bool crawling, leaving;
        Action afterCrawl;

        void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            shade = root.Q("shade");
            main = root.Q("main");
            missions = root.Q("missions");
            settings = root.Q("settings");
            creditsScreen = root.Q("credits");
            crawl = root.Q("crawl");
            crawlLine = root.Q<Label>("crawl-line");
            fade = root.Q("fade");
            root.Q<Label>("credits-text").text = credits;

            var unlocked = GameProgress.Unlocked;
            var go = root.Q<Button>("btn-continue");
            go.text = unlocked > 1 ? $"CONTINUE  ·  {GameFlow.MissionNames[unlocked - 1].ToUpperInvariant()}" : "NEW CAMPAIGN";
            go.clicked += () => Leave(() => GameFlow.LoadMission(unlocked - 1));
            root.Q<Button>("btn-missions").clicked += () => Show(missions);
            root.Q<Button>("btn-settings").clicked += () => Show(settings);
            root.Q<Button>("btn-credits").clicked += () => Show(creditsScreen);
            root.Q<Button>("btn-quit").clicked += () => Leave(Application.Quit);
            foreach (var back in new[] { "btn-missions-back", "btn-settings-back", "btn-credits-back" })
                root.Q<Button>(back).clicked += () => Show(main);
            root.RegisterCallback<ClickEvent>(_ => { if (ui && clickClip) ui.PlayOneShot(clickClip, 0.5f); }, TrickleDown.TrickleDown);

            var list = root.Q("mission-list");
            list.Clear();
            for (var i = 0; i < GameFlow.Missions.Length; i++)
            {
                var index = i;
                var open = i < unlocked;
                var card = new Button(() => { if (open) Leave(() => GameFlow.LoadMission(index)); });
                card.AddToClassList("mission-card");
                if (!open) card.AddToClassList("locked");
                card.Add(Text($"0{i + 1}", "mission-num"));
                card.Add(Text(GameFlow.MissionNames[i].ToUpperInvariant(), "mission-name"));
                card.Add(Text(When[i], "mission-when"));
                card.Add(Text(open ? Brief[i] : "Complete the previous mission to unlock.", "mission-brief"));
                card.Add(Text(open ? "START" : "LOCKED", "mission-status"));
                list.Add(card);
            }
            SettingsPanel.Fill(root.Q("settings-list"), null);

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            GameTime.Paused = false;
        }

        static Label Text(string text, string cls)
        {
            var l = new Label(text);
            l.AddToClassList(cls);
            return l;
        }

        void Start()
        {
            root.schedule.Execute(() => fade.AddToClassList("clear")).ExecuteLater(150);
            if (GameFlow.ShowEnding)
            {
                GameFlow.ShowEnding = false;
                Crawl(Ending, 6.5f, () => Show(creditsScreen));
            }
            else if (!introSeen && !Application.isBatchMode)
            {
                introSeen = true;
                Crawl(Intro, 5.6f, () => Show(main));
            }
            else Show(main);
        }

        void Show(VisualElement screen)
        {
            foreach (var s in new[] { main, missions, settings, creditsScreen, crawl }) s.AddToClassList("hidden");
            screen.RemoveFromClassList("hidden");
            shade.EnableInClassList("hidden", screen == crawl);
            current = screen;
            screen.Q<Button>()?.Focus();
        }

        void Crawl(string[] text, float seconds, Action done)
        {
            lines = text;
            lineLength = seconds;
            lineIndex = -1;
            afterCrawl = done;
            crawling = true;
            Show(crawl);
            NextLine();
        }

        void NextLine()
        {
            lineIndex++;
            if (lineIndex >= lines.Length)
            {
                EndCrawl();
                return;
            }
            crawlLine.text = lines[lineIndex];
            crawlLine.AddToClassList("shown");
            lineLeft = lineLength;
        }

        void EndCrawl()
        {
            crawling = false;
            crawlLine.RemoveFromClassList("shown");
            afterCrawl?.Invoke();
        }

        void Update()
        {
            if (leaving) return;
            if (crawling)
            {
                lineLeft -= Time.unscaledDeltaTime;
                if (lineLeft < 1.2f) crawlLine.RemoveFromClassList("shown");
                if (lineLeft <= 0f) NextLine();
                if (Skip()) EndCrawl();
                return;
            }
            var back = Keyboard.current?.escapeKey.wasPressedThisFrame == true || Gamepad.current?.buttonEast.wasPressedThisFrame == true;
            if (back && current != main) Show(main);
        }

        static bool Skip() =>
            Keyboard.current?.anyKey.wasPressedThisFrame == true || Mouse.current?.leftButton.wasPressedThisFrame == true
            || Gamepad.current?.buttonSouth.wasPressedThisFrame == true || Gamepad.current?.startButton.wasPressedThisFrame == true;

        void Leave(Action then)
        {
            if (leaving) return;
            leaving = true;
            fade.RemoveFromClassList("clear");
            root.schedule.Execute(then).ExecuteLater(950);
        }
    }
}
