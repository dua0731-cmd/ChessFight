using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 2026-12-06 (JY: "궁극기는 게임상에서 5킬 생길때마다 맵 상에 박스가 생기고, 그걸 부수고 나온 아이템?같은걸 얻는 사람이 쓸
    /// 수 있는 시스템으로"): the ultimate's boxes (SwordFeature.UltBox; the pure part is Core/SwordMatch.cs SwordBoxes).
    /// <list type="bullet">
    /// <item>The host: every <see cref="SwordTune.BoxEvery"/> falls (both sides') a box floats over a free square inside
    /// the rim, away from the pieces (at most BoxMax boxes and items at once). A cut through it is a blow, a charged cut
    /// two; BoxHits blows break it, and its item lies on the square for the first piece (not a pawn, not already holding
    /// one) to walk onto: that piece's Q plays one ultimate (SwordFightSkills.GiveUlt). A box or item whose square goes
    /// (a ghost, a board move) moves to another.</item>
    /// <item>Every PC: the boxes and items as the match text says (SwordMatchState.Boxes), a gold diamond over every piece
    /// holding one, "상자까지 N" under the clock, and the stamps.</item>
    /// </list>
    /// Nothing without the switch (never in Classic). Nobody has seen it in Unity yet.
    /// </summary>
    public sealed partial class SwordFightMatch
    {
        // The host's boxes (HostView puts them in the text for every PC); the ones F5's button made, which the falls do not
        // owe (not on the wire: a development aid).
        int boxesMade, boxesExtra;
        readonly List<SwordBox> boxes = new List<SwordBox>();
        System.Random boxDraw = new System.Random();
        // The swing each fighter's cut last struck a box with (one blow a swing).
        readonly Dictionary<SwordFightPawn, int> boxSwing = new Dictionary<SwordFightPawn, int>();

        /// <summary>The box's middle over its square's floor (m), how near a blade must pass it, how near hips take an item.</summary>
        const float BoxLift = 1.05f, BoxReach = 0.6f, ItemReach = 1.0f;

        bool BoxesOn => settings.Rework && settings.Has(SwordFeature.UltBox);

        Vector3 BoxCentre(int cell) => CellCentre(cell) + Vector3.up * BoxLift;

        /// <summary>A new round (NewRules): no box made, none on the board.</summary>
        void ResetBoxes()
        {
            boxesMade = boxesExtra = 0;
            boxes.Clear();
            boxSwing.Clear();
            boxDraw = new System.Random(Random.Range(1, int.MaxValue));
        }

        /// <summary>The host's text carries them (HostView).</summary>
        void ViewBoxes(SwordMatchState s)
        {
            if (!BoxesOn) return;
            s.BoxesMade = boxesMade;
            for (int i = 0; i < boxes.Count && i < SwordBoxes.WireMax; i++) s.Boxes.Add(boxes[i]);
        }

        /// <summary>This PC became the host: the boxes as the old host last sent them (TakeOver).</summary>
        void AdoptBoxes(SwordMatchState last)
        {
            boxes.Clear();
            boxSwing.Clear();
            boxesMade = BoxesOn ? last.BoxesMade : 0;
            boxesExtra = 0;
            if (BoxesOn) boxes.AddRange(last.Boxes);
        }

        // ---------------------------------------------------------------- the host

        /// <summary>The host's step (FixedUpdate, after the falls): a box when one is owed, boxes off going squares, items
        /// taken.</summary>
        void StepBoxesHost()
        {
            if (!BoxesOn)
            {
                if (boxes.Count > 0) boxes.Clear();
                return;
            }
            if (!rules.Live) return;
            var tune = settings.Tune;
            var closed = ErasedNow;
            for (int i = boxes.Count - 1; i >= 0; i--)
            {
                var b = boxes[i];
                if (b.Cell >= 0 && b.Cell < closed.Length && !closed[b.Cell]) continue;
                int to = ChooseBoxCell(closed);
                if (to < 0) { boxes.RemoveAt(i); continue; }
                b.Cell = to;
                boxes[i] = b;
            }
            if (SwordBoxes.Wants(tune, rules.Outs[0] + rules.Outs[1], boxesMade - boxesExtra, boxes.Count))
            {
                int cell = ChooseBoxCell(closed);
                if (cell >= 0)
                {
                    boxes.Add(new SwordBox { Cell = cell });
                    boxesMade++;
                }
            }
            for (int i = boxes.Count - 1; i >= 0; i--)
            {
                if (!boxes[i].Item) continue;
                Vector3 at = CellCentre(boxes[i].Cell);
                foreach (var f in game.Fighters.Values)
                {
                    if (f == null || !f.Alive || f.Skills == null || f.Skills.HoldsUlt || !f.Skills.HasUlt) continue;
                    Vector3 d = f.Pawn.Hips.position - at;
                    if (d.y < -0.5f || d.y > 2.5f) continue;
                    d.y = 0f;
                    if (d.sqrMagnitude > ItemReach * ItemReach || !f.Skills.GiveUlt()) continue;
                    boxes.RemoveAt(i);
                    break;
                }
            }
        }

        int ChooseBoxCell(bool[] closed)
        {
            var xs = new List<double>(); var zs = new List<double>();
            foreach (var f in game.Fighters.Values)
            {
                if (f == null || !f.Alive || f.Pawn == null) continue;
                var p = f.Pawn.Hips.position;
                xs.Add(p.x); zs.Add(p.z);
            }
            return SwordBoxes.ChooseCell(closed, Cell, xs.ToArray(), zs.ToArray(), boxes, boxDraw);
        }

        /// <summary>A cut's blade from <paramref name="a"/> to <paramref name="b"/> this step (SwordFightPawn.BoxStruck, the
        /// host's): the first box it passes through takes a blow, once a swing.</summary>
        void OnBoxStruck(SwordFightPawn by, Vector3 a, Vector3 b, int strength)
        {
            if (!Authority || !BoxesOn || by == null || !rules.Live || boxes.Count == 0) return;
            if (boxSwing.TryGetValue(by, out int swing) && swing == by.Swings) return;
            for (int i = 0; i < boxes.Count; i++)
            {
                var box = boxes[i];
                if (box.Item || Distance(a, b, BoxCentre(box.Cell)) > BoxReach) continue;
                boxSwing[by] = by.Swings;
                SwordBoxes.Blow(ref box, strength, settings.Tune);
                boxes[i] = box;
                return;
            }
        }

        static float Distance(Vector3 a, Vector3 b, Vector3 p)
        {
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return Vector3.Distance(a + ab * t, p);
        }

        // ---------------------------------------------------------------- development (F5's panel)

        /// <summary>A box now, as if the falls had brought one (the host's; ignores the count).</summary>
        void DevBox()
        {
            if (!Authority || !BoxesOn || boxes.Count >= SwordBoxes.WireMax) return;
            int cell = ChooseBoxCell(ErasedNow);
            if (cell < 0) return;
            boxes.Add(new SwordBox { Cell = cell });
            if (boxesMade < SwordBoxes.MadeMax) { boxesMade++; boxesExtra++; }
        }

        // ---------------------------------------------------------------- every PC: the pictures

        sealed class BoxLook
        {
            public GameObject go;
            public Transform crate, item, beam;
            public int cell = -1, hits;
            public bool wasItem, seen, used;
            public float shake, born;
        }

        readonly List<BoxLook> boxLooks = new List<BoxLook>();
        readonly Dictionary<SwordFightPawn, Transform> holderMarks = new Dictionary<SwordFightPawn, Transform>();
        readonly HashSet<SwordFightPawn> holdersSeen = new HashSet<SwordFightPawn>();
        Material boxWoodMat, boxTrimMat, itemMat, beamMat, holderMat;
        int boxesMadeSeen = -1;

        void BoxMaterials()
        {
            if (boxWoodMat != null) return;
            boxWoodMat = Made(SwordFightShapes.Lit("#7a4b24", 0.75f));
            boxTrimMat = Made(SwordFightShapes.Lit("#d9a441", 0.35f, 0.6f));
            itemMat = Made(SwordFightShapes.Glow("#ffd34d", 0.95f));
            beamMat = Made(SwordFightShapes.Glow("#ffe08a", 0.22f));
            holderMat = Made(SwordFightShapes.Glow("#ffcf3a", 0.95f));
        }

        /// <summary>R1199: the board's warnings', the box's, the item's and the holder's looks to the warm-up behind the loading screen
        /// (SwordFightPrewarm): the first box - the fifth fall of the match - stopped all four PCs of 12-26 for 0.17 - 0.25 s
        /// in the same moment, its materials never drawn before.</summary>
        internal void PrewarmLater(System.Action<Material, Mesh> draw)
        {
            if (arena != null) arena.PrewarmMarks(draw);
            BoxMaterials();   // (whether this match has boxes: the room's rules may come later than this)
            Mesh Of(PrimitiveType type)
            {
                var go = GameObject.CreatePrimitive(type);
                var mesh = go.GetComponent<MeshFilter>().sharedMesh;
                go.SetActive(false);
                Destroy(go);
                return mesh;
            }
            Mesh cube = Of(PrimitiveType.Cube), cylinder = Of(PrimitiveType.Cylinder);
            foreach (var m in new[] { boxWoodMat, boxTrimMat, itemMat, holderMat }) draw(m, cube);
            draw(beamMat, cylinder);
        }

        BoxLook NewBoxLook()
        {
            BoxMaterials();
            var look = new BoxLook { go = new GameObject("Ultimate box") };
            var t = look.go.transform;
            look.crate = new GameObject("Crate").transform;
            look.crate.SetParent(t, false);
            SwordFightShapes.Part(PrimitiveType.Cube, boxWoodMat, look.crate, Vector3.zero, Vector3.one * 0.7f);
            // Gold bands round it, so it reads as a treasure box from the camera's height.
            SwordFightShapes.Part(PrimitiveType.Cube, boxTrimMat, look.crate, Vector3.zero, new Vector3(0.74f, 0.12f, 0.74f));
            SwordFightShapes.Part(PrimitiveType.Cube, boxTrimMat, look.crate, Vector3.zero, new Vector3(0.12f, 0.74f, 0.74f));
            SwordFightShapes.Part(PrimitiveType.Cube, boxTrimMat, look.crate, Vector3.zero, new Vector3(0.74f, 0.74f, 0.12f));
            look.item = SwordFightShapes.Part(PrimitiveType.Cube, itemMat, t, Vector3.zero, Vector3.one * 0.38f).transform;
            look.beam = SwordFightShapes.Part(PrimitiveType.Cylinder, beamMat, t, Vector3.up * 1.6f, new Vector3(0.5f, 2.4f, 0.5f)).transform;
            foreach (var c in look.go.GetComponentsInChildren<Collider>()) Destroy(c);   // pictures only: nothing stands on them
            foreach (var r in look.go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            boxLooks.Add(look);
            return look;
        }

        BoxLook BoxLookAt(int cell, out bool fresh)
        {
            fresh = false;
            foreach (var l in boxLooks) if (l.used && l.cell == cell) return l;
            fresh = true;
            BoxLook look = null;
            foreach (var l in boxLooks) if (!l.used) { look = l; break; }
            if (look == null) look = NewBoxLook();
            look.used = true;
            look.cell = cell;
            look.shake = 0f;
            look.born = Time.time;
            return look;
        }

        /// <summary>Every frame (Update): the boxes and items the text says, their moments, the holders' marks, the stamps.</summary>
        void StepBoxPictures()
        {
            bool on = BoxesOn && Live(view.Phase);
            foreach (var l in boxLooks) l.seen = false;
            if (on)
            {
                var list = view.Boxes;
                for (int i = 0; i < list.Count && i < SwordBoxes.WireMax; i++)
                {
                    var b = list[i];
                    if (b.Cell < 0 || b.Cell >= SwordBoard.Count) continue;
                    var look = BoxLookAt(b.Cell, out bool fresh);
                    Vector3 at = BoxCentre(b.Cell);
                    if (fresh)
                    {
                        if (!b.Item) Ring(at, 1.4f, "#ffd16a");
                    }
                    else if (b.Item && !look.wasItem)
                    {
                        // Broken: the item comes out.
                        Ring(at, 2.2f, "#ffe08a");
                        MoveSound("RookCollapse", at, 1.35f, 0.9f);
                        Stamp(Loc.T("상자가 열렸어요!"), Loc.T("빛나는 아이템을 먼저 밟으면 궁극기"), 1.6f);
                    }
                    else if (!b.Item && b.Hits > look.hits)
                    {
                        look.shake = 0.3f;
                        Ring(at, 0.9f, "#ffffff");
                        MoveSound("RookSlam", at, 1.5f, 0.6f);
                    }
                    look.hits = b.Hits;
                    look.wasItem = b.Item;
                    look.seen = true;
                    PoseBoxLook(look, at, b);
                }
            }
            foreach (var l in boxLooks)
            {
                if (!l.used || l.seen) continue;
                l.used = false;
                l.cell = -1;
                if (l.go != null) l.go.SetActive(false);
            }
            // A new box: a stamp (not for one already there when this PC first saw the text).
            if (on && boxesMadeSeen >= 0 && view.BoxesMade > boxesMadeSeen)
                Stamp(Loc.T("궁극기 상자 등장!"), Loc.F("칼로 {0}번 쳐서 부수세요", Mathf.Max(1, settings.Tune.BoxHits)), 1.8f);
            boxesMadeSeen = on ? view.BoxesMade : -1;
            StepHolderMarks(on);
        }

        void PoseBoxLook(BoxLook look, Vector3 at, SwordBox b)
        {
            if (!look.go.activeSelf) look.go.SetActive(true);
            float t = Time.time;
            look.shake = Mathf.Max(0f, look.shake - Time.deltaTime);
            Vector3 jolt = look.shake > 0f ? new Vector3(Mathf.Sin(t * 70f), 0f, Mathf.Cos(t * 63f)) * (0.08f * look.shake / 0.3f) : Vector3.zero;
            float grow = Mathf.Clamp01((t - look.born) / 0.35f);
            look.go.transform.position = at + Vector3.up * (0.08f * Mathf.Sin(t * 2.2f)) + jolt;
            look.crate.gameObject.SetActive(!b.Item);
            look.item.gameObject.SetActive(b.Item);
            look.beam.gameObject.SetActive(b.Item);
            if (!b.Item)
            {
                look.crate.localScale = Vector3.one * (0.4f + 0.6f * grow);
                look.crate.localRotation = Quaternion.Euler(0f, t * 25f, 0f);
            }
            else
            {
                // The item: a turning gold diamond low over the square, a pale column over it to find it from afar.
                look.item.localPosition = Vector3.down * 0.45f + Vector3.up * (0.1f * Mathf.Sin(t * 4f));
                look.item.localRotation = Quaternion.Euler(45f, t * 120f, 45f);
                float pulse = 1f + 0.12f * Mathf.Sin(t * 6f);
                look.item.localScale = Vector3.one * 0.38f * pulse;
            }
        }

        /// <summary>A gold diamond over the head of every piece holding an item (every PC: the host's own numbers, a client's
        /// from the text's 100), and a stamp when one picks it up.</summary>
        void StepHolderMarks(bool on)
        {
            foreach (var f in game.Fighters.Values)
            {
                if (f == null || f.Pawn == null) continue;
                // Held (kept through a fall: no second stamp when it comes back), and drawn while on the board.
                bool held = on && f.Skills != null && f.Skills.HasUlt && !f.Skills.UltActive && f.Skills.UltGauge >= SwordFightSkills.UltFull;
                bool holds = held && f.Alive;
                holderMarks.TryGetValue(f, out var mark);
                if (holds && mark == null)
                {
                    BoxMaterials();
                    mark = SwordFightShapes.Part(PrimitiveType.Cube, holderMat, null, Vector3.zero, Vector3.one * 0.22f).transform;
                    mark.name = "Ultimate held";
                    foreach (var c in mark.GetComponentsInChildren<Collider>()) Destroy(c);
                    var r = mark.GetComponent<Renderer>();
                    if (r != null) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    holderMarks[f] = mark;
                }
                if (mark != null)
                {
                    if (mark.gameObject.activeSelf != holds) mark.gameObject.SetActive(holds);
                    if (holds)
                    {
                        float t = Time.time;
                        mark.position = f.Pawn.bodies[(int)BodyId.Head].position + Vector3.up * (0.75f + 0.06f * Mathf.Sin(t * 4f));
                        mark.rotation = Quaternion.Euler(45f, t * 140f, 45f);
                    }
                }
                if (held && !holdersSeen.Contains(f))
                {
                    holdersSeen.Add(f);
                    Stamp(Loc.F("{0} 궁극기 획득!", f.Pawn.DisplayName), Loc.F("Q: {0}", UltName(f.Pawn.Piece)), 1.6f);
                }
                else if (!held) holdersSeen.Remove(f);
            }
        }

        /// <summary>"상자까지 N" (falls until the next box) or "상자 있음!" under the clock, below "2배" when that shows.</summary>
        void DrawBoxCount(Rect clock, float s)
        {
            if (!BoxesOn || !Live(view.Phase)) return;
            int onBoard = view.Boxes.Count;
            int falls = view.OutsWhite + view.OutsBlack;
            string text = onBoard > 0 ? Loc.T("궁극기 상자 있음!") : Loc.F("상자까지 {0}번 더 떨어뜨리기", SwordBoxes.ToNext(settings.Tune, falls));
            bool twice = settings.Has(SwordFeature.GoalText) && SwordRework.DoubleNow(settings, view.Phase, Clock);
            int bh = Px(20, s), ends = Mathf.CeilToInt(7f * s) + 1;
            float bw = Mathf.Round(Mathf.Max(120f * s, Measure(bodyStyle, text, 12f * s) + 20f * s));
            float y = clock.yMax + (twice ? 28f : 3f) * s;
            var r = new Rect(Mathf.Round(clock.center.x - bw / 2f), Mathf.Round(y), bw, bh);
            Sliced(r, Baked("rw-box", () => Rounded(ends * 2 + 4, bh, 7f * s, new Color(30 / 255f, 22 / 255f, 10 / 255f, .9f), HudGold, Mathf.Max(1f, 1.2f * s))), ends);
            Words(r, text, bodyStyle, 12f * s, onBoard > 0 ? HudGoldText : HudIvory);
        }

        void DestroyBoxPictures()
        {
            foreach (var l in boxLooks) if (l.go != null) Destroy(l.go);
            boxLooks.Clear();
            foreach (var m in holderMarks.Values) if (m != null) Destroy(m.gameObject);
            holderMarks.Clear();
            holdersSeen.Clear();
        }
    }
}
