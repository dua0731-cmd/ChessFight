using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.ProtectKing;
using UnityEngine;
using SH = ChessFight.Network.StairHallEasyRules;

namespace ChessFight.PawnRush
{
    // R1058 (the grand stair hall's easy way, beat 5 - HallRelief): a jump pad that throws whoever steps on it to one
    // spot - from where they stand (StairHallEasyRules.Throw), so a piece lands on the spot wherever on the deck it was,
    // and nothing is left to aim, sprint or dive. Two kinds:
    //   a gold pad    made by Make in the middle of a dive landing: the 02 jump pad (its model, cloned) drawn 2.6 m
    //                 square so it stays on the 3 m landing, set in it 3 cm proud and turned along the way; its deck comes
    //                 up from under the landing and it throws once it is up, with the 02 pad's effects (JumpPadFx) from
    //                 then on
    //   the 02 pad    given this by Sink: it sinks till its deck is 3 cm over the north landing (it stood 0.41 m proud, a
    //                 step only a jump climbs) and from the moment the way opens it throws to the first gold pad (its own
    //                 ObstacleSurface throw is switched off by HallRelief)
    // Like ObstacleSurface, only the host (or offline) throws - it simulates every piece; each PC draws its effects.
    public sealed class HallThrowPad : MonoBehaviour
    {
        Transform frame;          // the hall's content: the target is in its frame
        Vector3 target;
        float up;
        double from;
        bool ready, posed;
        Transform model;          // a gold pad's deck, coming up
        float sinkFrom = float.NaN, sinkBy;
        BoxCollider deck;
        readonly Dictionary<ImportedObstacleActor, float> last = new Dictionary<ImportedObstacleActor, float>();
        readonly HashSet<ImportedObstacleActor> seen = new HashSet<ImportedObstacleActor>();
        readonly Collider[] near = new Collider[64];

        public int Thrown { get; private set; }
        public bool Ready => ready;
        public Vector3 Target => frame != null ? frame.TransformPoint(target) : target;

        // A gold pad whose deck's middle is `at` (content frame), turned to `yaw`, throwing to `to`.
        public static HallThrowPad Make(Transform content, string name, Vector3 at, float yaw, Vector3 to, float up, double from, Transform cloneOf)
        {
            var go = new GameObject(name);
            go.SetActive(false);
            go.transform.SetParent(content, false);
            go.transform.localPosition = at - Vector3.up * SH.PadDeck;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            // The 02 pad (its parts in its own 3 m) drawn GoldPadSide square: its model, its effects (JumpPadFx) and its base.
            float k = SH.GoldPadSide / SH.PadSide;
            go.transform.localScale = new Vector3(k, 1f, k);

            // What is stood on: the 02 pad's base raised to its deck (Course01v4Builder.JumpPad), in place from the start -
            // whoever stands there is lifted the 3 cm. Unclimbable, a floor.
            var basePart = new GameObject("Jump pad base");
            basePart.transform.SetParent(go.transform, false);
            var box = basePart.AddComponent<BoxCollider>();
            box.size = new Vector3(SH.PadSide, SH.PadDeck, SH.PadSide);
            box.center = new Vector3(0f, SH.PadDeck * .5f, 0f);
            basePart.AddComponent<CourseFloor>();
            basePart.AddComponent<NoClimbSurface>();

            var self = go.AddComponent<HallThrowPad>();
            self.frame = content;
            self.target = to;
            self.up = up;
            self.from = from;
            self.deck = box;

            // The look: the 02 pad's model (its deck at the pad's PadDeck; as it hangs in the 02 pad, so k smaller here), or
            // a gold slab where that is missing.
            Transform look;
            if (cloneOf != null)
            {
                look = Instantiate(cloneOf.gameObject, go.transform, false).transform;
                look.name = "Pad model";
                look.localRotation = Quaternion.identity;
                look.localScale = cloneOf.localScale;
            }
            else
            {
                look = new GameObject("Pad model").transform;
                look.SetParent(go.transform, false);
                ReliefWay.Piece(look, "Gold deck", new Vector3(0f, -.2f, 0f), new Vector3(SH.PadSide, .4f, SH.PadSide), Arena.TrimGold, 1.5f);
            }
            self.model = look;

            // For the effects (JumpPadFx reads the launch's direction off an ObstacleSurface): the throw from the deck's
            // middle, in the pad's frame. Switched off - this throws, not it.
            var surface = go.AddComponent<ObstacleSurface>();
            surface.kind = ObstacleSurfaceKind.JumpPad;
            surface.enabled = false;
            Vector3 a = content.TransformPoint(at), b = content.TransformPoint(to);
            SH.Throw(a.x, a.y, a.z, b.x, b.y, b.z, up, Gravity, out double vx, out double vy, out double vz);
            surface.launchVelocity = go.transform.InverseTransformDirection(new Vector3((float)vx, (float)vy, (float)vz));

            self.Pose(0f);
            go.SetActive(true);
            return self;
        }

        // The 02 jump pad (`pad`, its root): it sinks to 3 cm over the floor and throws to `to` (content frame) from now on.
        public static HallThrowPad Sink(GameObject pad, Transform content, Vector3 to, float up, double from)
        {
            var self = pad.GetComponent<HallThrowPad>();
            if (self == null) self = pad.AddComponent<HallThrowPad>();
            self.frame = content;
            self.target = to;
            self.up = up;
            self.from = from;
            self.deck = pad.GetComponentInChildren<BoxCollider>();
            self.sinkFrom = pad.transform.localPosition.y;
            self.sinkBy = SH.PadDeck - SH.PadLift;
            self.ready = true;
            return self;
        }

        static float Gravity => Mathf.Max(.01f, -Physics.gravity.y);

        void Update()
        {
            if (posed) return;
            float t = (float)(ObstacleClock.Now - from);
            Pose(t);
            if (t < SH.PadRiseAt + SH.PadRiseSeconds) return;
            posed = true;
            if (ready) return;
            ready = true;
            if (model != null && GetComponent<JumpPadFx>() == null) gameObject.AddComponent<JumpPadFx>();
        }

        // Where it is `t` seconds after the way opened: a gold pad's deck coming up, the 02 pad going down.
        void Pose(float t)
        {
            float u = (float)SH.Smooth((t - SH.PadRiseAt) / SH.PadRiseSeconds);
            if (!float.IsNaN(sinkFrom))
            {
                var p = transform.localPosition;
                p.y = sinkFrom - sinkBy * u;
                transform.localPosition = p;
            }
            else if (model != null)
                model.localPosition = new Vector3(0f, SH.PadDeck - SH.PadSunk * (1f - u), 0f);
        }

        void FixedUpdate()
        {
            if (!ready || deck == null || !ObstacleClock.Authority) return;
            var t = deck.transform;
            var middle = t.TransformPoint(deck.center);
            var half = Vector3.Scale(deck.size * .5f, t.lossyScale);
            half = new Vector3(Mathf.Abs(half.x), Mathf.Abs(half.y), Mathf.Abs(half.z));
            float top = middle.y + half.y;
            // Just over the deck, its own square (not the square's bounds: a turned pad's bounds reach past its sides).
            int n = Physics.OverlapBoxNonAlloc(middle + Vector3.up * (half.y + .25f), new Vector3(half.x, .35f, half.z), near, t.rotation,
                                               ~0, QueryTriggerInteraction.Ignore);
            seen.Clear();
            float now = Time.time;
            var aim = Target;
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !actor.CanReceiveObstacle || !seen.Add(actor)) continue;
                var at = actor.Position;
                if (at.y < top - .2f || at.y > top + .4f) continue;
                if (last.TryGetValue(actor, out float previous) && now - previous < SH.PadCooldown) continue;
                last[actor] = now;
                SH.Throw(at.x, at.y, at.z, aim.x, aim.y, aim.z, up, Gravity, out double vx, out double vy, out double vz);
                actor.LaunchFromObstacle(new Vector3((float)vx, (float)vy, (float)vz));
                Thrown++;
            }
        }

        void OnDisable() => last.Clear();
    }
}
