using UnityEngine;
using UnityEngine.SceneManagement;

namespace Slagwake
{
    /// <summary>
    /// M1 run loop: fight the arena, die or clear it, press Fire to go again.
    /// shortcut: restarting reloads the scene; the real run (arena chain, rewards) replaces this in M2.
    /// </summary>
    public sealed class RunDirector : MonoBehaviour
    {
        [SerializeField] HudController hud;
        [SerializeField] float restartDelay = 1f;

        PlayerController player;
        HitscanWeapon weapon;
        WaveSpawner spawner;
        float startTime, endTime, restartAt = -1f;
        int kills;
        bool over;

        void Start()
        {
            player = PlayerController.Current;
            weapon = player.GetComponentInChildren<HitscanWeapon>();
            player.GetComponent<Health>().Died += OnPlayerDied;
            spawner = FindFirstObjectByType<WaveSpawner>();
            if (spawner) spawner.Cleared += OnCleared;
            Enemy.AnyDied += OnEnemyDied;
            startTime = Time.time;
        }

        void OnDestroy() => Enemy.AnyDied -= OnEnemyDied;

        void OnEnemyDied(Enemy _) => kills++;

        void OnPlayerDied(Hit _)
        {
            End();
            player.enabled = false;
            if (weapon) weapon.enabled = false;
            hud.ShowBanner("FRAME LOST", Summary(), 0f, danger: true);
        }

        void OnCleared()
        {
            End();
            hud.ShowBanner("ARENA CLEARED", Summary(), 0f, danger: false);
        }

        void End()
        {
            if (over) return;
            over = true;
            if (spawner) spawner.enabled = false; // the run is over: no new waves (or wave banners) after this
            endTime = Time.time;
            restartAt = Time.unscaledTime + restartDelay;
        }

        string Summary()
        {
            var t = Mathf.FloorToInt(endTime - startTime);
            return $"{kills} kills   ·   {t / 60}:{t % 60:00}   ·   press Fire to run it again";
        }

        void Update()
        {
            if (!over || Time.unscaledTime < restartAt) return;
            var input = player.Inputs;
            if (input.FirePressed || input.JumpPressed)
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }
}
