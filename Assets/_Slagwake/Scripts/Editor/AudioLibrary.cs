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

        public AudioClip RifleShot, BoltOpen, BoltClose, ClipLoad, PistolShot, MagOut, MagIn, SlideRelease, CarbineShot,
            Empty, Land, Hurt, RadioClick, Explosion, WindLoop, FactoryLoop, MenuMusic, UseClick;
        public AudioClip[] Steps, Tinks;

        static AudioClip Clip(string name) => AssetDatabase.LoadAssetAtPath<AudioClip>($"{Dir}/{name}.wav");

        public static AudioLibrary Load() => new AudioLibrary
        {
            RifleShot = Clip("rifle_shot"),
            BoltOpen = Clip("bolt_open"),
            BoltClose = Clip("bolt_close"),
            ClipLoad = Clip("clip_load"),
            PistolShot = Clip("pistol_shot"),
            MagOut = Clip("mag_out"),
            MagIn = Clip("mag_in"),
            SlideRelease = Clip("slide_release"),
            CarbineShot = Clip("carbine_shot"),
            Empty = Clip("dry_fire"),
            Land = Clip("land"),
            Hurt = Clip("hurt"),
            RadioClick = Clip("radio_click"),
            Explosion = Clip("explosion"),
            WindLoop = Clip("wind_loop"),
            FactoryLoop = Clip("factory_loop"),
            MenuMusic = Clip("menu_music"),
            UseClick = Clip("use_click"),
            Steps = Many("step_"),
            Tinks = Many("shell_"),
        };

        static AudioClip[] Many(string prefix) => Directory.Exists(Dir)
            ? Directory.GetFiles(Dir, prefix + "*.wav").Select(f => AssetDatabase.LoadAssetAtPath<AudioClip>(f.Replace('\\', '/'))).Where(c => c).ToArray()
            : new AudioClip[0];
    }
}
