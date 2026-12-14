using UnityEngine;

namespace Slagwake
{
    /// <summary>
    /// The moving parts of a gun in hand and the right arm that works them, posed from a WeaponMoves.Pose each frame:
    /// bolt (turn and travel), slide, magazine, stripper clip, and the hand carried by two-bone IK between the grip,
    /// the bolt knob, the ammo pouch and the clip. Everything is optional; the builder fills in what the gun has.
    /// </summary>
    public sealed class WeaponRig : MonoBehaviour
    {
        [Header("Bolt: turns about and slides along its axis (local to the pivot's parent, toward the muzzle)")]
        [SerializeField] Transform boltPivot;
        [SerializeField] Vector3 boltAxis = Vector3.forward;
        [SerializeField] float boltLiftDegrees = 80f;
        [SerializeField] float boltTravel = 0.075f;

        [Header("Slide and magazine: offsets at full travel, local to their parents")]
        [SerializeField] Transform slide;
        [SerializeField] Vector3 slideBack;
        [SerializeField] Transform magazine;
        [SerializeField] Vector3 magazineOut;

        [Header("Stripper clip: its own pose is the seated one; the rounds push down by roundsTravel (clip space)")]
        [SerializeField] Transform clip;
        [SerializeField] Transform rounds;
        [SerializeField] Vector3 roundsTravel;

        [Header("Right arm and where the hand goes (each spot is the hand bone's pose there)")]
        [SerializeField] Transform upperArm;
        [SerializeField] Transform foreArm;
        [SerializeField] Transform hand;
        [SerializeField] Transform boltSpot;
        [SerializeField] Transform pouchSpot;
        [SerializeField] Transform clipSpot;
        [Tooltip("The hand swings out this far (weapon space) between spots, so it doesn't pass through the stock.")]
        [SerializeField] Vector3 handArc = new Vector3(0.05f, -0.02f, -0.03f);
        [Tooltip("Where the elbow points from the shoulder (holder space): down and a little out, so the forearm rises"
                 + " from below the frame instead of crossing it.")]
        [SerializeField] Vector3 elbowPole = new Vector3(0.18f, -0.5f, 0.05f);
        [Tooltip("The shoulder comes forward (the body leans in) so the arm never reaches past this share of its length:"
                 + " a bent arm keeps the forearm low instead of a straight sleeve across the view.")]
        [SerializeField] float maxReach = 0.95f;

        Vector3 boltRestPos, slideRest, magazineRest, roundsRest, gripPos, clipInHandPos, clipSeatPos, shoulderRest;
        Quaternion boltRestRot, upperRest, foreRest, handRest, gripRot, clipInHandRot, clipSeatRot;
        Vector3 poleLocal;
        bool ready;

        void Awake() => Capture();

        void Capture()
        {
            if (ready) return;
            ready = true;
            if (boltPivot) { boltRestPos = boltPivot.localPosition; boltRestRot = boltPivot.localRotation; }
            if (slide) slideRest = slide.localPosition;
            if (magazine) magazineRest = magazine.localPosition;
            if (rounds) roundsRest = rounds.localPosition;
            if (clip)
            {
                clipSeatPos = clip.localPosition;
                clipSeatRot = clip.localRotation;
            }
            if (!hand) return;
            upperRest = upperArm.localRotation;
            shoulderRest = upperArm.localPosition;
            foreRest = foreArm.localRotation;
            handRest = hand.localRotation;
            gripPos = transform.InverseTransformPoint(hand.position);
            gripRot = Quaternion.Inverse(transform.rotation) * hand.rotation;
            // the elbow keeps bending the way it does in the baked pose
            var holder = transform.parent ? transform.parent : transform;
            poleLocal = transform.InverseTransformPoint(upperArm.position + holder.TransformVector(elbowPole));
            if (clip && clipSpot)
            {
                // carried in the hand exactly as it will sit once the hand reaches the clip spot
                clipInHandPos = Quaternion.Inverse(clipSpot.rotation) * (clip.position - clipSpot.position);
                clipInHandRot = Quaternion.Inverse(clipSpot.rotation) * clip.rotation;
                clip.gameObject.SetActive(false);
            }
        }

        public void Apply(in WeaponMoves.Pose p)
        {
            Capture();
            if (boltPivot)
            {
                boltPivot.localPosition = boltRestPos - boltAxis * (boltTravel * p.BoltBack);
                boltPivot.localRotation = Quaternion.AngleAxis(boltLiftDegrees * p.BoltLift, boltAxis) * boltRestRot;
            }
            if (slide) slide.localPosition = slideRest + slideBack * p.Slide;
            if (magazine)
            {
                magazine.localPosition = magazineRest + magazineOut * p.Magazine;
                magazine.gameObject.SetActive(p.Magazine < 0.98f);
            }
            if (rounds) rounds.localPosition = roundsRest + roundsTravel * p.RoundsDown;
            if (clip)
            {
                // seated first: the hand reaches for the clip's top round wherever the clip is going to sit
                clip.gameObject.SetActive(p.Clip != ClipState.None);
                clip.localPosition = clipSeatPos;
                clip.localRotation = clipSeatRot;
            }

            if (!hand) return;
            upperArm.localRotation = upperRest;
            upperArm.localPosition = shoulderRest;
            foreArm.localRotation = foreRest;
            hand.localRotation = handRest;
            Spot(p.HandFrom, out var fromPos, out var fromRot);
            Spot(p.HandTo, out var toPos, out var toRot);
            var arc = Mathf.Sin(Mathf.PI * p.HandBlend);
            var targetPos = Vector3.Lerp(fromPos, toPos, p.HandBlend) + transform.TransformVector(handArc) * arc;
            var targetRot = Quaternion.Slerp(fromRot, toRot, p.HandBlend);
            if (p.HandFrom != HandSpot.Grip || p.HandTo != HandSpot.Grip)
            {
                var length = (foreArm.position - upperArm.position).magnitude + (hand.position - foreArm.position).magnitude;
                var reach = targetPos - upperArm.position;
                var lean = reach.magnitude - maxReach * length;
                if (lean > 0f) upperArm.position += reach.normalized * lean;
                ArmIK.Solve(upperArm.position, foreArm.position, hand.position, targetPos, transform.TransformPoint(poleLocal),
                    out var upper, out var lower);
                upperArm.rotation = upper * upperArm.rotation;
                foreArm.rotation = lower * foreArm.rotation;
                hand.rotation = targetRot;
            }

            if (clip && p.Clip == ClipState.InHand)
            {
                clip.position = hand.position + hand.rotation * clipInHandPos;
                clip.rotation = hand.rotation * clipInHandRot;
            }
        }

        void Spot(HandSpot s, out Vector3 pos, out Quaternion rot)
        {
            var t = s switch { HandSpot.Bolt => boltSpot, HandSpot.Pouch => pouchSpot, HandSpot.Clip => clipSpot, _ => null };
            if (t)
            {
                pos = t.position;
                rot = t.rotation;
                return;
            }
            pos = transform.TransformPoint(gripPos);
            rot = transform.rotation * gripRot;
        }
    }
}
