using UnityEngine;

namespace Slagwake
{
    /// <summary>Look at something within reach and hold Interact: take a document, set a charge, throw the points.</summary>
    public sealed class UseObjective : Objective
    {
        public string prompt = "Hold E";
        public float holdSeconds = 2f;
        public float reach = 2.6f;
        public AudioClip useClip;

        float held;

        public override ObjectiveKind Kind => ObjectiveKind.Use;
        public float Progress01 => holdSeconds > 0f ? held / holdSeconds : 1f;

        public override bool Tick(PlayerController player, float dt)
        {
            var cam = player.Camera.transform;
            var to = Marker.position - cam.position;
            var inReach = to.magnitude <= reach && Vector3.Angle(cam.forward, to) < 28f;
            if (!inReach)
            {
                held = 0f;
                return false;
            }
            if (player.Inputs.InteractHeld && !player.Frozen) held += dt;
            else held = Mathf.Max(0f, held - dt * 2f);
            if (HudController.Current) HudController.Current.ShowPrompt(prompt, Progress01);
            if (held < holdSeconds) return false;
            if (useClip) AudioSource.PlayClipAtPoint(useClip, Marker.position);
            return true;
        }
    }
}
