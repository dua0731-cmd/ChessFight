using ChessFight.Game;
using UnityEngine;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The practice yard's eagle, its talons and its shadow (R877, the design's step 3 - Docs/Player/
    /// PRACTICE_YARD_DESIGN_v0.2.md §5-3, §5-4; user 11-27: "독수리를 탄 사람은 … 밑에 있는 독수리를 타지 않는 사람을
    /// 발로 잡아서 끌고 가게 할 수 있다", "바닥에 있는 플레이어들은 독수리를 향해 피해 갈 수 있는 것").
    ///   The talons' key (R880: the left mouse button, the pawn's dive key; the right one cries) pressed opens the talons for TalonWindow: the nearest pawn within TalonReach of the feet is taken
    ///   (not the rider, not one lying low - thrown flat in a dive, knocked down or getting up: not on its feet -
    ///   not one in the water, not one let go in the last SpareTime). Nothing taken: the talons rest TalonRest.
    ///   A pawn taken hangs from the feet by a joint on its chest (drawn in over a moment), is told it is held every
    ///   physics step (RagdollPawn.NotifyHeld: its own struggle meter runs - left clicks get it free, as in a pawn's
    ///   hands), and passes through the eagle's body. Carrying, the eagle is slower (CarrySlow), flies lower
    ///   (CarryCeilingY) and keeps higher off the floor (CarryLift, the pawn hangs under it).
    ///   While the talons are open the eagle's own body lets pawns through (else a low swoop knocks a pawn flat before
    ///   the feet reach it, and a pawn lying low is not taken).
    ///   Let go: the key up, CarryTime over, the pawn free by its struggle, the eagle no longer flown. Nobody is hurt.
    ///   The aim (R905, was a dark round): a glowing target on whatever is under a flying eagle, always, round what the talons reach; gold while a
    ///   pawn is where they would take it (press now); red while the talons are open or full -
    ///   what a pawn on the ground reads to get out of the way.
    /// Offline and local like the rest (each PC's own yard): the pawns to take are the practice bots (PracticeYardBots).
    /// </summary>
    public sealed partial class YardEagle
    {
        /// <summary>The pawn in its talons, or null.</summary>
        public RagdollPawn Carried { get; private set; }
        /// <summary>The talons are open to take a pawn (the shadow is red).</summary>
        public bool TalonsOpen => windowOpen && Carried == null;
        /// <summary>Pawns taken and grabs that took nothing (for the check).</summary>
        public int Catches { get; private set; }
        public int Misses { get; private set; }
        /// <summary>Seconds since the pawn carried was taken (large with none): the camera's close look at the catch.</summary>
        public float SinceCatch => Carried != null ? Time.time - carriedSince : 1000f;
        public bool ShadowShown => shadow != null && shadow.gameObject.activeSelf;

        Rigidbody talons;
        ConfigurableJoint claw;
        Collider clawPart;
        RagdollPawn loosed;
        float talonsOpenUntil = -1f, talonsRestUntil, carriedSince, clawReach, grip, pressedAt = -100f;
        Vector3 lastFeet;
        float nearestSeen = float.MaxValue;   // the nearest pawn on its feet while the talons were open (m from the feet)
        /// <summary>For the check: that distance at the last grab.</summary>
        public float NearestSeen => nearestSeen;
        /// <summary>A pawn is where the talons would take it now (the shadow is gold).</summary>
        public bool PawnInReach { get; private set; }
        static readonly Color ShadowGold = new Color(1f, 0.78f, 0.12f, 0.6f);
        bool grabWas, windowOpen;
        Transform shadow;
        Material shadowLook;
        static readonly Color ShadowDark = new Color(0f, 0f, 0f, 0.42f), ShadowRed = new Color(0.95f, 0.12f, 0.08f, 0.6f);

        void BuildTalons()
        {
            var go = new GameObject(name + " talons");
            go.transform.SetParent(transform.parent, false);
            go.transform.position = rig != null && rig.Whole ? rig.Feet : transform.position;
            talons = go.AddComponent<Rigidbody>();
            talons.isKinematic = true;
            talons.useGravity = false;
        }

        // Every frame it is flown (Fly): the key, the open talons, the pawn carried.
        void TalonsStep(bool grabHeld, float dt)
        {
            bool pressed = grabHeld && !grabWas;
            grabWas = grabHeld;
            float now = Time.time;
            if (Carried != null)
            {
                // The lines are YardEagle.Line's, by number (they go to the rider's own PC).
                if (claw == null || Carried.Hips == null) Loose(0);
                else if (Carried.GrabImmune) Loose(6);
                else if (!grabHeld) Loose(7);
                else if (now - carriedSince > L.CarryTime) Loose(8);
                return;
            }
            // A press a moment before the talons are rested is kept (R878), not lost.
            if (pressed) pressedAt = now;
            bool asked = pressed || (now - pressedAt <= L.TalonEarly && grabHeld);
            if (asked && !windowOpen && now >= talonsRestUntil)
            {
                pressedAt = -100f;
                windowOpen = true;
                talonsOpenUntil = now + L.TalonWindow;
                nearestSeen = float.MaxValue;
                Solid(false);   // the swoop goes through a pawn to take it, instead of bowling it over first
            }
            // Whom they would take now: shown on the shadow before the key (R878), taken while they are open.
            var pawn = WithinReach();
            PawnInReach = pawn != null;
            if (!windowOpen) return;
            if (pawn != null) { Take(pawn); return; }
            if (now >= talonsOpenUntil)
            {
                windowOpen = false;
                Solid(true);
                talonsRestUntil = now + L.TalonRest;
                Misses++;
                // R882: what went wrong - somebody was near (closer next time), or nobody was there at all.
                Say(seat, nearestSeen <= L.TalonNear ? 3 : 4);
            }
        }

        // The nearest pawn the talons may take (R878, user 11-28: "독수리 잡히는 판정을 좀 더 좋게"): not a ball round the
        // feet any more but the column under them - within TalonReach on the ground plan of the way the feet came since
        // the last frame (so a fast swoop does not step over a pawn), from TalonAbove over the feet down to TalonDrop
        // under them (so a pass a little too high still takes: the legs reach down). The shadow is this column's foot.
        RagdollPawn WithinReach()
        {
            if (rig == null || !rig.Whole) return null;
            Vector3 feet = rig.Feet;
            Vector3 from = (feet - lastFeet).sqrMagnitude < 9f ? lastFeet : feet;   // not across a teleport
            lastFeet = feet;
            Vector2 a = new Vector2(from.x, from.z), ab = new Vector2(feet.x - from.x, feet.z - from.z);
            RagdollPawn best = null;
            float nearest = L.TalonReach * L.TalonReach;
            foreach (var pawn in RagdollPawn.All)
            {
                if (pawn == null || pawn == Rider || !pawn.isActiveAndEnabled || pawn.Hips == null) continue;
                if (pawn.Floating || pawn.GrabImmune || (course != null && course.Spared(pawn))) continue;
                // R895: not somebody on another eagle; and in an online yard not a clone (a clone is on its own PC only).
                if (course != null && (course.Rides(pawn) || (course.Online && pawn.NetworkPuppet))) continue;
                // R897 (user 11-28: "체스를 플레이 하는 사람은 독수리 먹잇감이 될 수 없고"): not a player at the chess
                // board in a game (on the keyboard a player can be taken as anywhere else).
                var sits = course != null ? course.SeatOf(pawn) : null;
                if (sits != null && sits.Safe) continue;
                Vector3 hips = pawn.Hips.position;
                if (hips.y > feet.y + L.TalonAbove || hips.y < Mathf.Min(feet.y, from.y) - L.TalonDrop) continue;
                Vector2 p = new Vector2(hips.x, hips.z) - a;
                float along = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(p, ab) / ab.sqrMagnitude) : 0f;
                float d = (p - ab * along).sqrMagnitude;
                if (pawn.State == PawnState.Active && !pawn.Diving) nearestSeen = Mathf.Min(nearestSeen, Vector3.Distance(hips, feet));
                if (d >= nearest) continue;
                if (pawn.State != PawnState.Active || pawn.Diving) continue;   // lying low (thrown flat, knocked down, getting up): safe
                nearest = d;
                best = pawn;
            }
            return best;
        }

        // Its body there for the others or not (not while the talons are open). Turned on again, the pawns that pass
        // through it are told so again (a collider turned off forgets whom it ignores).
        void Solid(bool on)
        {
            if (shellBody == null || shellBody.enabled == on) return;
            shellBody.enabled = shellHead.enabled = on;
            if (!on) return;
            if (passing != null) Pass(passing, true);
            if (Carried != null) Pass(Carried, true);
            if (loosed != null) Pass(loosed, true);
        }

        void Take(RagdollPawn pawn)
        {
            windowOpen = false;
            var chest = pawn.bodies[(int)BodyId.Chest];
            clawPart = chest.GetComponentInChildren<Collider>();
            talons.position = rig.Feet;
            claw = chest.gameObject.AddComponent<ConfigurableJoint>();
            claw.autoConfigureConnectedAnchor = false;
            claw.connectedBody = talons;
            claw.anchor = Vector3.zero;
            claw.connectedAnchor = Vector3.zero;
            claw.xMotion = claw.yMotion = claw.zMotion = ConfigurableJointMotion.Limited;
            clawReach = Vector3.Distance(chest.position, talons.position) + 0.05f;
            claw.linearLimit = new SoftJointLimit { limit = clawReach };
            claw.enableCollision = false;
            if (loosed != null && loosed != pawn) Pass(loosed, false);
            loosed = null;
            Pass(pawn, true);
            Carried = pawn;
            Solid(true);
            carriedSince = Time.time;
            Catches++;   // its cry and the held pawn's '뿍': Listen (YardEagle.cs), on every PC alike
            Say(seat, 5);
        }

        void Loose(int say)
        {
            if (claw != null) Destroy(claw);
            claw = null;
            clawPart = null;
            var pawn = Carried;
            Carried = null;
            talonsRestUntil = Time.time + 0.6f;
            if (pawn == null) return;
            loosed = pawn;   // through the eagle's body until clear of it (MoveShell)
            if (course != null) course.Spare(pawn, L.SpareTime);
            if (say != 0 && Rider != null) Say(seat, say);
        }

        // No longer flown (got off, sent home): the talons shut, whoever is in them falls.
        void TalonsOff()
        {
            windowOpen = false;
            grabWas = false;
            PawnInReach = false;
            Solid(true);
            if (Carried != null) Loose(0);
        }

        // Every physics step: the feet's body where the feet are, the pawn held and drawn in to them.
        void TalonsFixed()
        {
            if (talons == null || rig == null || !rig.Whole) return;
            talons.MovePosition(rig.Feet + Vector3.down * 0.12f);
            if (Carried == null || claw == null) return;
            Carried.NotifyHeld(null, clawPart);
            if (clawReach > L.ClawHang)
            {
                clawReach = Mathf.MoveTowards(clawReach, L.ClawHang, 3f * Time.fixedDeltaTime);
                claw.linearLimit = new SoftJointLimit { limit = clawReach };
            }
        }

        // R905 (user 11-28: "비행 조준을 원 말고 다른 걸로 교체 해줘 잘보이는 걸로"): the dark round on the ground was hard to
        // see from up high and on dark floors. Now a glowing target under it: four arrowheads round what the talons reach,
        // pointing in and turning slowly, a cross in the middle (R911: the line from the feet down is gone) (where
        // it will land on the ground is read at a glance from any height). Its colours say what they did: white-blue
        // flying, gold (the arrowheads closing in and out) when a pawn is where the talons would take it, red with the
        // arrowheads drawn tight while the talons are open or full. Opaque Lit with emission (the build keeps that variant).
        static readonly Color AimIdle = new Color(0.45f, 0.85f, 1f), AimGold = new Color(1f, 0.7f, 0.02f), AimRed = new Color(1f, 0.1f, 0.04f);
        Material aimEdge;   // the dark rim under every bar: the target reads on the pale marble too
        Transform[] aimArrows;
        float aimSpin, aimShown;
        /// <summary>For the check: how much of the aim shows now (0 none .. 1 full).</summary>
        public float AimShown => shadow != null && shadow.gameObject.activeSelf ? aimShown : 0f;

        // R911 (user 11-28, with the target and its line under a flying eagle: "밑에 줄은 지워주고 좀 더 흐리게 해도 될 거
        // 같아 비행이 높으면 아무 표시 하지 말고 낮게 비행 할 때 표시를 해줘 그리고 물 위에 있을 때는 아무것도 표시 하지
        // 말고"): the line from the feet down is gone; the target is see-through (fainter); it shows only flying low -
        // full up to L.AimLowY over the floor, fading out by L.AimGoneY - and never over the moat's water.
        void ShadowStep(float dt)
        {
            bool aloft = Now != Mode.Perched && Now != Mode.Landing && Now != Mode.Boarding;
            float floor = FloorUnder(pos, out bool water);
            float above = pos.y - floor;
            float want = aloft && !water ? 1f - Mathf.InverseLerp(L.AimLowY, L.AimGoneY, above) : 0f;
            aimShown = Mathf.MoveTowards(aimShown, want, 4f * dt);
            bool show = aimShown > 0.01f;
            if (shadow == null)
            {
                if (!show) return;
                BuildAim();
            }
            if (shadow.gameObject.activeSelf != show) shadow.gameObject.SetActive(show);
            if (!show) return;
            bool red = TalonsOpen || Carried != null, gold = !red && PawnInReach && Now == Mode.Flying && Time.time >= talonsRestUntil;
            float t = Time.time;
            aimSpin += (red ? 0f : gold ? 140f : 45f) * dt;
            shadow.position = new Vector3(pos.x, floor + 0.05f, pos.z);
            shadow.rotation = Quaternion.Euler(0f, aimSpin, 0f);
            // The arrowheads stand just outside what the talons reach; gold, they beat in and out; red, drawn in tight.
            float reach = L.TalonReach + 0.35f;
            float r = red ? L.TalonReach * 0.6f : gold ? reach * (0.86f + 0.1f * Mathf.Sin(t * 12f)) : reach;
            for (int i = 0; i < aimArrows.Length; i++) aimArrows[i].localPosition = Quaternion.Euler(0f, 90f * i, 0f) * new Vector3(0f, 0f, r);
            // Glow kept low enough that the colour survives the tone mapping (at 1.8 and over the gold came out white);
            // R911: see-through, more so while just flying (gold and red say more, so they show a little more).
            var color = red ? AimRed : gold ? AimGold : AimIdle;
            float glow = red ? 0.6f : gold ? 0.5f + 0.18f * Mathf.Sin(t * 12f) : 0.28f;
            color.a = (red ? 0.7f : gold ? 0.65f : 0.42f) * aimShown;
            shadowLook.color = color;
            if (shadowLook.HasProperty(LitMaterials.BaseColorId)) shadowLook.SetColor(LitMaterials.BaseColorId, color);
            shadowLook.SetColor("_EmissionColor", new Color(color.r, color.g, color.b) * glow * aimShown);
            var edge = new Color(0.03f, 0.03f, 0.04f, 0.3f * aimShown);
            aimEdge.color = edge;
            if (aimEdge.HasProperty(LitMaterials.BaseColorId)) aimEdge.SetColor(LitMaterials.BaseColorId, edge);
        }

        void BuildAim()
        {
            // See-through Lit (the build keeps "Lit Transparent"), the edge in the queue just before the bars over it.
            shadowLook = LitMaterials.NewLit(AimIdle, 0f);
            LitMaterials.SetEmission(shadowLook, AimIdle);
            LitMaterials.MakeTransparent(shadowLook, false, (int)UnityEngine.Rendering.RenderQueue.Transparent + 2);
            aimEdge = LitMaterials.NewLit(new Color(0.03f, 0.03f, 0.04f), 0f);
            LitMaterials.Matte(aimEdge);
            LitMaterials.MakeTransparent(aimEdge, false, (int)UnityEngine.Rendering.RenderQueue.Transparent + 1);
            var root = new GameObject(name + " aim").transform;
            root.SetParent(transform.parent, false);
            shadow = root;
            aimArrows = new Transform[4];
            for (int i = 0; i < 4; i++)
            {
                // An arrowhead: two flat bars meeting in a point toward the middle (the point at the holder's origin).
                var arrow = new GameObject("Arrow " + (i + 1)).transform;
                arrow.SetParent(root, false);
                arrow.localRotation = Quaternion.Euler(0f, 90f * i, 0f);
                for (int side = -1; side <= 1; side += 2)
                {
                    var bar = AimPart("Bar", arrow);
                    float a = 38f * side;
                    bar.localRotation = Quaternion.Euler(0f, a, 0f);
                    bar.localPosition = Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, 0.3f);
                    bar.localScale = new Vector3(0.13f, 0.03f, 0.6f);
                    Rim(bar);
                }
                aimArrows[i] = arrow;
            }
            for (int k = 0; k < 2; k++)
            {
                var bar = AimPart("Cross", root);
                bar.localRotation = Quaternion.Euler(0f, 45f + 90f * k, 0f);
                bar.localScale = new Vector3(0.1f, 0.03f, 0.55f);
                Rim(bar);
            }
        }

        // A dark bar a little wider and longer just under a bar (its child, so it turns and moves with it).
        void Rim(Transform bar)
        {
            var rim = AimPart("Rim", bar);
            Vector3 s = bar.localScale;
            rim.localScale = new Vector3((s.x + 0.09f) / s.x, 0.6f, (s.z + 0.09f) / s.z);
            rim.localPosition = new Vector3(0f, -0.3f, 0f);
            rim.GetComponent<Renderer>().sharedMaterial = aimEdge;
        }

        Transform AimPart(string title, Transform under)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = title;
            // At once, not at the frame's end: for that one frame a box right under the eagle (the line down from its
            // feet) would be a floor and a wall to its own flight.
            DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(under, false);
            var draw = go.GetComponent<Renderer>();
            draw.sharedMaterial = shadowLook;
            draw.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            draw.receiveShadows = false;
            return go.transform;
        }

        void DropTalons()
        {
            if (claw != null) Destroy(claw);
            if (talons != null) Destroy(talons.gameObject);
            if (shadow != null) Destroy(shadow.gameObject);
            if (aimEdge != null) Destroy(aimEdge);
            if (shadowLook != null) Destroy(shadowLook);
        }
    }
}
