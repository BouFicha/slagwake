using UnityEngine;
using UnityEngine.SceneManagement;

namespace Slagwake
{
    /// <summary>Scene names and moving between them. One place, so menus and missions agree.</summary>
    public static class GameFlow
    {
        public const string Menu = "MainMenu";
        public static readonly string[] Missions = { "M1_Steelworks", "M2_RailDepot", "M3_HollowRidge" };
        public static readonly string[] MissionNames = { "Kessel Steelworks", "Brandt Rail Depot", "Hollow Ridge" };

        /// <summary>Set before loading the menu after the last mission, so it rolls the ending.</summary>
        public static bool ShowEnding { get; set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => ShowEnding = false;

        public static void LoadMenu()
        {
            GameTime.Paused = false;
            SceneManager.LoadScene(Menu);
        }

        public static void LoadMission(int index)
        {
            GameTime.Paused = false;
            if (index >= Missions.Length)
            {
                ShowEnding = true;
                SceneManager.LoadScene(Menu);
                return;
            }
            SceneManager.LoadScene(Missions[Mathf.Max(0, index)]);
        }

        public static void Retry()
        {
            GameTime.Paused = false;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }

    /// <summary>Unlocked missions, kept in PlayerPrefs.</summary>
    public static class GameProgress
    {
        const string Key = "sw.unlocked";

        /// <summary>How many missions can be started (at least the first).</summary>
        public static int Unlocked => Mathf.Clamp(PlayerPrefs.GetInt(Key, 1), 1, GameFlow.Missions.Length);

        public static void Unlock(int count)
        {
            if (count <= PlayerPrefs.GetInt(Key, 1)) return;
            PlayerPrefs.SetInt(Key, Mathf.Min(count, GameFlow.Missions.Length));
            PlayerPrefs.Save();
        }
    }

    /// <summary>Player settings, kept in PlayerPrefs and read where they're used.</summary>
    public static class GameSettings
    {
        public static float Sensitivity
        {
            get => PlayerPrefs.GetFloat("sw.sens", 1f);
            set => PlayerPrefs.SetFloat("sw.sens", Mathf.Clamp(value, 0.2f, 3f));
        }

        /// <summary>Horizontal field of view, degrees.</summary>
        public static float Fov
        {
            get => PlayerPrefs.GetFloat("sw.fov", 95f);
            set => PlayerPrefs.SetFloat("sw.fov", Mathf.Clamp(value, 70f, 110f));
        }

        public static float Volume
        {
            get => PlayerPrefs.GetFloat("sw.volume", 0.9f);
            set
            {
                PlayerPrefs.SetFloat("sw.volume", Mathf.Clamp01(value));
                AudioListener.volume = Mathf.Clamp01(value);
            }
        }

        public static bool InvertY
        {
            get => PlayerPrefs.GetInt("sw.invert", 0) == 1;
            set => PlayerPrefs.SetInt("sw.invert", value ? 1 : 0);
        }

        public static void Save() => PlayerPrefs.Save();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Apply() => AudioListener.volume = Volume;
    }
}
