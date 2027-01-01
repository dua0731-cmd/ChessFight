using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1038 (2027-01-01, the user's plan for the ultimates, ④ 나이트메어: "F · E의 청동 · 호박색 … 달은 쓰지 마"): the knight's ultimate in
    /// Sword Fight drawn as his skills are, in place of the rings, the drawn arrow and squares, the brands of light and the cracks
    /// along the knight's moves (PawnRushSkillFx.NightmareLook.cs keeps those for anyone else):
    /// <list type="number">
    /// <item>the key: a great horse of amber smoke rears up behind him, its mane torn, only its eyes bright;</item>
    /// <item>a leap: strands of mane stream off him and horses of smoke stay hanging along his way;</item>
    /// <item>where he comes down: hoof prints beaten into the board, boards torn up round them, one thick crescent of his bent
    /// sword; the prints stay until the end;</item>
    /// <item>the last one: the great horse comes down over him and stomps with him, and bursts into smoke.</item>
    /// </list>
    /// The warning is where it was and as big as it was: a round break in the board, its edge red-hot, and the squares of those in it.
    /// Sounds, words, times and the camera as they were. The horse: Tools/make-sword-night-horse.py; its shader SwordUltSmoke.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        const int NmRear = 0, NmLeapPose = 1, NmStompPose = 2;

        sealed class NmHorse
        {
            public BreakPart part;
            public float seed = Random.value * 20f;
            public void Free() => part?.Free();
        }

        sealed class NmHoof
        {
            public BreakPart part;
            public float born, heat, half;
        }

        sealed class NmBreakFx
        {
            public readonly List<NmHoof> hooves = new List<NmHoof>();
            public readonly List<BreakRibbon> mane = new List<BreakRibbon>();
            /// <summary>Where his nape was (w: when), newest last: his mane hangs along it.</summary>
            public readonly List<Vector4> nape = new List<Vector4>();
            /// <summary>On his own screen: the squares he aims at and those of the enemies he can reach, red-hot (the rook's own code draws them).</summary>
            public readonly RrBreakFx squares = new RrBreakFx();
            public BreakRibbon wisp;
            public float born, bornReal, goReal = -1f, goAt = -10f, air = 1f, landedAt = -10f, overAt = -1f, fly;
            public bool great, down;
            public Vector3 way = Vector3.forward, last;
        }

        static readonly int NmFormId = Shader.PropertyToID("_Form"), NmGoneId = Shader.PropertyToID("_Gone"), NmEyesId = Shader.PropertyToID("_Eyes"),
            NmWindId = Shader.PropertyToID("_Wind"), NmTallId = Shader.PropertyToID("_Tall"),
            NmAheadId = Shader.PropertyToID("_Ahead");
        Material matNmSmoke, matNmHoof, matNmStrand;
        Mesh[] nmHorses;
        Quaternion nmHorseTurn = Quaternion.identity;
        bool nmHorseLooked;

        void NmBreakBuild()
        {
            BreakBuild();
            if (nmHorseLooked) return;
            nmHorseLooked = true;
            var shader = Resources.Load<Shader>("SwordFightSkillFx/SwordUltSmoke");
            if (shader != null)
            {
                matNmSmoke = new Material(shader) { name = "Ult break night horse", hideFlags = HideFlags.HideAndDontSave };
                matNmSmoke.EnableKeyword("SMOKE_FIGURE");
                matNmHoof = new Material(shader) { name = "Ult break hoof", hideFlags = HideFlags.HideAndDontSave };
                matNmHoof.EnableKeyword("SMOKE_HOOF");
                matNmHoof.SetFloat("_Cull", (float)CullMode.Off);
                matNmHoof.renderQueue = (int)RenderQueue.Transparent + 13;
                matNmStrand = new Material(shader) { name = "Ult break mane", hideFlags = HideFlags.HideAndDontSave };
                matNmStrand.EnableKeyword("SMOKE_STRAND");
                matNmStrand.SetFloat("_Cull", (float)CullMode.Off);
                materials.Add(matNmStrand);
                materials.Add(matNmSmoke);
                materials.Add(matNmHoof);
            }
            nmHorses = new Mesh[3];
            foreach (var m in Resources.LoadAll<Mesh>("SwordFightSkillFx/NightHorse"))
            {
                int k = m.name.Contains("Rear") ? NmRear : m.name.Contains("Leap") ? NmLeapPose : m.name.Contains("Stomp") ? NmStompPose : -1;
                if (k >= 0) nmHorses[k] = m;
            }
            // Which way it faces, by its eyes (however the file was turned on its way in).
            var leap = nmHorses[NmLeapPose];
            if (leap == null || !leap.isReadable) return;
            var at = leap.vertices;
            var col = leap.colors;
            float eyes = 0f;
            int n = 0;
            for (int i = 0; i < at.Length && i < col.Length; i++)
                if (col[i].g > 0.5f) { eyes += at[i].z; n++; }
            if (n > 0 && eyes / n < leap.bounds.center.z) nmHorseTurn = Quaternion.Euler(0f, 180f, 0f);
        }

        void NmBreakPrewarm(System.Action<Material, Mesh> draw)
        {
            NmBreakBuild();
            draw(matNmSmoke, nmHorses[NmLeapPose]);
            draw(matNmHoof, meshBreakFlat);
            draw(matNmStrand, meshBreakFlat);
        }

        // ---------------------------------------------------------------- smoke

        /// <summary>The smoke of his horse: brown, lit amber from below.</summary>
        void NmPuff(Vector3 at, int count, float spread, float speed, float up, float size, float life, Vector3 push = default)
        {
            for (int i = 0; i < count; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                Color c = Color.Lerp(new Color(0.13f, 0.085f, 0.045f, 0.55f), new Color(0.40f, 0.25f, 0.11f, 0.50f), Random.value);
                smoke.Emit(at + way * Random.Range(0f, spread) + Vector3.up * Random.Range(0.05f, 0.3f), way * speed * Random.Range(0.2f, 1f) + push + Vector3.up * up * Random.Range(0.2f, 1f),
                    size * Random.Range(0.6f, 1.25f), life * Random.Range(0.65f, 1.2f), (Color32)c, Random.Range(-50f, 50f));
            }
        }

        NmHorse NmHorseMake(int pose)
        {
            NmBreakBuild();
            if (matNmSmoke == null || nmHorses[pose] == null) return null;
            var h = new NmHorse { part = BreakMake("night horse", nmHorses[pose], matNmSmoke, BreakKnight) };
            var box = nmHorses[pose].bounds;
            h.part.mr.localBounds = new Bounds(box.center, box.size * 2.2f);   // (torn apart it is wider than it is)
            return h;
        }

        /// <summary>One horse this frame: its hooves at <paramref name="feet"/>, <paramref name="size"/> times a horse; gathered so far
        /// (<paramref name="form"/>), torn so far (<paramref name="gone"/>).</summary>
        void NmHorseLay(NmHorse h, Vector3 feet, Quaternion turn, float size, float form, float gone, float alpha, float eyes, float heat, Vector3 wind)
        {
            if (h == null || h.part.tf == null) return;
            bool on = alpha > 0.005f && form > 0.005f && gone < 0.995f;
            h.part.Show(on);
            if (!on) return;
            h.part.tf.SetPositionAndRotation(feet, turn * nmHorseTurn);
            h.part.tf.localScale = Vector3.one * size;
            BreakPaint(h.part, 1f);
            var b = h.part.block;
            b.SetFloat(BreakAlphaId, Mathf.Clamp01(alpha));
            b.SetFloat(NmFormId, form);
            b.SetFloat(NmGoneId, gone);
            b.SetFloat(NmEyesId, eyes);
            b.SetFloat(BreakHeatId, heat);
            b.SetVector(NmWindId, wind);
            b.SetFloat(NmTallId, size);
            b.SetVector(NmAheadId, turn * Vector3.forward);
            b.SetFloat(BreakSeedId, h.seed);
            b.SetFloat(BreakClockId, RealClock % 600f);
            h.part.Apply();
        }

        // ---------------------------------------------------------------- 1: the key

        void NmBreakCast(UltShow u, NmFx f)
        {
            NmBreakBuild();
            var by = u.by;
            var k = f.broke = new NmBreakFx { born = Clock, bornReal = RealClock };
            if (by == null) return;
            k.way = Flat(by.Facing).sqrMagnitude > 1e-4f ? Flat(by.Facing).normalized : Vector3.forward;
            for (int i = 0; i < 5; i++) k.mane.Add(NmStrand("mane"));

            // The horse behind him: it gathers out of the splits, rears, and is torn away by the wind once he goes (or by itself).
            var horse = NmHorseMake(NmRear);
            Vector3 stood = FloorUnder(by);
            float puffs = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (by == null || horse == null) return false;
                // (By the clock on the wall: the show's own is slowed while the night falls.)
                float leave = k.goReal > 0f ? Mathf.Clamp(k.goReal - k.bornReal, 0.95f, 2.3f) : 2.3f, gone = Mathf.Clamp01((age - leave) / 0.9f);
                if (gone >= 1f || k.down && age > leave) return false;
                if (age < leave) stood = FloorUnder(by);
                bool own = Viewer == by;
                Vector3 face = k.goAt > k.born ? k.way : Flat(by.Facing).sqrMagnitude > 1e-4f ? Flat(by.Facing).normalized : k.way;
                // (On his own screen the eye is behind him too, and it hid him for as long as he aimed: there it rears before him, fainter.)
                float size = own ? 1.35f : 1.6f, form = Smooth01((age - 0.22f) / 0.60f), up = BreakEase(Mathf.Clamp01((age - 0.34f) / 0.55f));
                Vector3 feet = stood + face * (own ? 1.05f : -1.15f) + Vector3.up * 0.02f;
                var turn = Quaternion.LookRotation(face, Vector3.up) * Quaternion.Euler(Mathf.Lerp(38f, 0f, up) + 3f * Mathf.Sin(age * 5f) * up, 0f, 0f);
                NmHorseLay(horse, feet, turn, size, form, gone, own ? 0.55f : 1f, Smooth01((age - 0.62f) / 0.2f), Mathf.Lerp(1.3f, 0.5f, Smooth01((age - 0.6f) / 0.8f)), -face * 0.55f + Vector3.up * 0.30f);
                puffs += dt * (age < 0.2f ? 0f : age < 0.95f ? 46f : gone > 0f ? 40f * (1f - gone) : 14f);
                while (puffs >= 1f)
                {
                    puffs -= 1f;
                    NmPuff(feet + face * Random.Range(-0.6f, 0.5f) * size + Vector3.up * Random.Range(0f, 0.4f + 2.6f * gone), 1, 0.5f * size, 0.7f, 1.3f, 0.8f, 1.2f, -face * 0.5f);
                }
                return true;
            }, () => horse?.Free()) { tick = UltTick.Real });

            // His mane, all the while: strands that hang back along the way his nape went; long and full in the air.
            anims.Add(new Ongoing((age, dt) =>
            {
                if (by == null || u.gone) return false;
                float over = k.overAt >= 0f ? Clock - k.overAt : -1f, fade = over >= 0f ? 1f - over / 0.5f : 1f;
                if (fade <= 0f) return false;
                NmManeLay(u, k, by, dt, fade * Smooth01((RealClock - u.t0Real - 0.55f) / 0.5f));
                NmHoovesLay(k);
                return true;
            }, () =>
            {
                foreach (var m in k.mane) m.Free();
                k.mane.Clear();
                foreach (var h in k.hooves) h.part.Free();
                k.hooves.Clear();
            }) { tick = UltTick.Show });
        }

        void NmManeLay(UltShow u, NmBreakFx k, RagdollPawn by, float dt, float alpha)
        {
            var cam = ViewCamera;
            if (cam == null) return;
            Vector3 face = Flat(by.Facing).sqrMagnitude > 1e-4f ? Flat(by.Facing).normalized : k.way;
            Vector3 nape = HeadOf(by) - face * 0.10f + Vector3.up * 0.05f, side = new Vector3(face.z, 0f, -face.x), eye = cam.transform.position;
            if (dt > 0f || k.nape.Count == 0) k.nape.Add(new Vector4(nape.x, nape.y, nape.z, Clock));
            while (k.nape.Count > 2 && k.nape[1].w < Clock - 0.9f) k.nape.RemoveAt(0);
            bool flying = (by.PlanNote & RagdollPawn.NmFlying) != 0 && u.Playing;
            k.fly = Mathf.MoveTowards(k.fly, flying ? 1f : 0f, dt * (flying ? 9f : 2.6f));
            for (int r = 0; r < k.mane.Count; r++)
            {
                var m = k.mane[r];
                float aside = (r - 2) * 0.5f, own = m.seed * 6.28f, longs = Mathf.Lerp(0.95f, 2.7f, k.fly) * (0.75f + 0.5f * m.seed);
                for (int i = 0; i < BreakRibbon.Points; i++)
                {
                    float s = 1f - i / (BreakRibbon.Points - 1f);   // 0 at his nape .. 1 the strand's end
                    Vector3 p = NmNapeBack(k, s * longs) + Vector3.down * (0.09f * r * (1f - k.fly));
                    float wave = Mathf.Sin(Clock * (4.2f + r * 0.6f) + s * 6.5f + own), lift = Mathf.Cos(Clock * 3.4f + s * 5f + own * 1.7f);
                    p += side * (aside * (0.12f + 0.80f * s) + wave * 0.24f * s) + Vector3.up * (lift * 0.20f * s + (r % 2) * 0.09f * s);
                    p += (-face * (0.78f * s) + Vector3.up * (0.20f * s - 0.34f * s * s)) * (1f - k.fly);
                    m.p[i] = p;
                }
                NmStrandLong(m, longs);
                m.Lay(this, Mathf.Lerp(0.16f, 0.44f, k.fly) * (1f - 0.12f * Mathf.Abs(r - 2)), eye, alpha * Mathf.Lerp(0.70f, 1f, k.fly), 0f, Mathf.Lerp(0.8f, 1.1f, k.fly), 1.1f, 0.35f);
            }
        }

        BreakRibbon NmStrand(string name)
        {
            NmBreakBuild();
            return new BreakRibbon(this, BreakKnight, name, matNmStrand != null ? matNmStrand : matBreakRibbon);
        }

        static void NmStrandLong(BreakRibbon m, float metres) => m.part?.block.SetFloat(BreakReachId, metres);

        /// <summary>Where his nape was <paramref name="metres"/> back along its way.</summary>
        static Vector3 NmNapeBack(NmBreakFx k, float metres)
        {
            var w = k.nape;
            for (int i = w.Count - 1; i > 0; i--)
            {
                float d = Vector3.Distance(w[i - 1], w[i]);
                if (d >= metres) return Vector3.Lerp(w[i], w[i - 1], metres / Mathf.Max(1e-4f, d));
                metres -= d;
            }
            return w.Count > 0 ? (Vector3)w[0] : Vector3.zero;
        }

        // ---------------------------------------------------------------- his own screen: where he would come down

        /// <summary>His aim, in place of the drawn squares, the arrow, the dots and the rings: the square he looks at red-hot at its
        /// edge (more on an enemy he has fastened on), those round it faintly (as far as the stomp takes), the squares of the enemies
        /// he can reach; a strand of his mane along the way through the air.</summary>
        void NmBreakAim(UltShow u, NmFx f, PawnRushSkillParams s, bool shown, float reach, float dt, Camera cam)
        {
            var k = f.broke;
            rrSeen.Clear();
            if (shown)
            {
                var c0 = Cell(f.aim);
                for (int dx = -1; dx <= 1; dx++)
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        bool mid = dx == 0 && dz == 0;
                        NmSquare(u, k, s, c0 + new Vector2Int(dx, dz), f.aim.y, mid ? (f.aimed != null ? 1.3f : 0.85f) : 0.24f, dt);
                    }
            }
            if (f.haveAim && u.Playing)
                foreach (var e in RagdollPawn.All)
                {
                    if (e == null || e == u.by || !Teams.AreEnemies(e.Team, u.by.Team) || e.State != PawnState.Active || u.struckSet.Contains(e)) continue;
                    bool near = Flat(e.Hips.position - u.by.Hips.position).magnitude <= reach + s.nmSnap;
                    NmSquare(u, k, s, Cell(e.FeetPoint), e.FeetPoint.y, near ? 0.62f : 0.22f, dt);
                }
            RrFileDraw(k.squares, rrSeen, dt);
            if (k.wisp == null) k.wisp = NmStrand("aim strand");
            NmStrandLong(k.wisp, 5f);
            float show = shown && cam != null ? 1f : 0f;
            if (show > 0f)
            {
                Vector3 a = u.by.Hips.position + Vector3.up * 0.3f, b = NmCellAt(f.aim) + Vector3.up * 0.1f;
                float across = Flat(b - a).magnitude, high = s.nmHigh + across * s.nmHighPer;
                Vector3 side = Vector3.Cross(Vector3.up, Flat(b - a).normalized);
                for (int i = 0; i < BreakRibbon.Points; i++)
                {
                    float t = i / (BreakRibbon.Points - 1f);
                    k.wisp.p[i] = Vector3.Lerp(a, b, t) + Vector3.up * (4f * high * t * (1f - t)) + side * (0.10f * Mathf.Sin(t * 11f - Clock * 5f) * Mathf.Sin(Mathf.PI * t));
                }
            }
            k.wisp.Lay(this, 0.15f, cam != null ? cam.transform.position : Vector3.zero, 0.75f * show, 0f, f.aimed != null ? 1.4f : 1f, 0.6f, 0.9f);
        }

        void NmSquare(UltShow u, NmBreakFx k, PawnRushSkillParams s, Vector2Int c, float near, float want, float dt)
        {
            Vector3 p = CellFlat(c);
            if (NmOffBoard(s, p)) return;
            float fy = BoardFloor(u, c, near);
            if (float.IsNaN(fy)) return;
            bool again = !rrSeen.Add(c);
            if (!k.squares.file.TryGetValue(c, out var cell))
            {
                var part = BreakMake("aim square", meshBreakFlat, matBreakRim, BreakKnight);
                p.y = fy + 0.029f;
                part.tf.position = p;
                part.tf.localScale = new Vector3(2.4f, 1f, 2.4f);
                cell = (part, 0f);
            }
            // (asked for twice in a frame, by the aim and by who stands there: the hotter)
            cell.heat = again ? Mathf.Max(cell.heat, Mathf.MoveTowards(cell.heat, want, dt * 7f)) : Mathf.MoveTowards(cell.heat, want, dt * 7f);
            k.squares.file[c] = cell;
        }

        /// <summary>He is in the air, or the show is over: the squares cool, the strand goes.</summary>
        void NmBreakAimOff(NmBreakFx k, float dt)
        {
            if (k == null) return;
            if (k.squares.file.Count > 0) RrFileDraw(k.squares, null, dt * 1.5f);
            k.wisp?.part?.Show(false);
        }

        // ---------------------------------------------------------------- 2: a leap

        void NmBreakLeap(UltShow u, NmFx f, Vector3 floor, Vector3 dir, float stomp, float lockAt)
        {
            var k = f.broke;
            var by = u.by;
            var b = BreakOf(u);
            Vector3 way = Flat(dir);
            if (way.sqrMagnitude < 1e-4f && by != null) way = Flat(by.Facing);
            way = way.sqrMagnitude > 1e-4f ? way.normalized : Vector3.forward;
            k.way = way;
            k.goAt = Clock;
            if (k.goReal < 0f) k.goReal = RealClock;
            k.air = f.air;
            k.great = Clock + f.air >= u.t0 + u.air - 0.05f;   // (it comes down after his time is out: the last one)
            // The board kicked back off his hooves.
            BreakStrike(b, floor, 1.25f, 0.8f, 0.35f, 2.2f, 1.4f);
            BreakChips(b, floor, 9, -way * 3f, 5f);
            BreakDust(floor, 12, 0.4f, 3.4f, -way * 1.6f, 0.8f);
            NmPuff(floor, 10, 0.5f, 1.6f, 1f, 0.8f, 1.1f, -way * 1.2f);
            SparkBurst(floor + Vector3.up * 0.1f, 14, BreakSpark(u, true), -way + Vector3.up * 0.5f, 40f, 3f, 9f, 0.5f, 0.04f);
            if (Viewer == by && by != null)
            {
                camKickAt = RealClock;
                camKickFov = 4f;
                camRollKick = 0f;
            }
            if (by == null) return;
            NmLandingBreak(u, k, stomp, lockAt);

            // Horses of smoke left hanging along the way.
            float goAt = k.goAt, air = k.air;
            int left = 0;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (by == null || k.goAt != goAt || age > air) return false;
                float at = 0.20f + 0.24f * left;
                if (left >= 3 || age < air * at) return left < 3;
                NmGhost(by, way, left);
                left++;
                return true;
            }) { tick = UltTick.Show });
            if (k.great) NmGreatHorse(u, k, by, way);
        }

        void NmGhost(RagdollPawn by, Vector3 way, int i)
        {
            var h = NmHorseMake(NmLeapPose);
            if (h == null) return;
            Vector3 v = by.Hips.linearVelocity, look = v.sqrMagnitude > 1f ? v.normalized : way;
            look.y = Mathf.Clamp(look.y, -0.55f, 0.55f);
            var turn = Quaternion.LookRotation(look.normalized, Vector3.up);
            const float size = 0.80f;
            Vector3 at = by.Hips.position - turn * new Vector3(0f, 0.86f, 0.1f) * size, drift = v * 0.10f;
            float life = 0.85f + 0.1f * i;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age >= life) return false;
                float t = age / life;
                NmHorseLay(h, at + drift * age, turn, size, 1f, Smooth01((t - 0.10f) / 0.90f), 0.95f * (1f - t * t), 0f, 0.9f * (1f - t), -look * 0.45f + Vector3.up * 0.12f);
                return true;
            }, h.Free) { tick = UltTick.Show });
        }

        /// <summary>Where he will come down, on every screen, as long and as wide as the red ring before it: the board breaking round,
        /// its edge red-hot; at the lock the squares of those standing in it too.</summary>
        void NmLandingBreak(UltShow u, NmBreakFx k, float stomp, float lockAt)
        {
            var by = u.by;
            var b = BreakOf(u);
            var ring = BreakMake("landing", meshBreakFlat, matBreakRim, BreakKnight);
            float goAt = k.goAt, air = k.air, cold = -1f;
            bool locked = false;
            Vector4 room = BreakRoomOf(b);
            Vector3 at = by.PlanPoint;
            anims.Add(new Ongoing((age, dt) =>
            {
                float left = goAt + air - Clock;
                if (by == null || !u.Playing && left > 0f) return false;
                if (left > 0f && cold < 0f) at = by.PlanPoint;
                else if (cold < 0f) cold = Clock;
                float ago = cold >= 0f ? Clock - cold : 0f;
                if (ago > 0.35f) return false;
                bool now = left <= lockAt;
                float side = stomp * (now ? 1f : Mathf.Lerp(1.7f, 1.05f, Mathf.Clamp01(1f - (left - lockAt) / Mathf.Max(0.1f, air - lockAt)))), half = side + 0.35f;
                ring.tf.position = at + Vector3.up * 0.035f;
                ring.tf.localScale = new Vector3(half * 2f, 1f, half * 2f);
                BreakPaint(ring, 1f);
                ring.block.SetFloat(BreakHalfId, half);
                ring.block.SetVector(BreakThickId, new Vector4(side, 1f, 0f, 0f));
                ring.block.SetVector(BreakBrokenIds[0], room);
                ring.block.SetFloat(BreakHeatId, (now ? 1.15f + 0.30f * Mathf.Abs(Mathf.Sin(Clock * 14f)) : 0.72f) * Smooth01(age / 0.12f) * (1f - ago / 0.35f));
                ring.block.SetFloat(BreakFlareId, 0f);
                ring.block.SetFloat(BreakClockId, RealClock % 600f);
                ring.Show(true);
                ring.Apply();
                if (now && !locked)
                {
                    locked = true;
                    foreach (var p in RagdollPawn.All)
                        if (p != null && p != by && Teams.AreEnemies(p.Team, by.Team) && p.State == PawnState.Active && !u.struckSet.Contains(p) && Flat(p.FeetPoint - at).magnitude <= stomp)
                            BreakRim(u, Cell(p.FeetPoint), lockAt + 0.2f);
                }
                return true;
            }, ring.Free) { tick = UltTick.Show });
        }

        /// <summary>The last leap: the great horse gathers round him in the air, goes down with him, fore hooves first, and bursts as
        /// they strike.</summary>
        void NmGreatHorse(UltShow u, NmBreakFx k, RagdollPawn by, Vector3 way)
        {
            var leap = NmHorseMake(NmLeapPose);
            var stomp = NmHorseMake(NmStompPose);
            float goAt = k.goAt, air = k.air, burst = -1f;
            const float size = 1.5f;
            Vector3 on = by.PlanPoint;
            anims.Add(new Ongoing((age, dt) =>
            {
                float left = goAt + air - Clock;
                if (by == null || k.goAt != goAt) return false;
                if (k.landedAt >= goAt && burst < 0f) { burst = age; on = k.last; }
                if (left < -0.4f && burst < 0f) return false;
                bool own = Viewer == by;
                float alpha = own ? 0.72f : 1f;
                if (burst < 0f)
                {
                    on = by.PlanPoint;
                    float form = Smooth01((age - 0.08f) / 0.4f), fall = Smooth01((0.34f - left) / 0.22f);
                    Vector3 v = by.Hips.linearVelocity, look = v.sqrMagnitude > 1f ? v.normalized : way;
                    look.y = Mathf.Clamp(look.y, -0.5f, 0.5f);
                    var turn = Quaternion.LookRotation(look.normalized, Vector3.up);
                    NmHorseLay(leap, by.Hips.position - turn * new Vector3(0f, 0.92f, own ? -0.5f : 0.15f) * size, turn, size, form, 0f, alpha * (1f - fall), 1f, 0.8f, -look * 0.8f + Vector3.up * 0.1f);
                    var down = Quaternion.LookRotation(way, Vector3.up) * Quaternion.Euler(Mathf.Lerp(-34f, 0f, 1f - Mathf.Clamp01(left / 0.34f)), 0f, 0f);
                    NmHorseLay(stomp, on + Vector3.up * (Mathf.Max(0f, left) * 7f) + way * 0.35f, down, size * 1.05f, 1f, 0f, alpha * fall, 1f, 1f, -way * 0.4f + Vector3.up * 0.6f);
                    return true;
                }
                leap?.part.Show(false);
                float t = (age - burst) / 0.75f;
                if (t >= 1f) return false;
                NmHorseLay(stomp, on + way * 0.35f, Quaternion.LookRotation(way, Vector3.up), size * 1.05f, 1f, Smooth01(t * 1.05f), alpha * (1f - t * t), 1f - t * 9f, 1.8f * (1f - t), Vector3.up * 0.9f);
                return true;
            }, () => { leap?.Free(); stomp?.Free(); }) { tick = UltTick.Show });
        }

        // ---------------------------------------------------------------- 3: where he comes down

        /// <summary>Two hoof prints beaten into the board, their open heels behind him; they stay until the end.</summary>
        void NmHoofPits(UltShow u, NmBreakFx k, Vector3 floor, Vector3 way, float half, float heat)
        {
            if (matNmHoof == null) return;
            var b = BreakOf(u);
            Vector3 side = new Vector3(way.z, 0f, -way.x);
            for (int s = -1; s <= 1; s += 2)
            {
                Vector3 at = floor + side * (half * 0.98f * s) + way * (half * 0.32f * s);
                if (RagdollPawn.DriveFloor(at + Vector3.up, 1.5f, 2.5f) is Vector3 under && Mathf.Abs(under.y - floor.y) < 0.6f) at.y = under.y;
                else continue;
                var part = BreakMake("hoof", meshBreakFlat, matNmHoof, BreakKnight);
                part.tf.SetPositionAndRotation(at + Vector3.up * (0.031f + 0.0015f * (k.hooves.Count % 6)), Quaternion.LookRotation(way, Vector3.up) * Quaternion.Euler(0f, 7f * s + Random.Range(-4f, 4f), 0f));
                part.tf.localScale = new Vector3(half * 3f, 1f, half * 3f);
                part.block.SetFloat(BreakHalfId, half * 1.5f);
                part.block.SetFloat(BreakReachId, half);
                part.block.SetFloat(BreakSeedId, Random.value * 30f);
                part.block.SetVector(BreakRoomId, BreakRoomOf(b));
                k.hooves.Add(new NmHoof { part = part, born = Clock, heat = heat, half = half });
            }
        }

        void NmHoovesLay(NmBreakFx k)
        {
            float over = k.overAt >= 0f ? 1f - (Clock - k.overAt) / 0.35f : 1f;
            foreach (var h in k.hooves)
            {
                float age = Clock - h.born;
                BreakPaint(h.part, 1f);
                h.part.block.SetFloat(BreakAlphaId, Mathf.Clamp01(over));
                h.part.block.SetFloat(BreakHeatId, h.heat * (0.72f * Mathf.Exp(-age / 0.45f) + 0.28f * Mathf.Exp(-age / 2.6f)));
                h.part.block.SetFloat(BreakClockId, RealClock % 600f);
                h.part.Show(over > 0f);
                h.part.Apply();
            }
        }

        /// <summary>One under his hooves: driven into the board, splinters and dust off it (its square's edge goes red-hot).</summary>
        void NmBreakStomp(UltShow u, RagdollPawn target, Vector3 head, Vector3 floor)
        {
            var b = BreakOf(u);
            BreakRim(u, Cell(floor), 0.9f);
            BreakChips(b, floor, 7, Vector3.zero, 5f);
            BreakDust(floor, 10, 0.4f, 3.2f, Vector3.zero, 0.8f);
            NmPuff(head + Vector3.down * 0.2f, 8, 0.25f, 2.2f, 0.4f, 0.6f, 0.8f);
            SparkBurst(head, 18, BreakSpark(u, true), Vector3.up, 80f, 3f, 9f, 0.5f, 0.04f);
        }

        /// <summary>One thick crescent off his bent sword as he comes down with it: overhead, over the front, into the board.</summary>
        void NmCrescent(UltShow u, Vector3 floor, Vector3 way, float size)
        {
            Vector3 right = Vector3.Cross(Vector3.up, way);
            var turn = Quaternion.AngleAxis(-34f, way) * Quaternion.LookRotation(Quaternion.AngleAxis(12f, right) * way, right);
            var moon = BreakMake("crescent", meshBreakMoon, matBreakMoon, BreakKnight);
            moon.tf.SetPositionAndRotation(floor + Vector3.up * (0.75f * size), turn);
            float seed = Random.value * 60f;
            const float run = 0.15f, life = 0.40f;
            anims.Add(new Ongoing((age, dt) =>
            {
                float a = age + 0.02f;
                if (a >= life) return false;
                float k = BreakEase(Mathf.Clamp01(a / run));
                BreakPaint(moon, 1f);
                moon.block.SetFloat(BreakFrontId, Mathf.Lerp(0.9f, 2.35f, k) * size);
                moon.block.SetFloat(BreakHalfId, Mathf.Lerp(0.40f, 0.92f, k));   // (a short, thin arc: a cut. Longer and fatter it stood there like a moon)
                moon.block.SetVector(BreakThickId, new Vector4(Mathf.Lerp(0.22f, 0.40f, k) * size, 0.20f * size, 0f, 0.42f * size));
                moon.block.SetFloat(BreakFlareId, (1f - k) * GameSettings.FlashScale);
                moon.block.SetFloat(BreakBurstId, Mathf.Clamp01((a - run * 0.9f) / (life - run)));
                moon.block.SetFloat(BreakClockId, seed + age);
                moon.Show(true);
                moon.Apply();
                return true;
            }, moon.Free) { tick = UltTick.Show });
        }

        /// <summary>He comes down on someone (<paramref name="hit"/>) or on the bare board.</summary>
        void NmBreakLand(UltShow u, NmFx f, Vector3 floor, int hit)
        {
            var k = f.broke;
            if (k == null) return;
            var b = BreakOf(u);
            Vector3 way = k.way;
            bool fork = hit >= 2, great = k.great && k.landedAt < k.goAt;
            k.landedAt = Clock;
            k.last = floor;
            float r = Params != null ? Params.nmStomp : 1.5f, rest = Mathf.Max(1.2f, u.t0 + u.air - Clock + 0.6f);
            // The night will part along the last of these, and the squares lift from it.
            NmCut(b, floor, way);
            if (hit <= 0 && !great)
            {
                NmHoofPits(u, k, floor, way, 0.42f, 0.45f);
                BreakStrike(b, floor, 1.0f, 0.75f, 0.16f, rest, 0.8f);
                BreakChips(b, floor, 7, way, 3.6f);
                BreakDust(floor, 12, 0.4f, 2.8f, Vector3.zero, 0.8f);
                if (Viewer == u.by && u.by != null)
                {
                    camKickAt = RealClock;
                    camKickFov = 4f;
                    camRollKick = 0f;
                }
                return;
            }
            NmStompBreak(u, k, floor, way, r, fork, great, rest);
            if (Viewer != u.by || u.by == null) return;
            camKickAt = RealClock;
            camKickFov = fork || great ? 10f : 8f;
            camRollKick = 2.5f * camRollSign;
            camRollSign = -camRollSign;
            PawnRushSkillBloom.UltPunch = Mathf.Max(PawnRushSkillBloom.UltPunch, 0.35f);
        }

        void NmStompBreak(UltShow u, NmBreakFx k, Vector3 floor, Vector3 way, float r, bool fork, bool great, float rest)
        {
            var b = BreakOf(u);
            float big = great ? 1.75f : fork ? 1.25f : 1f;
            NmHoofPits(u, k, floor, way, great ? 0.95f : fork ? 0.68f : 0.60f, great ? 1.5f : 1.2f);
            if (k.landedAt == Clock) NmCrescent(u, floor, way, great ? 1.15f : 1f);
            BreakStrike(b, floor, r * 0.75f * big, 1f, 0.45f, rest, 0.8f);
            BreakStrike(b, floor, r * 1.30f * big, 0.72f, 0.18f, rest, 0.8f);
            BreakChips(b, floor, great ? 26 : fork ? 18 : 13, Vector3.zero, great ? 7.5f : 5.5f);
            // Boards torn up round the prints, leaning away from them.
            for (int i = 0, n = great ? 9 : fork ? 6 : 4; i < n; i++)
            {
                float a = (i + Random.Range(-0.3f, 0.3f)) / n * Mathf.PI * 2f;
                var out1 = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                BreakHeave(b, floor + out1 * (r * 0.62f * big * Random.Range(0.85f, 1.15f)), -out1, Random.Range(24f, 46f), Random.Range(0.7f, 1.05f) * (great ? 1.25f : 1f), 0.02f * i, 0.7f + Random.value * 0.5f);
            }
            BreakDust(floor, great ? 34 : 20, 0.7f, great ? 7f : 4.8f, Vector3.zero, great ? 1.3f : 1f);
            NmPuff(floor, great ? 56 : 16, 0.8f, great ? 7.5f : 3.2f, great ? 2.6f : 1.6f, great ? 1.6f : 1f, great ? 1.7f : 1.2f);
            SparkBurst(floor + Vector3.up * 0.2f, great ? 54 : 28, BreakSpark(u, true), Vector3.up, 62f, 4f, great ? 15f : 11f, 0.8f, 0.042f);
            Flare(floor + Vector3.up * 1.1f, BreakInkOf(u).key, great ? 7f : 5f, great ? 14f : 10f, 0.35f);
            if (great) NmTongues(floor, way, r * 2.6f);
        }

        /// <summary>The horse bursting: tongues of its smoke thrown out low over the board.</summary>
        void NmTongues(Vector3 floor, Vector3 way, float far)
        {
            const int n = 9;
            var tongues = new BreakRibbon[n];
            var turns = new float[n];
            for (int i = 0; i < n; i++)
            {
                tongues[i] = NmStrand("burst");
                turns[i] = (i + Random.Range(-0.3f, 0.3f)) / n * Mathf.PI * 2f;
            }
            anims.Add(new Ongoing((age, dt) =>
            {
                float t = age / 0.95f;
                var cam = ViewCamera;
                if (t >= 1f || cam == null) return false;
                float head = far * BreakEase(Mathf.Clamp01(age / 0.55f)), tail = head * Smooth01((age - 0.12f) / 0.7f);
                for (int i = 0; i < n; i++)
                {
                    var d = new Vector3(Mathf.Sin(turns[i]), 0f, Mathf.Cos(turns[i]));
                    var side = new Vector3(d.z, 0f, -d.x);
                    float own = tongues[i].seed;
                    for (int j = 0; j < BreakRibbon.Points; j++)
                    {
                        float s = j / (BreakRibbon.Points - 1f), at = Mathf.Lerp(tail, head * (0.75f + 0.45f * own), s);
                        tongues[i].p[j] = floor + d * (0.3f + at) + side * (Mathf.Sin(s * 5f + own * 9f + age * 4f) * 0.30f * s) + Vector3.up * (0.22f + 0.55f * Mathf.Sin(s * 2.6f + own * 3f) * s + 0.5f * t * s);
                    }
                    NmStrandLong(tongues[i], Mathf.Max(0.5f, head - tail));
                    tongues[i].Lay(this, 0.55f * (0.7f + 0.5f * own) * Mathf.Lerp(0.7f, 1.3f, t), cam.transform.position, 0.9f * (1f - t * t), 0.35f * t, 1.1f - 0.6f * t, 0.6f, 0.9f);
                }
                return true;
            }, () => { foreach (var m in tongues) m.Free(); }) { tick = UltTick.Show });
        }

        static void NmCut(BreakBoard b, Vector3 floor, Vector3 way)
        {
            if (b == null) return;
            b.cutSet = true;
            b.cutA = floor - way * 3.2f + Vector3.up * 2.4f;
            b.cutB = floor + way * 2.2f + Vector3.up * 0.2f;
            b.fanAt = floor;
            b.fanWay = way;
            b.order = c => 0.04f + Flat(c - floor).magnitude / 18f;
        }

        // ---------------------------------------------------------------- 4: the end

        /// <summary>Judged (BreakJudge): if his last landing was not the great horse's (his time ran out on the ground), it comes down
        /// on him now - only the picture, nobody is touched by it.</summary>
        void NmBreakEnd(UltShow u, Vector3 at)
        {
            if (!(u.state is NmFx f) || f.broke == null || f.broke.down) return;
            var k = f.broke;
            bool shown = k.great && k.landedAt >= k.goAt && Clock - k.landedAt < 1.2f;
            k.down = true;
            k.overAt = Clock + 0.05f;
            var by = u.by;
            if (shown || by == null) return;
            Vector3 floor = FloorUnder(by), way = Flat(by.Facing).sqrMagnitude > 1e-4f ? Flat(by.Facing).normalized : k.way;
            NmCut(BreakOf(u), floor, way);
            var b = BreakOf(u);
            const float down = 0.20f;
            if (b != null) b.order = c => down + 0.04f + Flat(c - floor).magnitude / 18f;
            k.overAt = Clock + down + 0.25f;
            var horse = NmHorseMake(NmStompPose);
            bool struck = false;
            anims.Add(new Ongoing((age, dt) =>
            {
                float t = age / down;
                float alpha = Viewer == by ? 0.72f : 1f;
                if (t < 1f)
                {
                    var turn = Quaternion.LookRotation(way, Vector3.up) * Quaternion.Euler(Mathf.Lerp(-42f, 0f, t * t), 0f, 0f);
                    NmHorseLay(horse, floor + way * 0.35f + Vector3.up * (1.5f * (1f - t * t)), turn, 1.58f, Smooth01(t * 2.2f), 0f, alpha, 1f, 1.1f, -way * 0.4f + Vector3.up * 0.5f);
                    return true;
                }
                if (!struck)
                {
                    struck = true;
                    NmStompBreak(u, k, floor, way, Params != null ? Params.nmStomp : 1.5f, false, true, 1.2f);
                    var me = Viewer;
                    Shake(me != null && me == by ? 0.20f : 0.14f * (me != null ? Mathf.Clamp01(1f - Vector3.Distance(me.Hips.position, floor) / 20f) : 0.5f), 0.4f);
                }
                float g = (age - down) / 0.75f;
                if (g >= 1f) return false;
                NmHorseLay(horse, floor + way * 0.35f, Quaternion.LookRotation(way, Vector3.up), 1.58f, 1f, Smooth01(g * 1.05f), alpha * (1f - g * g), 1f - g * 9f, 1.8f * (1f - g), Vector3.up * 0.9f);
                return true;
            }, () => horse?.Free()) { tick = UltTick.Show });
        }

        /// <summary>Over without being judged (knocked out of it): what is on the board goes.</summary>
        void NmBreakOver(NmBreakFx k)
        {
            if (k == null || k.down) return;
            k.down = true;
            k.overAt = Clock;
        }

        void NmBreakClear(NmFx f)
        {
            var k = f.broke;
            if (k == null) return;
            if (k.overAt < 0f) k.overAt = Clock;
            k.down = true;
            foreach (var c in k.squares.file.Values) c.part.Free();
            k.squares.file.Clear();
            k.wisp?.Free();
            k.wisp = null;
            f.broke = null;
        }
    }
}
