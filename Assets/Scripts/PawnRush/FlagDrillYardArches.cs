using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.ProtectKing;
using UnityEngine;
using T = ChessFight.PawnRush.FlagDrillYardTimes;

namespace ChessFight.PawnRush
{
    // ⑥ The officers' sabre arches on the reviewing stand (깃발 연무뜰, R1065 design v0.1 ⑥, the catch-up stretch; R1070 grey
    // box). Six rows of guards close the stand's aisle; in each row two arches, 2 m wide and 1 m deep, where two officers
    // hold their sabres: the front pair raised (the way in), the back pair crossed at chest height (no way on). Once a pawn
    // is wholly in an arch (its ground point 0.3 m inside every side: half in tells nothing) for 0.25 s:
    //   the honour arch raises its back sabres ("present", gold) and stays open for the round;
    //   the inspection - built and posed just the same until then - crosses its front sabres too and holds whoever is in
    //   for 3.5 s, then raises the front pair and pushes them back onto the strip they came from (0.8 s); from then on it
    //   stands crossed front and back with a red cord (open only while someone is still inside).
    // Whoever stands in an open honour arch more than 2 s is pushed on north (the flat of a sabre). Which arch is which comes
    // from the section's seed (OnSection): the same for the whole round on every PC. Who stands where is judged only by the
    // PC that simulates the characters (ObstacleClock.Authority); the rows go to the others in NetBytes, one byte a row
    // (honour shown, inspection shown, its front open, fifths of a second since it closed), for the gates and pictures.
    public sealed class SabreArches : MonoBehaviour, ISectionPart, ISectionNetPart, IDrillYardPicture
    {
        [SerializeField] Collider[] frontGates = new Collider[0], backGates = new Collider[0];   // [row * 2 + lane]
        [SerializeField] Transform[] blades = new Transform[0];      // [(row * 2 + lane) * 4 + k]: front W, front E, back W, back E
        [SerializeField] Renderer[] bladePictures = new Renderer[0];
        [SerializeField] GameObject[] cords = new GameObject[0];     // [row * 2 + lane]
        [SerializeField] Material steel, gold;
        [SerializeField] float deckY = 12f, inside = .3f, letPush = 3.5f, onPush = 3.5f, lift = 1f;
        [SerializeField] int salt = 1061;

        readonly Collider[] near = new Collider[64];
        readonly HashSet<ImportedObstacleActor> seen = new HashSet<ImportedObstacleActor>();
        readonly List<ImportedObstacleActor> inCell = new List<ImportedObstacleActor>();
        Dictionary<ImportedObstacleActor, float>[] standing;   // [row]: since when each has stood wholly in the open honour arch
        readonly List<ImportedObstacleActor> gone = new List<ImportedObstacleActor>();
        int[] honour;
        bool[] honourShown, trapShown, letOut, frontOpen;
        float[] inSince, shownAt, closedAt, usheredAt;

        public int Rows => T.ArchRowsZ.Length;
        public int Held { get; private set; }
        public int LetOuts { get; private set; }
        public int Ushers { get; private set; }

        // The blade pivots, for the dressing that pins each to the officer's hand that holds it (R1080, 12-13).
        public IReadOnlyList<Transform> Blades => blades;

        public int HonourLane(int row) { Ready(); return honour[row]; }
        public bool HonourShown(int row) { Ready(); return honourShown[row]; }
        public bool TrapShown(int row) { Ready(); return trapShown[row]; }

        public void Configure(Collider[] fronts, Collider[] backs, Transform[] bladePivots, Renderer[] bladeRenderers, GameObject[] redCords,
                              Material steelMaterial, Material goldMaterial, float deck)
        {
            frontGates = fronts;
            backGates = backs;
            blades = bladePivots;
            bladePictures = bladeRenderers;
            cords = redCords;
            steel = steelMaterial;
            gold = goldMaterial;
            deckY = deck;
        }

        void Awake() => Ready();

        void Ready()
        {
            if (honour != null && honour.Length == Rows) return;
            honour = new int[Rows];
            honourShown = new bool[Rows];
            trapShown = new bool[Rows];
            letOut = new bool[Rows];
            frontOpen = new bool[Rows];
            inSince = new float[Rows * 2];
            shownAt = new float[Rows];
            closedAt = new float[Rows];
            usheredAt = new float[Rows];
            standing = new Dictionary<ImportedObstacleActor, float>[Rows];
            for (int row = 0; row < Rows; row++) standing[row] = new Dictionary<ImportedObstacleActor, float>();
            Draw(1);
            ClearRows();
        }

        // The honour arch of each row from a seed (flag_drill_yard_layout.py stand_answer draws its own for the plan).
        public void Draw(int seed)
        {
            Ready();
            var rng = new SeededRandom(SeededSchedule.Hash(seed, salt));
            for (int row = 0; row < Rows; row++) honour[row] = (int)(rng.NextUInt() & 1u);
        }

        void ClearRows()
        {
            for (int row = 0; row < Rows; row++)
            {
                honourShown[row] = trapShown[row] = letOut[row] = frontOpen[row] = false;
                shownAt[row] = closedAt[row] = usheredAt[row] = float.NegativeInfinity;
                inSince[row * 2] = inSince[row * 2 + 1] = -1f;
                standing[row].Clear();
            }
        }

        public void OnSection(PawnRushSection section)
        {
            Ready();
            Draw(section.Seed);
            ClearRows();
            Held = LetOuts = Ushers = 0;
            Gates(Time.time);
        }

        // ------------------------------------------------------------------ the arches

        // An arch's floor box in the section frame: x across, z along the way.
        public static void Cell(int row, int lane, out float x0, out float x1, out float z0, out float z1)
        {
            x0 = T.ArchX[lane] - T.ArchW * .5f;
            x1 = T.ArchX[lane] + T.ArchW * .5f;
            z0 = T.ArchRowsZ[row] - T.RowD * .5f;
            z1 = T.ArchRowsZ[row] + T.RowD * .5f;
        }

        // Whoever has a part in the arch (inCell); returns how many of them are wholly in.
        int Occupants(int row, int lane)
        {
            Cell(row, lane, out float x0, out float x1, out float z0, out float z1);
            Vector3 centre = new Vector3((x0 + x1) * .5f, deckY + .9f, (z0 + z1) * .5f), half = new Vector3((x1 - x0) * .5f, .9f, (z1 - z0) * .5f);
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(centre), half, near, transform.rotation, ~0, QueryTriggerInteraction.Ignore);
            seen.Clear();
            inCell.Clear();
            int wholly = 0;
            for (int i = 0; i < n; i++)
            {
                var actor = ImportedObstacleActor.Find(near[i]);
                if (actor == null || !seen.Add(actor)) continue;
                inCell.Add(actor);
                if (Wholly(actor, x0, x1, z0, z1)) wholly++;
            }
            return wholly;
        }

        bool Wholly(ImportedObstacleActor actor, float x0, float x1, float z0, float z1)
        {
            var p = transform.InverseTransformPoint(actor.Position);
            return p.x >= x0 + inside && p.x <= x1 - inside && p.z >= z0 + inside && p.z <= z1 - inside && Mathf.Abs(p.y - deckY) < .6f;
        }

        void FixedUpdate()
        {
            Ready();
            float now = Time.time;
            if (ObstacleClock.Authority)
                for (int row = 0; row < Rows; row++)
                {
                    Honour(row, now);
                    Trap(row, now);
                }
            Gates(now);
        }

        void Honour(int row, float now)
        {
            int lane = honour[row], k = row * 2 + lane;
            int wholly = Occupants(row, lane);
            if (!honourShown[row])
            {
                if (wholly == 0) { inSince[k] = -1f; return; }
                if (inSince[k] < 0f) { inSince[k] = now; return; }
                if (now - inSince[k] < T.Settle) return;
                honourShown[row] = true;
                shownAt[row] = now;
                return;
            }
            // Open: whoever stands wholly in it more than 2 s is pushed on (each time 2 s again).
            Cell(row, lane, out float x0, out float x1, out float z0, out float z1);
            var here = standing[row];
            gone.Clear();
            foreach (var pair in here) if (!inCell.Contains(pair.Key)) gone.Add(pair.Key);
            foreach (var a in gone) here.Remove(a);
            foreach (var actor in inCell)
            {
                if (!Wholly(actor, x0, x1, z0, z1)) { here.Remove(actor); continue; }
                if (!here.TryGetValue(actor, out float since)) { here[actor] = now; continue; }
                if (now - since < T.Loiter || !actor.CanReceiveObstacle) continue;
                actor.AddObstacleHit(transform.TransformDirection(new Vector3(0f, lift, onPush)), 0f);
                here[actor] = now;
                Ushers++;
            }
        }

        void Trap(int row, float now)
        {
            int lane = 1 - honour[row], k = row * 2 + lane;
            int wholly = Occupants(row, lane);
            if (!trapShown[row])
            {
                if (wholly == 0) { inSince[k] = -1f; return; }
                if (inSince[k] < 0f) { inSince[k] = now; return; }
                if (now - inSince[k] < T.Settle) return;
                trapShown[row] = true;
                closedAt[row] = now;
                letOut[row] = false;
                Held += wholly;
                return;
            }
            float since = now - closedAt[row];
            if (since < T.Held) return;
            if (!letOut[row])
            {
                letOut[row] = true;
                usheredAt[row] = now;
                PushBack();
                return;
            }
            if (since < T.Held + T.LetOut) return;
            // Shown: crossed front and back, but open while anyone is still in it (pushed back out every 0.5 s).
            frontOpen[row] = inCell.Count > 0;
            if (frontOpen[row] && now - usheredAt[row] >= .5f)
            {
                usheredAt[row] = now;
                PushBack();
            }
        }

        // Everyone with a part in the arch: back onto the strip in front of the row (south).
        void PushBack()
        {
            var hit = transform.TransformDirection(new Vector3(0f, lift, -letPush));
            foreach (var actor in inCell)
            {
                if (!actor.CanReceiveObstacle) continue;
                actor.AddObstacleHit(hit, 0f);
                LetOuts++;
            }
        }

        // 0 open, 1 crossed: the arch's front and back pairs as the row stands (`now` on the clock its times were kept on).
        public void Pairs(int row, int lane, float now, out bool frontCrossed, out bool backCrossed)
        {
            Ready();
            if (lane == honour[row])
            {
                frontCrossed = false;
                backCrossed = !honourShown[row];
                return;
            }
            backCrossed = true;
            if (!trapShown[row]) { frontCrossed = false; return; }
            float since = now - closedAt[row];
            if (since < T.Held) frontCrossed = true;
            else if (since < T.Held + T.LetOut) frontCrossed = false;
            else frontCrossed = !frontOpen[row];
        }

        void Gates(float now)
        {
            for (int row = 0; row < Rows; row++)
                for (int lane = 0; lane < 2; lane++)
                {
                    int k = row * 2 + lane;
                    Pairs(row, lane, now, out bool front, out bool back);
                    if (k < frontGates.Length && frontGates[k] != null) frontGates[k].enabled = front;
                    if (k < backGates.Length && backGates[k] != null) backGates[k].enabled = back;
                }
        }

        // ------------------------------------------------------------------ online

        public int NetBytes => Rows;

        public void WriteNet(ref NetBlock block)
        {
            Ready();
            for (int row = 0; row < Rows; row++)
            {
                float ago = Time.time - closedAt[row];
                int fifths = float.IsInfinity(ago) || ago > 6.1f ? 31 : Mathf.Clamp(Mathf.FloorToInt(ago * 5f), 0, 30);
                block.U8((honourShown[row] ? 1 : 0) | (trapShown[row] ? 2 : 0) | (frontOpen[row] ? 4 : 0) | (fifths << 3));
            }
        }

        // Not the host: the host's rows, for the gates and pictures (a new round there clears them here).
        public void ReadNet(ref NetBlock block)
        {
            Ready();
            float now = Time.time;
            for (int row = 0; row < Rows; row++)
            {
                int v = block.ReadU8(), fifths = v >> 3;
                bool honourNow = (v & 1) != 0;
                if (honourNow && !honourShown[row]) shownAt[row] = now;
                honourShown[row] = honourNow;
                trapShown[row] = (v & 2) != 0;
                frontOpen[row] = (v & 4) != 0;
                if (!trapShown[row]) { closedAt[row] = float.NegativeInfinity; continue; }
                // R1194: every word says "at least this long ago", so the earliest moment they allow is the host's (the first one alone was up to 0.3 s late)
                float at = fifths >= 31 ? now - 60f : now - fifths / 5f;
                if (float.IsInfinity(closedAt[row]) || closedAt[row] > at || at - closedAt[row] > .3f) closedAt[row] = at;
            }
            Gates(now);
        }

        // ------------------------------------------------------------------ pictures

        void LateUpdate() => PosePicture(Time.time);

        // The sabres as the rows stand: crossed pairs level at chest height, open pairs raised; a shown honour arch's blades
        // gold (raised over 0.4 s), a shown inspection's red cord across its front.
        public void PosePicture(double time)
        {
            Ready();
            float now = (float)time;
            for (int row = 0; row < Rows; row++)
                for (int lane = 0; lane < 2; lane++)
                {
                    int k = row * 2 + lane;
                    Pairs(row, lane, now, out bool front, out bool back);
                    bool isHonour = lane == honour[row], shown = isHonour ? honourShown[row] : trapShown[row];
                    float raiseBack = 80f;
                    if (isHonour && honourShown[row]) raiseBack = 80f * T.Ease((now - shownAt[row]) / T.Raise);
                    for (int b = 0; b < 4; b++)
                    {
                        int i = k * 4 + b;
                        if (i >= blades.Length || blades[i] == null) continue;
                        bool crossed = b < 2 ? front : back;
                        float angle = crossed ? 0f : (b >= 2 && isHonour ? raiseBack : 80f);
                        blades[i].localRotation = Quaternion.Euler(0f, b % 2 == 0 ? 0f : 180f, angle);
                        // R1080 12-18: gold is the grey box's cue; dressed, the raised steel catches the sun (FlagDrillYardFx)
                        var m = isHonour && shown && FlagDrillYardFx.ColourCues ? gold : steel;
                        if (i < bladePictures.Length && bladePictures[i] != null && m != null) bladePictures[i].sharedMaterial = m;
                    }
                    bool cord = !isHonour && shown;
                    if (k < cords.Length && cords[k] != null && cords[k].activeSelf != cord) cords[k].SetActive(cord);
                }
        }

        // Edit mode only (the validation's pictures): a row as if it had been tried - its honour arch shown `raisedAgo` s ago,
        // its inspection shown and closed `closedAgo` s ago.
        public void PretendForPicture(int row, bool honourTried, bool trapTried, float closedAgo, double time)
        {
            if (Application.isPlaying) return;
            Ready();
            honourShown[row] = honourTried;
            shownAt[row] = honourTried ? (float)time - 1f : float.NegativeInfinity;
            trapShown[row] = trapTried;
            closedAt[row] = trapTried ? (float)time - closedAgo : float.NegativeInfinity;
            frontOpen[row] = false;
            Gates((float)time);
        }
    }
}
