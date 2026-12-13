using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace Slagwake
{
    /// <summary>Esc or Start in a mission: resume, restart, settings, main menu. Freezes time and the player.</summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class PauseMenu : MonoBehaviour
    {
        VisualElement root, panel, mainList, settingsPanel;
        bool open;
        int unfreezeAfter = -1;

        void OnEnable()
        {
            root = GetComponent<UIDocument>().rootVisualElement;
            panel = root.Q("pause-root");
            mainList = root.Q("pause-main");
            settingsPanel = root.Q("pause-settings");
            root.Q<Button>("btn-resume").clicked += Resume;
            root.Q<Button>("btn-restart").clicked += () => GameFlow.Retry();
            root.Q<Button>("btn-quit-menu").clicked += () => GameFlow.LoadMenu();
            root.Q<Button>("btn-pause-settings").clicked += () => ShowSettings(true);
            root.Q<Button>("btn-pause-back").clicked += () => ShowSettings(false);
            SettingsPanel.Fill(root.Q("settings-list"), () => { if (PlayerController.Current) PlayerController.Current.ApplySettings(); });
            var director = FindAnyObjectByType<MissionDirector>();
            root.Q<Label>("pause-mission").text = director ? director.missionTitle + "  ·  " + director.missionSub.ToUpperInvariant() : "";
        }

        void Update()
        {
            var player = PlayerController.Current;
            if (!player) return;
            if (unfreezeAfter >= 0 && Time.frameCount > unfreezeAfter)
            {
                player.Frozen = false; // a frame late, so the click that resumed doesn't also fire
                unfreezeAfter = -1;
            }
            var director = MissionDirector.Current;
            if (director && director.Over)
            {
                if (open) Close(player);
                return;
            }
            if (!player.Inputs.PausePressed) return;
            if (open) Resume();
            else Open(player);
        }

        void Open(PlayerController player)
        {
            open = true;
            GameTime.Paused = true;
            player.Frozen = true;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (HudController.Current) HudController.Current.SetVisible(false);
            panel.RemoveFromClassList("hidden");
            ShowSettings(false);
        }

        void Resume()
        {
            var player = PlayerController.Current;
            if (!open || !player) return;
            Close(player);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
            unfreezeAfter = Time.frameCount;
        }

        void Close(PlayerController player)
        {
            open = false;
            GameTime.Paused = false;
            if (HudController.Current) HudController.Current.SetVisible(true);
            panel.AddToClassList("hidden");
        }

        void ShowSettings(bool on)
        {
            mainList.EnableInClassList("hidden", on);
            settingsPanel.EnableInClassList("hidden", !on);
            (on ? settingsPanel : mainList).Q<Button>()?.Focus();
            if (on) settingsPanel.Q<Slider>()?.Focus();
        }
    }
}
