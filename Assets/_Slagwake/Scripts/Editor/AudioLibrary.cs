using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Slagwake.Editor
{
    /// <summary>The game's sounds by name, from Assets/_Slagwake/Audio (made by tools/make_audio.py).</summary>
    internal sealed class AudioLibrary
    {
        const string Dir = BuildKit.Root + "/Audio";

        public AudioClip RifleShot, RifleBolt, PistolShot, CarbineShot, Reload, Empty, Land, Hurt, RadioClick, Explosion,
            WindLoop, FactoryLoop, MenuMusic, UseClick;
        public AudioClip[] Steps;

        static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Dir}/{name}.wav");

        public static AudioLibrary Load() => new AudioLibrary
        {
            RifleShot = Clip("rifle_shot"),
            RifleBolt = Clip("rifle_bolt"),
            PistolShot = Clip("pistol_shot"),
            CarbineShot = Clip("carbine_shot"),
            Reload = Clip("reload"),
            Empty = Clip("dry_fire"),
            Land = Clip("land"),
            Hurt = Clip("hurt"),
            RadioClick = Clip("radio_click"),
            Explosion = Clip("explosion"),
            WindLoop = Clip("wind_loop"),
            FactoryLoop = Clip("factory_loop"),
            MenuMusic = Clip("menu_music"),
            UseClick = Clip("use_click"),
            Steps = Directory.Exists(Dir)
                ? Directory.GetFiles(Dir, "step_*.wav").Select(f => AssetDatabase.LoadAssetAtPath<AudioClip>(f.Replace('\\', '/'))).Where(c => c).ToArray()
                : new AudioClip[0],
        };
    }
}
