using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Slagwake
{
    /// <summary>
    /// Command-line dev switches for builds:
    ///   -sw-autopilot              the Autopilot plays
    ///   -sw-capture &lt;dir&gt;          write every frame as JPG at a fixed frame rate (smooth video at any speed)
    ///   -sw-fps &lt;n&gt; -sw-seconds &lt;n&gt;  capture rate and length, then quit
    ///   -sw-mission &lt;n&gt;          start in mission n (1 to 3; 4 rolls the ending) instead of the menu
    ///   -sw-showcase               scripted hands work the weapons on the spot (Showcase)
    ///   -sw-nohud                  hide the HUD (clean footage)
    /// </summary>
    public sealed class DevBoot : MonoBehaviour
    {
        string captureDir;
        int fps = 30, frames, maxFrames;
        bool noHud;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var args = Environment.GetCommandLineArgs();
            var autopilot = Array.IndexOf(args, "-sw-autopilot") >= 0;
            var showcase = Array.IndexOf(args, "-sw-showcase") >= 0;
            var noHud = Array.IndexOf(args, "-sw-nohud") >= 0;
            var capture = Arg(args, "-sw-capture");
            if (int.TryParse(Arg(args, "-sw-mission"), out var mission)) GameFlow.LoadMission(mission - 1);
            if (!autopilot && !showcase && !noHud && capture == null) return;

            var go = new GameObject("DevBoot");
            DontDestroyOnLoad(go);
            if (autopilot) go.AddComponent<Autopilot>();
            else if (showcase) go.AddComponent<Showcase>();
            var boot = go.AddComponent<DevBoot>();
            boot.noHud = noHud;
            if (capture == null) return;
            boot.captureDir = capture;
            boot.fps = int.TryParse(Arg(args, "-sw-fps"), out var f) ? f : 30;
            boot.maxFrames = (int.TryParse(Arg(args, "-sw-seconds"), out var s) ? s : 30) * boot.fps;
            Directory.CreateDirectory(capture);
            Time.captureFramerate = boot.fps; // game time advances exactly 1/fps per frame
            boot.StartCoroutine(boot.Capture());
        }

        static string Arg(string[] args, string name)
        {
            var i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }

        void LateUpdate()
        {
            if (noHud) foreach (var hud in FindObjectsByType<HudController>(FindObjectsSortMode.None)) hud.SetClean(true);
        }

        IEnumerator Capture()
        {
            var end = new WaitForEndOfFrame();
            while (frames < maxFrames)
            {
                yield return end;
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(Path.Combine(captureDir, $"f_{frames:00000}.jpg"), tex.EncodeToJPG(92));
                Destroy(tex);
                frames++;
            }
            Application.Quit();
        }
    }
}
