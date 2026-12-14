using UnityEngine;

namespace Slagwake
{
    /// <summary>Where the right hand is: on the grip, on the bolt knob, down at the ammo pouch, or thumbing a clip.</summary>
    public enum HandSpot { Grip, Bolt, Pouch, Clip }

    /// <summary>The rifle's stripper clip: put away, in the hand, or seated in the charger guide.</summary>
    public enum ClipState { None, InHand, Seated }

    /// <summary>
    /// Hand-timed weapon moves as poses over normalised time (0 to 1): working the bolt after a rifle shot, loading
    /// the rifle from a stripper clip, the pistol's magazine change and slide kick, lowering and raising on a switch.
    /// Plain functions of time, so the timing is testable and the gun's parts, the hand and the sounds always agree.
    /// </summary>
    public static class WeaponMoves
    {
        public struct Pose
        {
            /// <summary>Offset of the whole gun, metres, in the weapon holder's space.</summary>
            public Vector3 Position;
            /// <summary>Degrees: x tips the muzzle down, y turns it right, z rolls the top to the left.</summary>
            public Vector3 Euler;
            /// <summary>Bolt handle: 0 down (locked) to 1 up.</summary>
            public float BoltLift;
            /// <summary>Bolt travel: 0 home to 1 fully back.</summary>
            public float BoltBack;
            /// <summary>Pistol slide: 0 home to 1 back.</summary>
            public float Slide;
            /// <summary>Pistol magazine: 0 seated to 1 out of the grip.</summary>
            public float Magazine;
            /// <summary>The right hand moves from HandFrom to HandTo; HandBlend 0 to 1 along the way.</summary>
            public HandSpot HandFrom, HandTo;
            public float HandBlend;
            public ClipState Clip;
            /// <summary>The clip's rounds: 0 up in the clip to 1 pushed down into the magazine.</summary>
            public float RoundsDown;
        }

        public static Pose Rest => default;

        // events on each timeline, as fractions of it: sounds play and cases fly when the time passes them
        public const float BoltOpenAt = 0.13f, BoltEjectAt = 0.40f, BoltCloseAt = 0.49f;
        public const float LoadOpenAt = 0.07f, LoadEjectAt = 0.18f, LoadClipAt = 0.5f, LoadCloseAt = 0.7f;
        public const float MagOutAt = 0.2f, MagInAt = 0.54f, SlideReleaseAt = 0.72f;

        /// <summary>Eased 0 to 1 over [a, b].</summary>
        public static float Seg(float t, float a, float b)
        {
            var x = Mathf.Clamp01((t - a) / (b - a));
            return x * x * (3f - 2f * x);
        }

        /// <summary>A short bump centred on c: the jolt when a part slams home.</summary>
        static float Bump(float t, float c, float w)
        {
            var x = (t - c) / w;
            return Mathf.Exp(-x * x);
        }

        /// <summary>True once when the time steps past at.</summary>
        public static bool Crossed(float before, float now, float at) => before < at && now >= at;

        static readonly (float time, HandSpot spot)[] BoltHand =
            { (0f, HandSpot.Grip), (BoltOpenAt, HandSpot.Bolt), (0.8f, HandSpot.Bolt), (0.95f, HandSpot.Grip) };

        static readonly (float time, HandSpot spot)[] LoadHand =
        {
            (0f, HandSpot.Grip), (LoadOpenAt, HandSpot.Bolt), (0.22f, HandSpot.Bolt), (0.34f, HandSpot.Pouch),
            (0.4f, HandSpot.Pouch), (LoadClipAt, HandSpot.Clip), (0.64f, HandSpot.Clip), (LoadCloseAt, HandSpot.Bolt),
            (0.84f, HandSpot.Bolt), (0.95f, HandSpot.Grip),
        };

        /// <summary>The hand's leg of the journey at time t: hold where two keys agree, else ease between them.</summary>
        static void Hand(ref Pose p, float t, (float time, HandSpot spot)[] keys)
        {
            var i = 0;
            while (i < keys.Length - 2 && t >= keys[i + 1].time) i++;
            p.HandFrom = keys[i].spot;
            p.HandTo = keys[i + 1].spot;
            p.HandBlend = p.HandFrom == p.HandTo ? 0f : Seg(t, keys[i].time, keys[i + 1].time);
        }

        /// <summary>After a shot: hand to the knob, handle up, bolt back (the case flies), forward, handle down, hand home.</summary>
        public static Pose BoltCycle(float t)
        {
            var hold = Seg(t, 0f, 0.16f) - Seg(t, 0.8f, 1f);
            var p = new Pose
            {
                Position = new Vector3(-0.015f, -0.005f, 0.015f) * hold + new Vector3(0f, 0f, -0.006f) * Bump(t, 0.43f, 0.03f),
                Euler = new Vector3(-2f, -5f, 20f) * hold + new Vector3(1.5f, 0f, 0f) * Bump(t, 0.78f, 0.03f),
                BoltLift = Seg(t, BoltOpenAt, 0.26f) - Seg(t, 0.66f, 0.78f),
                BoltBack = Seg(t, 0.26f, 0.43f) - Seg(t, BoltCloseAt, 0.64f),
            };
            Hand(ref p, t, BoltHand);
            return p;
        }

        /// <summary>Reload: tilt the rifle, open the bolt, fetch a clip, seat it, thumb the five rounds down, close.</summary>
        public static Pose RifleReload(float t)
        {
            var tilt = Seg(t, 0f, 0.14f) - Seg(t, 0.84f, 1f);
            var p = new Pose
            {
                Position = new Vector3(-0.03f, 0f, 0.02f) * tilt + new Vector3(0f, -0.006f, 0f) * Bump(t, 0.6f, 0.04f),
                Euler = new Vector3(-6f, -10f, 30f) * tilt + new Vector3(2f, 0f, 0f) * Bump(t, 0.6f, 0.04f)
                        + new Vector3(2f, 0f, 0f) * Bump(t, 0.82f, 0.025f),
                BoltLift = Seg(t, LoadOpenAt, 0.12f) - Seg(t, 0.79f, 0.84f),
                BoltBack = Seg(t, 0.12f, 0.2f) - Seg(t, LoadCloseAt, 0.78f),
                Clip = t >= 0.36f && t < LoadClipAt ? ClipState.InHand : t >= LoadClipAt && t < LoadCloseAt ? ClipState.Seated : ClipState.None,
                RoundsDown = Seg(t, 0.53f, 0.63f),
            };
            Hand(ref p, t, LoadHand);
            return p;
        }

        /// <summary>Magazine change: turn the grip in, old magazine out, new one shoved home, slide released.</summary>
        public static Pose PistolReload(float t)
        {
            var tilt = Seg(t, 0f, 0.16f) - Seg(t, 0.82f, 1f);
            return new Pose
            {
                Position = new Vector3(0.02f, -0.045f, 0f) * tilt
                           + new Vector3(0f, -0.012f, 0f) * Bump(t, MagOutAt + 0.04f, 0.03f)
                           + new Vector3(0f, 0.014f, 0f) * Bump(t, MagInAt + 0.02f, 0.025f)
                           + new Vector3(0f, 0f, -0.012f) * Bump(t, SlideReleaseAt + 0.02f, 0.02f),
                Euler = new Vector3(-8f, 10f, -32f) * tilt + new Vector3(-4f, 0f, 0f) * Bump(t, MagInAt + 0.02f, 0.025f)
                        + new Vector3(3f, 0f, 0f) * Bump(t, SlideReleaseAt + 0.02f, 0.02f),
                Magazine = Seg(t, MagOutAt, 0.3f) - Seg(t, 0.44f, MagInAt),
            };
        }

        /// <summary>The pistol's slide after a shot: snaps back, rides forward.</summary>
        public static float SlideKick(float t) => t < 0.3f ? Seg(t, 0f, 0.3f) : 1f - Seg(t, 0.3f, 1f);

        /// <summary>Switching away: the gun drops out of frame with a turn. Raising plays it backwards.</summary>
        public static Pose Lower(float t)
        {
            var d = Seg(t, 0f, 1f);
            return new Pose { Position = new Vector3(0.02f, -0.24f, -0.05f) * d, Euler = new Vector3(40f, 8f, -18f) * d };
        }
    }
}
