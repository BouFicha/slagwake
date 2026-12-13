using UnityEngine;

namespace Slagwake
{
    /// <summary>A shot's streak: a line whose tail races to the hit point, then vanishes.</summary>
    [RequireComponent(typeof(LineRenderer))]
    public sealed class Tracer : PooledFx
    {
        [SerializeField] float speed = 400f;
        [SerializeField] float length = 6f;

        LineRenderer line;
        Vector3 from, to;
        float travelled, distance;

        protected override void Awake()
        {
            base.Awake();
            line = GetComponent<LineRenderer>();
            line.positionCount = 2;
            line.useWorldSpace = true;
        }

        public void Set(Vector3 start, Vector3 end)
        {
            from = start;
            to = end;
            distance = Vector3.Distance(start, end);
            travelled = 0f;
            Draw();
        }

        protected override void Update()
        {
            travelled += speed * Time.deltaTime;
            Draw();
            if (travelled - length >= distance) Release();
            else base.Update(); // lifetime is a safety net
        }

        void Draw()
        {
            if (distance <= 0f) return;
            var head = Mathf.Min(travelled, distance) / distance;
            var tail = Mathf.Clamp01((travelled - length) / distance);
            line.SetPosition(0, Vector3.Lerp(from, to, tail));
            line.SetPosition(1, Vector3.Lerp(from, to, head));
        }
    }
}
