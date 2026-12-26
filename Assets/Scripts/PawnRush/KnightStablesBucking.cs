using System;
using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using T = ChessFight.PawnRush.KnightStablesTimes;

namespace ChessFight.PawnRush
{
    // ⑥ The bucking knights on the gatehouse bridge (나이트 마구간, R1060 design v0.1 ⑥, the catch-up stretch; R1064 grey box).
    // Five rows of two knights on the stalls' straw across the bridge, as in the concept sheet (the user, 12-10): each stands
    // across it, its head over the straw before its chest (a dead end behind a stall divider), its rump at the iron bars in
    // the middle - the only way past a row is over a knight's back: up the small block at its east flank, over its back,
    // down its west flank. In each row one knight is calm and one - built and posed just the same -
    // bucks once someone is on its back (anywhere on it, or hopping over it: a hop onto the step tells nothing): 0.25 s
    // later it lifts its rump (the body itself, kinematic) and throws whoever is on its back east, over the row behind, onto the middle of the standing strip in front of
    // that row (LaunchPad.ArcVelocity: the code picks the spot, so nobody lands on a knight). From then on it is upset for the
    // round - ears red, rearing every 3 s - and throws anyone who gets on; the calm one, once crossed, lowers its head.
    // Which is which comes from the section's seed (OnSection): the same for the whole round on every PC.
    // Who stands where is judged only by the PC that simulates the characters (ObstacleClock.Authority); the rows' state goes
    // to the others in NetBytes (one byte a row: upset, crossed, tenths of a second since the last throw) for the pictures.
    public sealed class BuckingKnights : MonoBehaviour, ISectionPart, ISectionNetPart, IStablesPicture
    {
        [SerializeField] Transform[] figures = new Transform[0];    // [row * 2 + lane]: the knight, pivot at its front feet
        [SerializeField] Transform[] heads = new Transform[0];      // [row * 2 + lane]: its neck and head, bowing
        [SerializeField] Renderer[] ears = new Renderer[0];         // [row * 2 + lane]
        [SerializeField] Material calmEars, upsetEars;
        // R1072 12-18 (the user, a photo of a bucking knight's head gone pink: "출정 나이트 머리가 분홍색이 됐음 색을 칠할
        // 것"): a rigged horse's ears slot keeps its own painted coat while it bucks - the grey box's warning red (Look.Comb,
        // lit from within) washed out pink on the model. The buck itself warns. On: the red ears as before (a switch).
        public static bool RedEarsOnHorse = false;
        [SerializeField] float deckY = 11.5f, floorH = .8f, plinthTop = 1.8f, backX0 = -.5f, backX1 = .5f, blockX = 1.2f, strawX1 = 30.35f, firstLandX = 36.6f;
        [SerializeField] int salt = 1056;

        readonly Collider[] near = new Collider[48];
        readonly HashSet<ILaunchable> seen = new HashSet<ILaunchable>();
        int[] calm;
        bool[] upset, proven;
        float[] onSince, threwAt, provenAt, threwBefore, shownAt;
        int[] stamp;                      // when the row last threw, on the course's own clock (online, below)
        int[] ridden;                     // [row * 2 + lane]: characters on that knight's back last step (the host)
        Component rider;                  // the last Riders call's first character counted
        Vector3 riderAt;

        public int Rows => T.RowsX.Length;
        public int Throws { get; private set; }
        public event Action<Vector3> Threw;
        // R1072 12-19 (the user: "확인 6번 사운드"): someone came onto a knight's back, either knight - the same moment for the
        // calm one and the bucking one, so nothing tells them apart (KnightStablesSound: the saddle's creak, sent to every PC).
        // The host only, as the rows are judged.
        public event Action<Component, Vector3> Mounted;

        public int CalmLane(int row) { Ready(); return calm[row]; }
        public bool Upset(int row) { Ready(); return upset[row]; }
        public bool Proven(int row) { Ready(); return proven[row]; }
        // When row `row`'s bucking knight last threw someone (on the clock it is posed by; -infinity: never) - KnightStablesFx.
        public double ThrewAt(int row) { Ready(); return threwAt[row]; }

        public void Configure(Transform[] knightFigures, Transform[] knightHeads, Renderer[] knightEars, Material calmMaterial, Material upsetMaterial,
                              float deck, float floor, float top, float westX, float eastX, float blockEastX, float strawEastX, float firstLanding)
        {
            figures = knightFigures;
            heads = knightHeads;
            backX0 = westX;
            backX1 = eastX;
            blockX = blockEastX;
            strawX1 = strawEastX;
            firstLandX = firstLanding;
            floorH = floor;
            ears = knightEars;
            calmEars = calmMaterial;
            upsetEars = upsetMaterial;
            deckY = deck;
            plinthTop = top;
        }

        void Awake() => Ready();

        void Ready()
        {
            if (calm != null && calm.Length == Rows) return;
            calm = new int[Rows];
            upset = new bool[Rows];
            proven = new bool[Rows];
            onSince = new float[Rows];
            threwAt = new float[Rows];
            provenAt = new float[Rows];
            threwBefore = new float[Rows];
            shownAt = new float[Rows];
            stamp = new int[Rows];
            ridden = new int[Rows * 2];
            Draw(1);
            ClearRows();
        }

        // The calm lane of each row from a seed (knight_stables_layout.py bridge_answer draws its own for the plan).
        public void Draw(int seed)
        {
            Ready();
            var rng = new SeededRandom(SeededSchedule.Hash(seed, salt));
            for (int row = 0; row < Rows; row++) calm[row] = (int)(rng.NextUInt() & 1u);
        }

        void ClearRows()
        {
            for (int row = 0; row < Rows; row++)
            {
                upset[row] = proven[row] = false;
                onSince[row] = -1f;
                threwAt[row] = threwBefore[row] = shownAt[row] = float.NegativeInfinity;
                stamp[row] = NoStamp;
                provenAt[row] = float.NegativeInfinity;
                ridden[row * 2] = ridden[row * 2 + 1] = 0;
            }
        }

        // A new throw for row `row` at `at` (the clock the rows are posed by), shown from `shown` on (a client: when the
        // host's word came; else the throw itself): the one it replaces is kept, so the new buck eases in from where the
        // knight was in its last one (Pose) - not from standing.
        void ThrowAt(int row, float at, float shown)
        {
            threwBefore[row] = threwAt[row];
            threwAt[row] = at;
            shownAt[row] = shown;
        }

        public void OnSection(PawnRushSection section)
        {
            Ready();
            Draw(section.Seed);
            ClearRows();
            Throws = 0;
        }

        // ------------------------------------------------------------------ the saddles

        // A knight's turn in the section frame: its own x from rump to head points out of the bridge (south in lane 0, north
        // in lane 1), then `rump` degrees lifting its rump about its front feet.
        public static Quaternion Turn(int lane, float rump) => Quaternion.Euler(0f, lane == 0 ? 90f : -90f, -rump);

        // A lane's knight's back across the bridge: z0 .. z1, section frame (from its chest to its rump at the bars).
        public static void WalkZ(int lane, out float z0, out float z1)
        {
            float mid = T.LanesZ[lane];
            z0 = mid - KnightStablesBuilder.KnBackHalfZ;
            z1 = mid + KnightStablesBuilder.KnBackHalfZ;
        }

        // The knight's back along the bridge, section frame: its west flank to its east flank.
        public void BackX(int row, out float x0, out float x1)
        {
            x0 = T.RowsX[row] + backX0;
            x1 = T.RowsX[row] + backX1;
        }

        // Where whoever is thrown from this row and lane lands: the straw in front of the row behind (between its block and
        // the row behind that, or the straw's east end), in the lane's middle. The first row has no row behind it: its
        // riders land on the bridge's deck beyond the stalls.
        public Vector3 Landing(int row, int lane)
        {
            if (row == 0) return new Vector3(firstLandX, deckY, T.LanesZ[lane]);
            float from = T.RowsX[row - 1] + blockX, to = row >= 2 ? T.RowsX[row - 2] + backX0 : strawX1;
            return new Vector3((from + to) * .5f, deckY + floorH, T.LanesZ[lane]);
        }

        // Characters on the back of `lane`'s knight in `row` - their feet over it, from standing on it to a hop's height over
        // it, so a run or a hop across is on it for over KickSettle; `throwThem`: each thrown back.
        int Riders(int row, int lane, bool throwThem)
        {
            // 12-17 5th: dressed, the back is the horse's own - round, 1.75 - 1.85 m in its middle (KnightStablesHorse
            // colliders): from 0.3 m under the grey back's top (its flanks' lower steps, 1.55 m and under, are not on it)
            float top = deckY + floorH + plinthTop, reach = top + 1f, low = top - .3f;
            BackX(row, out float x0, out float x1);
            WalkZ(lane, out float z0, out float z1);
            Vector3 centre = new Vector3((x0 + x1) * .5f, (low + reach) * .5f, (z0 + z1) * .5f),
                    half = new Vector3((x1 - x0) * .5f + .1f, (reach - low) * .5f + .3f, (z1 - z0) * .5f + .1f);
            int n = Physics.OverlapBoxNonAlloc(transform.TransformPoint(centre), half, near, transform.rotation, ~0, QueryTriggerInteraction.Ignore), count = 0;
            rider = null;
            seen.Clear();
            float gravity = -Physics.gravity.y;
            for (int i = 0; i < n; i++)
            {
                var who = near[i].GetComponentInParent<ILaunchable>();
                if (who == null || !seen.Add(who)) continue;
                Vector3 from = who.LaunchFrom, local = transform.InverseTransformPoint(from);
                if (local.x < x0 || local.x > x1 || local.z < z0 - .1f || local.z > z1 + .1f) continue;
                if (local.y < low || local.y > reach) continue;
                count++;
                if (rider == null) { rider = who as Component; riderAt = from; }
                if (!throwThem) continue;
                who.Launch(LaunchPad.ArcVelocity(from, transform.TransformPoint(Landing(row, lane)), T.KickClear, gravity));
                Throws++;
                Threw?.Invoke(from);
            }
            return count;
        }

        void FixedUpdate()
        {
            Ready();
            Pose(Time.time, false);   // the bodies are floors: physics sees a lifted rump where the picture shows it (the horses: LateUpdate)
            if (!ObstacleClock.Authority) return;
            float now = Time.time;
            for (int row = 0; row < Rows; row++)
            {
                int c = calm[row], b = 1 - c;
                int onCalm = Riders(row, c, false);
                Mount(row, c, onCalm);
                if (!proven[row] && onCalm > 0) { proven[row] = true; provenAt[row] = now; }
                int onWild = Riders(row, b, false);
                Mount(row, b, onWild);
                if (onWild == 0) { onSince[row] = -1f; continue; }
                if (onSince[row] < 0f) { onSince[row] = now; continue; }
                if (now - onSince[row] < T.KickSettle) continue;
                Riders(row, b, true);
                upset[row] = true;
                ThrowAt(row, now, now);
                stamp[row] = (int)(Math.Floor(ObstacleClock.Now * 100.0 + .5) % NoStamp);
                onSince[row] = -1f;
            }
        }

        // `count` on row `row`'s `lane` knight now (Riders just counted them): one coming onto an empty back is Mounted.
        void Mount(int row, int lane, int count)
        {
            int k = row * 2 + lane;
            if (count > 0 && ridden[k] == 0 && rider != null) Mounted?.Invoke(rider, riderAt);
            ridden[k] = count;
        }

        // ------------------------------------------------------------------ online

        // R1194: with a row's two marks goes the moment it last threw, on the course's own clock in 10 ms steps (14 bits: every
        // 163.83 s round again) - one number for one throw, the same in every word. It was tenths of a second since the throw,
        // dated by when the word came: up to 0.1 s off a kick that lifts the rump 32 degrees in 0.16 s, and a second throw
        // within 0.3 s of the first (a rider still on it) was taken for the first.
        const int NoStamp = 16383;

        public int NetBytes => Rows * 2;

        public void WriteNet(ref NetBlock block)
        {
            Ready();
            for (int row = 0; row < Rows; row++)
            {
                bool lately = upset[row] && Time.time - threwAt[row] < 60f;
                block.U16((upset[row] ? 1 : 0) | (proven[row] ? 2 : 0) | (lately ? stamp[row] : NoStamp) << 2);
            }
        }

        // Not the host: the host's rows, for the pictures (a new round there clears them here).
        public void ReadNet(ref NetBlock block)
        {
            Ready();
            for (int row = 0; row < Rows; row++)
            {
                int v = block.ReadU16(), at = v >> 2;
                upset[row] = (v & 1) != 0;
                bool was = proven[row];
                proven[row] = (v & 2) != 0;
                if (proven[row] && !was) provenAt[row] = Time.time;
                if (!upset[row]) { threwAt[row] = threwBefore[row] = shownAt[row] = float.NegativeInfinity; stamp[row] = NoStamp; continue; }
                if (at == NoStamp || at == stamp[row]) continue;
                stamp[row] = at;
                double ago = (ObstacleClock.Now * 100.0 - at) % NoStamp;
                if (ago > NoStamp - 100) ago -= NoStamp;   // (just ahead of this PC's clock)
                ThrowAt(row, Time.time - (float)(ago * .01), Time.time);
            }
        }

        // ------------------------------------------------------------------ pictures

        void LateUpdate() => PosePicture(Time.time);

        // R1072 12-17 (the user: "다음은 ... 안장말이야 시간 타이밍은 바꿔도 좋으니 애니메이션에 최적화스러운 움직임을 넣어줘"): each
        // knight's saddled horse with bones (KnightStablesDressing.Horses.cs lays it under the knight's figure) plays its clips
        // here - idle; buck while the rump lifts (T.BuckRump), its ears red; fret between an upset one's bucks; bow once a
        // calm one is crossed. The calm and the bucking knight of a row stand alike until then.
        KnightStablesHorse[] horses = new KnightStablesHorse[0];
        Material[] earsRest = new Material[0];
        int earSlot = 1;

        public Transform Figure(int k) => k >= 0 && k < figures.Length ? figures[k] : null;
        public Renderer Ear(int k) => k >= 0 && k < ears.Length ? ears[k] : null;
        public bool HasHorse(int k) => k >= 0 && k < horses.Length && horses[k] != null;
        public KnightStablesHorse Horse(int k) => HasHorse(k) ? horses[k] : null;

        // The knight whose body's middle is nearest `world` (seen from above; none past 1.8 m - half the lanes' spacing).
        public int Nearest(Vector3 world)
        {
            int best = -1;
            float d = float.MaxValue;
            for (int k = 0; k < figures.Length; k++)
            {
                if (figures[k] == null) continue;
                var body = figures[k].Find("KS bucking knight body");
                var mid = body != null ? body.position : figures[k].position;
                float e = new Vector2(mid.x - world.x, mid.z - world.z).sqrMagnitude;
                if (e < d) { d = e; best = k; }
            }
            return d < 1.8f * 1.8f ? best : -1;
        }

        public void UseHorse(int k, KnightStablesHorse horse, int slot)
        {
            int n = figures.Length;
            if (horses.Length != n) { Array.Resize(ref horses, n); Array.Resize(ref earsRest, n); }
            if (k < 0 || k >= n) return;
            horses[k] = horse;
            earSlot = slot;
            earsRest[k] = horse != null ? horse.SlotMaterial(slot) : null;
            // 12-17 5th (the user, a pawn standing in the air beside a saddle: "판정 제대로맞춰"): a horse with colliders of its
            // own is the knight's body now - narrower over its back than the grey box (2.6 x 1.9 x 1 m) was. The grey body keeps
            // its place (Nearest, the pictures) without its collider.
            if (horse != null && horse.Solid && figures[k] != null && figures[k].Find("KS bucking knight body") is Transform body
                && body.TryGetComponent(out Collider grey)) grey.enabled = false;
        }

        // The knights as the rows stand (`time` on the clock the throws were counted on): an upset one lifts its rump (its
        // whole body, the floor of its back with it) as it throws and again every 3 s, ears red; a crossed calm one lowers its
        // head; the rest stand alike.
        public void PosePicture(double time) => Pose(time, true);

        // R1072 12-18 (the user: "출정 나이트도 마찬가지로 뒷발로 찼다가 돌아오는 과정 애니메이션이 갑자기 훅 튀어 자연스럽게
        // 해"): a new buck comes in over BuckIn s, eased, from the pose the knight was in - standing (its first: the buck's
        // head is already going down, as it ends its fretting) or, ridden again before its next buck, its last buck's
        // fretting or bucking; its rump comes down to the new lift from where it was, not in a frame. A client eases in
        // from when the host's throw reached it (ThrowAt). The rest of the "훅" was the clips: ks_r1072_horse_rig.py keyed
        // them at 30 a second in an FBX timed at 24 (every clip 1.25 times as long: the buck cut at 80 %, its hinds still
        // out) and its leg solver turned the short way round only by luck (a hind mixed part way to the ground whirled
        // up over the back) - both fixed there, the FBX made again.
        const float BuckIn = .15f;

        void Pose(double time, bool withHorses)
        {
            Ready();
            for (int row = 0; row < Rows; row++)
                for (int lane = 0; lane < 2; lane++)
                {
                    int k = row * 2 + lane;
                    bool bucking = lane != calm[row], angry = bucking && upset[row];
                    bool bowed = !bucking && proven[row];
                    float rump = 0f, bow = 0f, ago = (float)time - threwAt[row];
                    // R1072 12-19 (the user: "말은 플레이어가 올라가면 1번만 차면 돼 그 뒤로 플레이어가 올라가면 다시 차고 그런식으로 해"): one buck a throw,
                    // fretting after it (no more a buck every 3 s)
                    float u = angry && ago >= 0f && ago < 1e6f ? ago : -1f;   // 0 .. KickBuck: bucking; on: fretting
                    // easing in from the last pose: w 0 .. 1 over BuckIn s from when the throw came in; u0 where the knight
                    // was after its last throw (-1: it stood)
                    float since = (float)time - shownAt[row], w = angry && since >= 0f && since < BuckIn ? T.Ease(since / BuckIn) : 1f;
                    float before = (float)time - threwBefore[row];
                    float u0 = w < 1f && before >= 0f && before < 1e6f ? before : -1f;
                    if (angry)
                    {
                        float was = u0 >= 0f ? T.BuckRump(u0) : 0f;
                        rump = was > 0f ? Mathf.Lerp(was, T.BuckRump(u), w) : T.BuckRump(u);
                    }
                    else if (bowed) bow = 12f;
                    // About its front feet: lifting its rump (by the wire) - about 1.6 m at 32 degrees.
                    if (k < figures.Length && figures[k] != null) figures[k].localRotation = Turn(lane, rump);
                    if (k < heads.Length && heads[k] != null) heads[k].localRotation = Quaternion.Euler(0f, 0f, -bow);
                    var m = angry ? upsetEars : calmEars;
                    if (k < ears.Length && ears[k] != null && m != null) ears[k].sharedMaterial = m;
                    if (!withHorses || k >= horses.Length || horses[k] == null) continue;
                    var h = horses[k];
                    float idle = h.Loop("idle", time);
                    if (angry && u >= 0f && u < T.KickBuck)
                    {
                        if (w >= 1f) h.Pose("buck", u);                                   // again, on from its fretting
                        else if (u0 < 0f) h.Pose("idle", idle, "buck", u, w);              // the first: from standing
                        else if (u0 < T.KickBuck) h.Pose("buck", u0, "buck", u, w);        // thrown again mid-buck
                        else h.Pose("fret", Fret(h, u0), "buck", u, w);                     // thrown again mid-fret
                    }
                    else if (angry) h.Pose("fret", u >= T.KickBuck ? Fret(h, u) : Mathf.Repeat((float)time, h.Length("fret")));
                    else if (bowed) h.Pose("idle", idle, "bow", h.Loop("bow", time), ((float)time - provenAt[row]) / 1.2f);
                    else h.Pose("idle", idle);
                    h.Slot(earSlot, angry && RedEarsOnHorse ? upsetEars : earsRest[k]);
                    h.SeeThroughBody(angry);   // all of it moves while it bucks and frets: the camera looks through it
                }
        }

        // The fretting clip's time `u` s after a throw (it loops from the buck's end on).
        static float Fret(KnightStablesHorse h, float u)
        {
            float length = h.Length("fret");
            return length > 0f ? Mathf.Repeat(u - T.KickBuck, length) : u - T.KickBuck;
        }

        // Edit mode only (the validation's pictures): a row as if it had been tried - its bucking knight upset and `ago`
        // seconds after a throw, its calm one crossed (some seconds ago: its head down).
        public void PretendForPicture(int row, bool bucked, bool crossed, float ago, double time)
        {
            if (Application.isPlaying) return;
            Ready();
            upset[row] = bucked;
            proven[row] = crossed;
            float at = (float)time - ago;
            if (!bucked) threwAt[row] = threwBefore[row] = shownAt[row] = float.NegativeInfinity;
            else if (float.IsInfinity(threwAt[row]) || Mathf.Abs(threwAt[row] - at) > 1e-3f) ThrowAt(row, at, at);   // a new throw
            provenAt[row] = crossed ? (float)time - 5f : float.NegativeInfinity;
        }
    }
}
