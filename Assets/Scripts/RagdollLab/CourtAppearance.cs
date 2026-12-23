using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.RagdollLab
{
    public partial class RagdollPawn
    {
        public CourtAppearance Appearance { get; internal set; }
    }

    // One optional visual attachment per human. No collider, generated rigidbody, RPC or input authority.
    public sealed class CourtAppearance : MonoBehaviour
    {
        RagdollPawn pawn;
        bool local;
        ulong peer;
        long lastPulse;
        bool received;
        float pollAt, nextSpray;
        readonly Mark paint = new Mark();
        static readonly RaycastHit[] hits = new RaycastHit[32];
        public int Look { get; private set; }

        public static CourtAppearance Bind(RagdollPawn actor, bool self, ulong id)
        {
            if (actor == null) return null;
            var view = actor.GetComponent<CourtAppearance>() ?? actor.gameObject.AddComponent<CourtAppearance>();
            if (view.pawn != null && view.local == self && view.peer == id) return view;
            view.paint.Hide();
            view.pollAt = view.nextSpray = 0f;
            view.pawn = actor;
            actor.Appearance = view;
            view.local = self;
            view.peer = id;
            view.Look = self ? CourtCloset.Look : 0;
            view.received = false;
            return view;
        }

        // R1135 ⑤: a piece nobody plays (the lobby's codex) wears this look; it reads no keys and asks nobody for it.
        public static void Dress(RagdollPawn actor, int look)
        {
            var view = Bind(actor, false, ulong.MaxValue);
            if (view != null) view.Look = look;
        }

        bool Ready => pawn != null && pawn.bodies != null && pawn.bodies.Length > (int)BodyId.Head &&
            pawn.bodies[(int)BodyId.Head] != null && pawn.Hips != null;

        void Update()
        {
            if (!Ready) return;
            float now = Time.unscaledTime;
            if (local)
            {
                Look = CourtCloset.Look;
                if (!Application.isFocused || EmoteKeys.Blocked || Time.timeScale <= 0f || EmoteKeys.CtrlHeld) return;
                if (GameSettings.Pressed(GameKey.Spray)) TryShow(CourtInventory.Choice(Look, CourtInventory.Spray));

            }
            else if (now >= pollAt)
            {
                pollAt = now + .2f;
                Receive(CourtSignals.ReadPeer?.Invoke(peer) ?? 0);
            }
        }

        public void Receive(long packet)
        {
            if (local || packet <= 0) return;
            Look = CourtSignals.LookOf(packet);
            // First snapshot sets appearance only. Never re-play old effects on late join.
            if (received && CourtSignals.PulseOf(packet) != lastPulse) TryShow(CourtSignals.SprayOf(packet));
            lastPulse = CourtSignals.PulseOf(packet);
            received = true;
        }

        public bool TryShow(int item)
        {
            int kind = CourtInventory.Kind(item);
            if (kind != CourtInventory.Spray || CourtInventory.Choice(Look, kind) != item || !Ready || !isActiveAndEnabled) return false;
            float now = Time.unscaledTime;
            {
                if (nextSpray > now) return false;
                Vector3 start = pawn.Hips.position + Vector3.up * .3f;
                Vector3 ahead = Vector3.ProjectOnPlane(pawn.Facing, Vector3.up).normalized;
                // Prefer the surface a step ahead, but stay on this ledge when facing a drop.
                if (!Floor(start, out var under)) return false;
                var hit = under;
                if (Floor(start + ahead * 1.08f, out var next) && Mathf.Abs(next.point.y - under.point.y) < .36f)
                    hit = next;
                Vector3 upright = Vector3.ProjectOnPlane(pawn.Facing, hit.normal);
                if (upright.sqrMagnitude < .01f) upright = Vector3.ProjectOnPlane(Vector3.forward, hit.normal);
                // Another player's come every two seconds too, but not to the moment: that wait here would drop every third.
                nextSpray = now + (local ? 2f : 1f);
                paint.Show(item, hit.point + hit.normal * .019f, Quaternion.LookRotation(-hit.normal, upright),
                    hit.collider.transform, now, 8f);
            }
            if (local) CourtSignals.Send(item);
            return true;
        }

        static bool Floor(Vector3 origin, out RaycastHit surface)
        {
            int n = Physics.RaycastNonAlloc(origin, Vector3.down, hits, 3.1f, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            float closest = float.PositiveInfinity;
            surface = default;
            for (int i = 0; i < n; i++)
            {
                var h = hits[i];
                if (h.distance >= closest || h.normal.y < .55f || h.collider.GetComponentInParent<RagdollPawn>() != null) continue;
                closest = h.distance;
                surface = h;
            }
            return !float.IsPositiveInfinity(closest);
        }

        void LateUpdate()
        {
            if (!Ready) { paint.Hide(); return; }
            if (paint.Active) paint.Tick(Time.unscaledTime);
        }
        void OnDisable() => paint.Hide();
        void OnDestroy() => paint.Dispose();

        sealed class Mark
        {
            Transform view, surface;
            Vector3 surfacePoint;
            Quaternion surfaceTurn;
            Material material;
            float start, lifetime, lookAt;
            int gone;
            public bool Active => view != null && view.gameObject.activeSelf;
            public void Show(int id, Vector3 position, Quaternion turn, Transform parent, float now, float seconds)
            {
                if (view == null)
                {
                    var shader = Resources.Load<Shader>("CourtUI/Stamp");
                    if (shader == null) return;
                    var go = new GameObject("Court spray");
                    view = go.transform;
                    var filter = go.AddComponent<MeshFilter>();
                    filter.sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                    var draw = go.AddComponent<MeshRenderer>();
                    draw.shadowCastingMode = ShadowCastingMode.Off;
                    draw.receiveShadows = false;
                    material = new Material(shader);
                    draw.sharedMaterial = material;
                }
                view.gameObject.SetActive(true);
                material.mainTexture = CourtCloset.SprayPicture(id);
                start = now;
                lifetime = seconds;
                lookAt = now + .2f;
                gone = 0;
                surface = parent;
                if (parent != null)
                {
                    surfacePoint = parent.InverseTransformPoint(position);
                    surfaceTurn = Quaternion.Inverse(parent.rotation) * turn;
                }
                Tick(now);
            }

            public void Tick(float now)
            {
                float t = now - start;
                if (t >= lifetime || surface == null || !surface.gameObject.activeInHierarchy) { Hide(); return; }
                view.SetPositionAndRotation(surface.TransformPoint(surfacePoint), surface.rotation * surfaceTurn);
                if (now >= lookAt)
                {
                    // The floor may be opened under it without going itself (a Sword Fight board's square). Twice, for one on the move.
                    lookAt = now + .2f;
                    Vector3 outward = -view.forward;
                    gone = Physics.Raycast(view.position + outward * .15f, -outward, .4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? 0 : gone + 1;
                    if (gone > 1) { Hide(); return; }
                }
                float bloom = 1f - Mathf.Cos(t * 22f) * Mathf.Exp(-12f * t);
                view.localScale = Vector3.one * 1.88f * Mathf.Max(.03f, bloom);
                material.SetFloat("_Opacity", .91f * Mathf.Clamp01((lifetime - t) * 3f));
            }

            public void Hide()
            {
                if (view != null) view.gameObject.SetActive(false);
                surface = null;
            }

            public void Dispose()
            {
                if (view != null) Object.Destroy(view.gameObject);
                if (material != null) Object.Destroy(material);
            }
        }
    }
}
