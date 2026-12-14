using UnityEngine;

namespace Slagwake
{
    /// <summary>
    /// Two-bone IK for the first-person arm: shoulder a, elbow b, wrist c reach for a target with the elbow bent toward
    /// a pole. Pure maths on positions, so it works whatever axes the bones were exported with. Quaternion helpers are
    /// written out here because the engine's own ones are native calls the logic tests can't run.
    /// </summary>
    public static class ArmIK
    {
        /// <summary>World rotations that put the wrist on target: apply upper about a first, then lower about the moved elbow.</summary>
        public static void Solve(Vector3 a, Vector3 b, Vector3 c, Vector3 target, Vector3 pole, out Quaternion upper, out Quaternion lower)
        {
            var lab = (b - a).magnitude;
            var lbc = (c - b).magnitude;
            var reach = target - a;
            var dist = Mathf.Clamp(reach.magnitude, Mathf.Abs(lab - lbc) + 1e-4f, lab + lbc - 1e-4f);
            var dir = reach.sqrMagnitude > 1e-12f ? reach.normalized : (c - a).normalized;

            // the elbow sits on the circle of points lab from the shoulder and lbc from the wrist; take the pole's side
            var toPole = pole - a;
            var side = toPole - dir * Vector3.Dot(toPole, dir);
            if (side.sqrMagnitude < 1e-10f)
            {
                var elbow = b - a;
                side = elbow - dir * Vector3.Dot(elbow, dir);
            }
            side = side.sqrMagnitude > 1e-10f ? side.normalized : Perpendicular(dir);
            var cosA = Mathf.Clamp((lab * lab + dist * dist - lbc * lbc) / (2f * lab * dist), -1f, 1f);
            var elbowAt = a + dir * (lab * cosA) + side * (lab * Mathf.Sqrt(1f - cosA * cosA));
            var wristAt = a + dir * dist;

            upper = FromTo(b - a, elbowAt - a);
            var wristMoved = elbowAt + upper * (c - b);
            lower = FromTo(wristMoved - elbowAt, wristAt - elbowAt);
        }

        /// <summary>The shortest rotation taking direction from onto direction to.</summary>
        public static Quaternion FromTo(Vector3 from, Vector3 to)
        {
            from = from.normalized;
            to = to.normalized;
            var d = Vector3.Dot(from, to);
            if (d > 0.999999f) return Quaternion.identity;
            if (d < -0.999999f)
            {
                var axis = Perpendicular(from);
                return new Quaternion(axis.x, axis.y, axis.z, 0f);
            }
            var c = Vector3.Cross(from, to);
            return Normalised(new Quaternion(c.x, c.y, c.z, 1f + d));
        }

        public static Quaternion AngleAxis(float degrees, Vector3 axis)
        {
            axis = axis.normalized;
            var h = degrees * Mathf.Deg2Rad * 0.5f;
            var s = Mathf.Sin(h);
            return new Quaternion(axis.x * s, axis.y * s, axis.z * s, Mathf.Cos(h));
        }

        public static Quaternion Inverse(Quaternion q) => new Quaternion(-q.x, -q.y, -q.z, q.w);

        static Quaternion Normalised(Quaternion q)
        {
            var m = Mathf.Sqrt(q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w);
            return new Quaternion(q.x / m, q.y / m, q.z / m, q.w / m);
        }

        static Vector3 Perpendicular(Vector3 v)
        {
            var p = Vector3.Cross(v, Mathf.Abs(v.y) < 0.9f ? Vector3.up : Vector3.right);
            return p.normalized;
        }
    }
}
