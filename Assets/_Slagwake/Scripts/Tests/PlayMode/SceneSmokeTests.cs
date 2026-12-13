using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Slagwake.Tests
{
    /// <summary>Every built scene loads and runs for a few seconds without logging an error or exception.</summary>
    public class SceneSmokeTests
    {
        static IEnumerable<string> Scenes() => new[] { GameFlow.Menu }.Concat(GameFlow.Missions);

        [UnityTest]
        public IEnumerator LoadsAndRuns([ValueSource(nameof(Scenes))] string scene)
        {
            if (!Application.CanStreamedLevelBeLoaded(scene)) Assert.Ignore($"{scene} is not built: run Slagwake.Editor.Batch.BuildMaps");
            SceneManager.LoadScene(scene);
            yield return null;
            Assert.AreEqual(scene, SceneManager.GetActiveScene().name);
            for (var t = Time.realtimeSinceStartup; Time.realtimeSinceStartup - t < 4f;) yield return null;
            if (scene == GameFlow.Menu) yield break;
            var player = Object.FindAnyObjectByType<PlayerController>();
            Assert.IsNotNull(player, "player");
            var p = player.transform.position;
            var terrain = Terrain.activeTerrain;
            var ground = terrain.SampleHeight(p) + terrain.transform.position.y;
            Assert.Greater(p.y, ground - 0.5f, $"player fell through the ground: at {p}, ground {ground:0.0}");
            Assert.IsNotNull(MissionDirector.Current, "mission director");
            Assert.IsFalse(MissionDirector.Current.Over, "mission ended on its own");
        }
    }
}
