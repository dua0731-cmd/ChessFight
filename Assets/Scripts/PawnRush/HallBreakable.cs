using System.Collections.Generic;
using ChessFight.Gameplay;
using UnityEngine;

namespace ChessFight.PawnRush
{
    /// <summary>
    /// R1259 (폰 러쉬 추가판): a part of the throne room a giant pawn breaks - a column's shaft, the cloth and stone that close the door's
    /// arch. Which one breaks is the host's word (LateHelp.BreakAt); every PC then lets its own pieces fall. They are a picture only:
    /// nobody is hit or stopped by them, and the way to the throne stays as it was.
    /// </summary>
    sealed class HallBreakable : MonoBehaviour, LateHelp.IBreaks
    {
        sealed class Piece
        {
            public Transform T;
            public Vector3 V, Spin;
            public float Size, Floor, Wait;
            public bool Down;
        }

        /// <summary>Makes the pieces where they stand, each with its middle as its pivot and its rough radius.</summary>
        public System.Func<Transform, List<KeyValuePair<Transform, float>>> Shatter;
        public Collider Body;
        public Vector3 FootLocal;
        public float Thickness, LowLocal, HighLocal;
        /// <summary>How long after the blow a piece this many metres over the foot starts to fall (a column comes down from below).</summary>
        public float FallsUp = 0f;

        readonly List<Piece> pieces = new List<Piece>();
        float age;
        const float Gravity = 13f, Stays = 6.5f, Sinks = 1.6f;
        static readonly RaycastHit[] hits = new RaycastHit[16];

        public bool Broken { get; private set; }
        public Vector3 Foot => transform.TransformPoint(FootLocal);
        public float Thick => Thickness;
        public float Low => transform.position.y + LowLocal;
        public float High => transform.position.y + HighLocal;
        public bool Has(Collider c) => c != null && c == Body;

        void OnEnable() { if (!LateHelp.Breakables.Contains(this)) LateHelp.Breakables.Add(this); }
        void OnDisable() => LateHelp.Breakables.Remove(this);

        public void Break(Vector3 push)
        {
            if (Broken) return;
            Broken = true;
            age = 0f;
            foreach (Transform t in transform) t.gameObject.SetActive(false);
            if (Body != null) Body.enabled = false;
            var made = new GameObject("Pieces").transform;
            made.SetParent(transform, false);
            Vector3 foot = Foot, way = new Vector3(push.x, 0f, push.z);
            Vector3 dir = way.sqrMagnitude > .01f ? way.normalized : transform.forward, turn = Vector3.Cross(Vector3.up, dir);
            int n = 0;
            foreach (var p in Shatter(made))
            {
                float up = p.Key.position.y - foot.y, k = Mathf.Repeat(n * .618f, 1f);
                n++;
                Vector3 off = p.Key.position - foot;
                off.y = 0f;
                pieces.Add(new Piece
                {
                    T = p.Key, Size = p.Value, Floor = float.NaN, Wait = FallsUp * Mathf.Max(0f, up - 6f),
                    V = way * (.45f + .55f * k) * (up < 9f ? 1f : .35f) + Vector3.up * (up < 9f ? 2f + 4f * k : 0f) + turn * ((k - .5f) * 5f) + off * .8f,
                    Spin = turn * (1.2f + 1.8f * k) + dir * ((k - .5f) * 3f),
                });
            }
        }

        float FloorUnder(Vector3 at)
        {
            float best = float.NegativeInfinity;
            int n = Physics.RaycastNonAlloc(at + Vector3.up * .5f, Vector3.down, hits, 60f, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
                if (hits[i].point.y > best && hits[i].rigidbody == null) best = hits[i].point.y;
            return best;
        }

        void Update()
        {
            if (pieces.Count == 0) return;
            float dt = Mathf.Min(Time.deltaTime, .05f);
            age += dt;
            bool look = (Time.frameCount & 3) == 0;
            foreach (var p in pieces)
            {
                if (p.T == null) continue;
                if (p.Wait > 0f) { p.Wait -= dt; continue; }
                if (!p.Down)
                {
                    if (float.IsNaN(p.Floor) || look) p.Floor = FloorUnder(p.T.position);
                    p.V += Vector3.down * (Gravity * dt);
                    p.T.position += p.V * dt;
                    p.T.Rotate(p.Spin * (dt * Mathf.Rad2Deg), Space.World);
                    float ground = p.Floor + p.Size * .8f;
                    if (p.T.position.y < ground)
                    {
                        var at = p.T.position;
                        at.y = ground;
                        p.T.position = at;
                        float fall = -p.V.y;
                        p.V = new Vector3(p.V.x * .55f, fall > 2.5f ? fall * .24f : 0f, p.V.z * .55f);
                        // It rolls the way it slides.
                        p.Spin = Vector3.Cross(Vector3.up, new Vector3(p.V.x, 0f, p.V.z)) / Mathf.Max(.2f, p.Size);
                        if (fall < 2.5f && p.V.sqrMagnitude < .3f) p.Down = true;
                    }
                }
                if (age > Stays) p.T.position += Vector3.down * (dt * 2.2f * p.Size / Sinks);
            }
            if (age < Stays + Sinks) return;
            foreach (var p in pieces) if (p.T != null) Destroy(p.T.gameObject);
            pieces.Clear();
        }
    }
}
