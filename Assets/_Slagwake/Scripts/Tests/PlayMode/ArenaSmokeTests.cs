using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace Slagwake.Tests
{
    /// <summary>Loads the real greybox arena and checks the run loop end to end.</summary>
    public class ArenaSmokeTests
    {
        [UnitySetUp]
        public IEnumerator LoadArena()
        {
            SceneManager.LoadScene("Arena_Greybox");
            yield return null;
            yield return null;
            Assert.IsNotNull(PlayerController.Current, "player spawned");
        }

        static VisualElement Hud => Object.FindFirstObjectByType<UIDocument>().rootVisualElement;

        [UnityTest]
        public IEnumerator PlayerDeath_ShowsFrameLost()
        {
            PlayerController.Current.GetComponent<Health>().TakeHit(new Hit { Damage = 1000f, Direction = Vector3.forward });
            yield return null;
            Assert.IsFalse(Hud.Q("banner").ClassListContains("hidden"), "banner visible");
            Assert.AreEqual("FRAME LOST", Hud.Q<Label>("banner-title").text);
        }

        [UnityTest]
        public IEnumerator DeathInMolten_ShowsFrameLost()
        {
            var player = PlayerController.Current;
            player.GetComponent<CharacterController>().enabled = false;
            player.transform.position = new Vector3(0f, -0.55f, 4f); // inside the trench
            player.GetComponent<CharacterController>().enabled = true;
            var health = player.GetComponent<Health>();
            for (var t = 0f; t < 6f && !health.Pool.Dead; t += Time.deltaTime) yield return null;
            Assert.IsTrue(health.Pool.Dead, "molten kills");
            yield return null;
            Assert.AreEqual("FRAME LOST", Hud.Q<Label>("banner-title").text);
            Assert.IsFalse(Hud.Q("banner").ClassListContains("hidden"));
        }

        [UnityTest]
        public IEnumerator FrameLost_IsNotReplacedByALaterWaveBanner()
        {
            PlayerController.Current.GetComponent<Health>().TakeHit(new Hit { Damage = 1000f, Direction = Vector3.forward });
            yield return null;
            Object.FindFirstObjectByType<HudController>().ShowBanner("WAVE 2", "", 0.2f, false);
            var end = Time.realtimeSinceStartup + 0.5f;
            while (Time.realtimeSinceStartup < end) yield return null;
            Assert.AreEqual("FRAME LOST", Hud.Q<Label>("banner-title").text);
            Assert.IsFalse(Hud.Q("banner").ClassListContains("hidden"));
        }

        [UnityTest]
        public IEnumerator PlayerDeath_StopsTheWaves()
        {
            var spawner = Object.FindFirstObjectByType<WaveSpawner>();
            PlayerController.Current.GetComponent<Health>().TakeHit(new Hit { Damage = 1000f, Direction = Vector3.forward });
            yield return null;
            Assert.IsFalse(spawner.enabled, "no new waves after the run ends");
        }

        [UnityTest]
        public IEnumerator FirstWave_Spawns()
        {
            var spawner = Object.FindFirstObjectByType<WaveSpawner>();
            for (var t = 0f; t < 5f && spawner.Alive == 0; t += Time.deltaTime) yield return null;
            Assert.Greater(spawner.Alive, 0);
        }
    }
}
