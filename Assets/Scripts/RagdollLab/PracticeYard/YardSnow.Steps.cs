using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The snow under everybody's feet (R1159 ③; user 12-25: "이 눈에 대한 느낌을 더 살리고 싶어. 눈을 걷는 거나 발자국이 나는 거나
    /// 이펙트나 사운드나 진짜 눈 속에서 장난치는 것처럼"). Every footfall on this screen creaks ("뽀드득"), treads the snow in, leaves the
    /// print of that very sole (YardSnowPrints) and throws a little of it up behind; a leap takes some along, a landing drives it
    /// out all round, a stop out of a run sprays it ahead, and whoever stands still leaves both feet in it. The soles carry some
    /// out of it: a few white prints on the floor, fainter and fainter. And it is cold: everybody's breath shows.
    ///   When a foot comes down is PawnRushStepSfx's to know, which keeps the legs' time for every pawn, puppets too; where the
    ///   snow answers for a step, the floor's own dry one is not heard. Nothing of it is sent, and nothing about how a pawn moves
    ///   changes: every screen does it by itself, only near its camera.
    /// </summary>
    public sealed partial class YardSnow : PawnRushStepSfx.ISoftGround
    {
        /// <summary>A foot is in the snow from so much of it on (m); how far round a foot it is trodden in (m), and what share of it a
        /// step and a landing leave there.</summary>
        const float Thin = 0.014f, TreadsRound = 0.2f, StepLeaves = 0.45f, LandLeaves = 0.28f;
        /// <summary>From how fast a fall on (m/s) both feet come down in it with a thump, and from how fast it takes snow up with it.</summary>
        const float LandsFrom = 1.7f, LeapsFrom = 1.5f;
        /// <summary>A stop: so much slower (m/s) than a moment ago, and slower than that.</summary>
        const float StopsBy = 1.4f, StopsUnder = 1.2f;
        /// <summary>How far whoever runs drags its toes as a foot leaves the snow (m).</summary>
        const float Drags = 0.07f;
        /// <summary>White prints a pair of soles makes on the floor.</summary>
        const int CarriedOut = 9;
        /// <summary>From the camera (m): prints, powder, breath and what is heard.</summary>
        const float PrintsWithin = 34f, PuffsWithin = 24f, BreathWithin = 11f, HeardWithin = 22f;
        const int StepVoices = 8, StepTakes = 5;
        const float MyStep = 0.48f, TheirStep = 0.36f;

        // A foot that came down, or both, as the legs' clock told of it since the last frame.
        struct Footfall { public Thrower who; public Vector3 over; public bool sprint; public float off; }

        // Where the two soles of a drawn model are: the bones they hang on, and in the bone's space the middle of each, the tip of
        // its toes and its right edge.
        sealed class Soles
        {
            public readonly int[] bone = { -1, -1 };
            public readonly Vector3[] middle = new Vector3[2], tip = new Vector3[2], edge = new Vector3[2];
        }

        readonly List<Footfall> footfalls = new List<Footfall>();
        readonly Dictionary<Mesh, Soles> soles = new Dictionary<Mesh, Soles>();
        readonly List<AudioSource> stepVoices = new List<AudioSource>();
        readonly AudioClip[] walking = new AudioClip[StepTakes], running = new AudioClip[StepTakes];
        AudioClip landed, slide;
        YardSnowPrints prints;
        Vector3 eye;
        bool eyeKnown;
        int nextStepVoice, lastTake;

        /// <summary>For the check: footprints there are now, and made in all; the white ones on the floor likewise; steps the snow has
        /// answered for; leaps, landings and stops in it.</summary>
        public int Prints => prints.Count - prints.Whites;
        public int PrintsMade => prints.Made;
        public int WhitePrints => prints.Whites;
        public int WhitePrintsMade => prints.WhitesMade;
        public int StepsTaken { get; private set; }
        public int Leaps { get; private set; }
        public int Landings { get; private set; }
        public int Stops { get; private set; }
        /// <summary>For the check: how far out of the snow, or in it, the hollow of any print lies (m).</summary>
        public float PrintsOff() => prints.Off();

        /// <summary>For the check and the film: nobody has been in the snow yet.</summary>
        public void FreshSnow()
        {
            foreach (var s in sheets) s.Clear();
            prints.Clear();
            foreach (var t in throwers) { t.carries = 0f; t.planted = false; }
        }

        void BuildSteps()
        {
            prints = new YardSnowPrints(transform, snowLook, SnowThere);
            Own(prints.Mesh);
            for (int i = 0; i < StepVoices; i++)
            {
                var voice = YardEffects.Voice(transform, "Step in the snow", 2.5f, HeardWithin);
                if (voice != null) stepVoices.Add(voice);
            }
            PawnRushStepSfx.Soft = this;
            if (stepVoices.Count == 0 && HeardForFilm == null) return;
            const int rate = 32000;
            var dice = new System.Random(1225);
            for (int i = 0; i < StepTakes; i++)
            {
                walking[i] = Own(YardEffects.Clip("Walk in the snow " + i, YardSnowSounds.Step(rate, .27f + .012f * i, 2, .8f + .1f * i, dice), rate));
                running[i] = Own(YardEffects.Clip("Run in the snow " + i, YardSnowSounds.Step(rate, .165f + .006f * i, 1, .35f + .1f * i, dice), rate));
            }
            landed = Own(YardEffects.Clip("Down into the snow", YardSnowSounds.Land(rate, dice), rate));
            slide = Own(YardEffects.Clip("Slide in the snow", YardSnowSounds.Slide(rate, dice), rate));
        }

        // ------------------------------------------------------------------ told by the legs' clock

        bool PawnRushStepSfx.ISoftGround.Covers(Vector3 at) => Mathf.Abs(at.y) < 0.4f && SnowTop(at) > Thin;

        bool PawnRushStepSfx.ISoftGround.Trodden(RagdollPawn pawn, Vector3 over, bool sprint, float off)
        {
            Vector3 feet = Feet(pawn);
            bool snow = Mathf.Abs(feet.y) < 0.4f && SnowTop(feet) > Thin;
            // (Nobody who takes part: a shadow of a game played before. It is heard, no more.)
            if (!byPawn.TryGetValue(pawn, out var t)) { if (snow) StepSound(pawn, feet, Flat(over).magnitude, 1f, false); return snow; }
            if (t.play.Rolled) return true;   // it goes round in a ball
            if (snow || t.carries > 0f) footfalls.Add(new Footfall { who = t, over = over, sprint = sprint, off = off });
            return snow;
        }

        // ------------------------------------------------------------------ every frame, after the skeletons are drawn

        void Steps(float now, float dt)
        {
            if (dt <= 0f) return;
            var camera = Camera.main;
            eyeKnown = camera != null;
            if (eyeKnown) eye = camera.transform.position;
            foreach (var f in footfalls) Step(f, now);
            footfalls.Clear();
            foreach (var t in throwers) Stride(t, now, dt);
            prints.Step(now);
        }

        float Away(Vector3 at) => eyeKnown ? Vector3.Distance(at, eye) : 0f;

        void Step(in Footfall f, float now)
        {
            var t = f.who;
            var pawn = t.pawn;
            if (pawn == null || pawn.Hips == null || !pawn.isActiveAndEnabled || t.play.Rolled) return;
            float away = Away(pawn.Hips.position), fast = Flat(f.over).magnitude;
            if (away > PrintsWithin) return;
            Vector3 way = fast > 0.2f ? Flat(f.over) / fast : Front(pawn);
            if (f.off > 0f && t.falls > LandsFrom) { Land(t, way * fast, away, now); return; }
            Sole(t, Ahead(t, way), out Vector3 at, out Vector3 toes, out float wide, out float far);
            t.planted = false;
            if (SnowTop(at) <= Thin) { OnTheFloor(t, at, toes, wide, far, way * fast, now); return; }
            float fresh = Fresh(at);
            StepsTaken++;
            t.carries = 1f;
            foreach (var s in sheets) s.Tread(at, TreadsRound, StepLeaves);
            prints.Add(at, toes, wide, far, Mathf.Lerp(0.45f, 1f, fresh), now, Drags * Mathf.InverseLerp(0.4f, 2.6f, fast));
            StepSound(pawn, at, fast, Mathf.Lerp(0.6f, 1f, fresh), t.seat != null && t.seat == course.Local);
            if (away > PuffsWithin) return;
            // It flies up behind: more of it, and higher, the faster it goes and the less it is trodden.
            Vector3 low = new Vector3(at.x, SnowTop(at) + 0.02f, at.z), back = -way;
            float quick = Mathf.InverseLerp(0.6f, 3.6f, fast), much = Mathf.Lerp(0.65f, 1f, fresh);
            Powder(low + back * 0.05f, back * (fast * 0.2f) + Vector3.up * (0.3f + 0.8f * quick), 1 + (int)(2.6f * quick), 0.35f, Mathf.Lerp(0.13f, 0.3f, quick) * much);
            Clods(low, back * (fast * 0.32f) + Vector3.up * (0.8f + 2.3f * quick), (int)(1f + 6f * quick * much + Random.value), 0.3f + 0.5f * quick, Mathf.Lerp(0.015f, 0.026f, quick));
        }

        // Out of the snow, on the floor: what is left on its soles comes off, step by step; and at the first some of it still sits on
        // its shoes.
        void OnTheFloor(Thrower t, Vector3 at, Vector3 toes, float wide, float far, Vector3 going, float now)
        {
            if (t.carries <= 0f) return;
            if (!FeelMap(at + Vector3.up * 0.3f, Vector3.down, 0.55f, out Vector3 floor, out Vector3 normal) || normal.y < 0.96f) return;
            prints.AddWhite(floor, toes, wide, far, Mathf.Lerp(0.4f, 0.95f, t.carries), now);
            if (t.carries > 1f - 1.5f / CarriedOut) Stick(t.pawn.skin, at + toes * (far * 0.45f) + Vector3.up * 0.06f, Vector3.down - toes * 0.4f, 0.62f);
            if (Random.value < t.carries) Clods(floor + Vector3.up * 0.04f, going * 0.25f + Vector3.up * 0.9f, 1 + (int)(2f * t.carries), 0.4f, 0.017f);
            t.carries = t.carries > 1.01f / CarriedOut ? t.carries - 1f / CarriedOut : 0f;
        }

        // Both feet at once, out of a fall.
        void Land(Thrower t, Vector3 going, float away, float now)
        {
            Vector3 middle = Vector3.zero;
            float hard = Mathf.InverseLerp(LandsFrom, 7.5f, t.falls);
            t.falls = 0f;
            bool snow = false;
            for (int side = 0; side < 2; side++)
            {
                Sole(t, side, out Vector3 at, out Vector3 toes, out float wide, out float far);
                middle += at * 0.5f;
                if (SnowTop(at) <= Thin) continue;
                snow = true;
                foreach (var s in sheets) s.Tread(at, TreadsRound + 0.08f, LandLeaves);
                prints.Add(at, toes, wide * 1.06f, far * 1.06f, 1f, now);
            }
            if (!snow) return;
            Landings++;
            t.carries = 1f;
            t.planted = true;
            middle.y = SnowTop(middle);
            Sound(landed, middle, Mathf.Lerp(0.32f, 0.85f, hard), Mathf.Lerp(1.12f, 0.84f, hard) * Pitch(t.pawn));
            if (away > PuffsWithin) return;
            // A ring of it, low over the ground, and clods out of the hole.
            int round = 8 + (int)(6f * hard);
            for (int i = 0; i < round; i++)
            {
                Vector3 side = Quaternion.Euler(0f, 360f * i / round + Random.Range(-10f, 10f), 0f) * Vector3.forward;
                Powder(middle + side * 0.2f, side * (1.7f + 2.3f * hard) + going * 0.2f + Vector3.up * (0.6f + 0.7f * hard), 1, 0.25f, 0.3f + 0.2f * hard);
                Clods(middle + side * 0.14f, side * (0.8f + 1.1f * hard) + going * 0.25f + Vector3.up * (1.5f + 1.5f * hard), (int)(1f + 1.6f * hard + Random.value), 0.4f, 0.019f + 0.013f * hard);
            }
        }

        // Between its steps: it leaps, it stops short, it stands there, it breathes.
        void Stride(Thrower t, float now, float dt)
        {
            var pawn = t.pawn;
            if (pawn == null || pawn.Hips == null || !pawn.isActiveAndEnabled || t.play.Rolled) { t.inSnow = t.walked = false; return; }
            Vector3 hips = pawn.Hips.position, moved = hips - t.stood;
            t.stood = hips;
            if (!t.walked || moved.sqrMagnitude > 2.25f)
            {
                // The first look at it, or it was put somewhere else.
                t.walked = true;
                t.pace = Vector3.zero;
                t.rises = t.falls = t.quick = t.still = 0f;
                return;
            }
            t.pace = Vector3.Lerp(t.pace, moved / dt, 1f - Mathf.Exp(-dt / 0.05f));
            t.rises = Mathf.Lerp(t.rises, moved.y / dt, 1f - Mathf.Exp(-dt / 0.02f));   // (sooner than its pace, and over more than one step of the physics)
            t.falls = Mathf.Max(t.falls - 11f * dt, -t.pace.y);
            float fast = Flat(t.pace).magnitude;
            t.quick = Mathf.Max(fast, t.quick - 5f * Mathf.Min(dt, 0.05f));   // how fast it went a moment ago (one long frame does not forget it)
            if (fast > 1f) t.went = Flat(t.pace) / fast;
            Breathe(t, now, fast);
            Settle(t, now, dt, fast);
            Vector3 feet = Feet(pawn);
            float snow = Mathf.Abs(feet.y) < 0.6f ? SnowTop(feet) : 0f;
            bool upright = pawn.State != PawnState.Ragdoll && !pawn.Diving, within = snow > Thin && feet.y < snow + 0.03f, before = t.inSnow;
            t.inSnow = within;
            if (before && !within && upright && snow > Thin && t.rises > LeapsFrom && now - t.leaptAt > 0.4f) Leap(t, feet, snow, now);
            if (!within || !upright) { t.still = 0f; return; }
            if (t.quick - fast > StopsBy && fast < StopsUnder && now - t.stoppedAt > 0.7f) Stop(t, feet, snow, now);
            t.still = fast < 0.14f ? t.still + dt : 0f;
            if (t.still > 0.22f && !t.planted) Plant(t, now);
        }

        void Leap(Thrower t, Vector3 feet, float snow, float now)
        {
            t.leaptAt = now;
            t.planted = false;
            Leaps++;
            if (Away(feet) > PuffsWithin) return;
            Vector3 low = new Vector3(feet.x, snow + 0.03f, feet.z), going = Flat(t.pace);
            Powder(low, going * 0.3f + Vector3.up * 1.2f, 5, 0.7f, 0.28f);
            Clods(low, going * 0.5f + Vector3.up * 2.5f, 7, 0.8f, 0.023f);
            Sound(crumble, low, 0.16f, 1.25f * Pitch(t.pawn));
        }

        void Stop(Thrower t, Vector3 feet, float snow, float now)
        {
            t.stoppedAt = now;
            float hard = Mathf.InverseLerp(StopsBy, 3.6f, t.quick);
            t.quick = 0f;
            Stops++;
            if (Away(feet) > PuffsWithin) return;
            Vector3 low = new Vector3(feet.x, snow + 0.02f, feet.z) + t.went * 0.12f, across = Vector3.Cross(Vector3.up, t.went);
            for (int i = -2; i <= 2; i++)
            {
                Vector3 fan = (t.went + across * (0.3f * i)).normalized;
                Powder(low + across * (0.07f * i), fan * (1.7f + 2f * hard) + Vector3.up * (0.7f + 0.6f * hard), hard > 0.5f ? 2 : 1, 0.35f, 0.24f + 0.13f * hard);
                Clods(low + across * (0.07f * i), fan * (1.3f + 1.4f * hard) + Vector3.up * (1.5f + 1.1f * hard), 2 + (int)(2f * hard), 0.5f, 0.02f + 0.009f * hard);
            }
            Sound(slide, low, 0.2f + 0.25f * hard, Random.Range(0.95f, 1.1f) * Pitch(t.pawn));
        }

        // It has come to stand: both its feet are in the snow, and stay behind when it goes.
        void Plant(Thrower t, float now)
        {
            t.planted = true;
            if (Away(t.stood) > PrintsWithin) return;
            for (int side = 0; side < 2; side++)
            {
                Sole(t, side, out Vector3 at, out Vector3 toes, out float wide, out float far);
                if (SnowTop(at) <= Thin) continue;
                float fresh = Fresh(at);
                foreach (var s in sheets) s.Tread(at, TreadsRound, StepLeaves);
                prints.Add(at, toes, wide, far, Mathf.Lerp(0.45f, 1f, fresh), now);
                t.carries = 1f;
            }
        }

        // Its breath in the cold: slow and small as it stands, quick and thick after a run.
        void Breathe(Thrower t, float now, float fast)
        {
            t.winded = Mathf.MoveTowards(t.winded, Mathf.InverseLerp(1.5f, 3.6f, fast), Time.deltaTime * (fast > 1.5f ? 0.3f : 0.1f));
            if (now < t.breathAt) return;
            bool first = t.breathAt <= 0f;
            t.breathAt = now + Mathf.Lerp(3.3f, 1.05f, t.winded) * Random.Range(0.85f, 1.2f);
            var pawn = t.pawn;
            if (first || t.play.Buried || pawn.Diving || pawn.State == PawnState.Ragdoll || (pawn.skin != null && !pawn.skin.enabled) || Away(t.stood) > BreathWithin) return;
            var head = pawn.bodies[(int)BodyId.Head];
            Vector3 front = head.rotation * Vector3.forward, mouth = head.position + head.rotation * new Vector3(0f, 0.13f * RagdollPawn.PieceHeightOverPawn(pawn.Piece), 0.21f);
            for (int i = 0; i < 3 + (int)(2.5f * t.winded); i++) Breath(mouth + front * (0.03f * i), Flat(t.pace) * 0.75f + front * (0.42f + 0.12f * i) + Vector3.up * 0.14f, Mathf.Lerp(0.42f, 0.62f, t.winded));
        }

        void Breath(Vector3 at, Vector3 way, float thick)
        {
            if (mist == null) return;
            mist.Emit(new ParticleSystem.EmitParams
            {
                position = at + Random.insideUnitSphere * 0.015f, velocity = way + Random.insideUnitSphere * 0.07f, startSize = Random.Range(0.075f, 0.12f), startLifetime = Random.Range(0.9f, 1.35f),
                startColor = new Color(1f, 1f, 1f, thick), rotation = Random.Range(0f, 360f),
            }, 1);
        }

        // ------------------------------------------------------------------ holes in it

        /// <summary>For the check: handfuls that came out of the snow, and balls that went into it, as this screen has shown them.</summary>
        public int Scoops { get; private set; }
        public int Sunk { get; private set; }

        // A hole in the snow there, half so wide and so long that way (m), the snow round it pressed down so far out and to so much
        // of it (YardSnowSheet.Tread).
        bool Hole(Vector3 at, Vector3 way, float wide, float far, float round, float leaves, float drag = 0f)
        {
            if (SnowTop(at) <= Thin || Away(at) > PrintsWithin) return false;
            foreach (var s in sheets) s.Tread(at, round, leaves);
            prints.Add(at, way, wide, far, 1f, Time.time, drag);
            return true;
        }

        // A ball has fallen into the snow: down it goes to the floor, and the hole is where it went in, longer the flatter it came.
        void Sink(Vector3 at, Vector3 speed)
        {
            Vector3 flat = Flat(speed);
            float along = flat.magnitude, deep = SnowTop(at);
            if (at.y > deep + 0.05f) return;   // (on something that stands in it)
            Vector3 into = at - flat * Mathf.Min(deep * 0.6f / Mathf.Max(0.5f, -speed.y), 0.3f / Mathf.Max(0.3f, along));
            if (!Hole(into, flat, 0.08f, 0.08f + Mathf.Min(0.035f, along * 0.003f), 0.18f, 0.5f, Mathf.Min(0.06f, along * 0.005f))) return;
            Sunk++;
            into.y = SnowTop(into);
            Powder(into, Vector3.up * 1.7f + flat * 0.06f, 6, 0.6f, 0.36f);
            Clods(into, Vector3.up * 2.4f + flat * 0.05f, 6, 0.9f, 0.022f);
            Sound(crunch, into, 0.55f, 0.72f);
        }

        // ------------------------------------------------------------------ the soles

        // The foot that is further on, that way; where neither is, the one that was not the last.
        static int Ahead(Thrower t, Vector3 way)
        {
            var bodies = t.pawn.bodies;
            float lead = Vector3.Dot(bodies[(int)BodyId.FootR].position - bodies[(int)BodyId.FootL].position, way);
            return t.foot = lead > 0.02f ? 1 : lead < -0.02f ? 0 : 1 - t.foot;
        }

        // The middle of a drawn sole (0 the left one), which way its toes point, level, and half its width and length (m).
        void Sole(Thrower t, int side, out Vector3 at, out Vector3 toes, out float wide, out float far)
        {
            var skin = t.pawn.skin;
            if (skin != null && skin.sharedMesh != t.shod)
            {
                t.shod = skin.sharedMesh;
                var bones = skin.bones;
                t.soles = t.shod != null ? SolesOf(t, t.shod, bones) : null;
                for (int i = 0; i < 2; i++) t.feet[i] = t.soles != null && t.soles.bone[i] >= 0 ? bones[t.soles.bone[i]] : null;
            }
            var foot = t.feet[side];
            if (t.soles != null && foot != null)
            {
                at = foot.TransformPoint(t.soles.middle[side]);
                Vector3 tip = foot.TransformPoint(t.soles.tip[side]) - at;
                far = Mathf.Clamp(tip.magnitude, 0.03f, 0.16f);
                wide = Mathf.Clamp((foot.TransformPoint(t.soles.edge[side]) - at).magnitude, 0.02f, 0.12f);
                toes = Flat(tip);
            }
            else
            {
                var body = t.pawn.bodies[(int)(side == 0 ? BodyId.FootL : BodyId.FootR)];
                toes = Flat(body.rotation * Vector3.forward);
                at = body.position + toes * 0.03f;
                wide = 0.05f;
                far = 0.075f;
            }
            toes = toes.sqrMagnitude > 1e-6f ? toes.normalized : Front(t.pawn);
        }

        // The lower part of what each foot's bone carries whole, once for every mesh.
        Soles SolesOf(Thrower t, Mesh mesh, Transform[] bones)
        {
            if (soles.TryGetValue(mesh, out var known)) return known;
            var found = soles[mesh] = new Soles();
            if (t.sync == null || !mesh.isReadable) return found;
            var points = mesh.vertices;
            var weights = mesh.boneWeights;
            var binds = mesh.bindposes;
            if (weights.Length != points.Length) return found;
            foreach (var e in t.sync.entries)
            {
                int side = e.driverA == (int)BodyId.FootL ? 0 : e.driverA == (int)BodyId.FootR ? 1 : -1, bone = side >= 0 && e.setPosition ? System.Array.IndexOf(bones, e.bone) : -1;
                if (bone < 0 || bone >= binds.Length) continue;
                // The body's right, up and front in the bone's space (the bone is drawn at its body's turn times this one).
                Quaternion back = Quaternion.Inverse(e.rotationOffset);
                Vector3 right = back * Vector3.right, up = back * Vector3.up, front = back * Vector3.forward, least = Vector3.one * float.MaxValue, most = -least;
                Vector3 In(int i) { var p = binds[bone].MultiplyPoint3x4(points[i]); return new Vector3(Vector3.Dot(p, right), Vector3.Dot(p, up), Vector3.Dot(p, front)); }
                bool Of(int i) => weights[i].weight0 >= .6f && weights[i].boneIndex0 == bone;
                float sole = float.MaxValue, instep = float.MinValue;
                for (int i = 0; i < points.Length; i++) if (Of(i)) { float y = In(i).y; sole = Mathf.Min(sole, y); instep = Mathf.Max(instep, y); }
                if (sole >= instep) continue;
                for (int i = 0; i < points.Length; i++)
                {
                    if (!Of(i)) continue;
                    var p = In(i);
                    if (p.y > Mathf.Lerp(sole, instep, .55f)) continue;
                    least = Vector3.Min(least, p);
                    most = Vector3.Max(most, p);
                }
                Vector3 middle = (least + most) * .5f, half = (most - least) * .5f;
                found.bone[side] = bone;
                found.middle[side] = right * middle.x + up * sole + front * middle.z;
                found.tip[side] = found.middle[side] + front * half.z;
                found.edge[side] = found.middle[side] + right * half.x;
            }
            return found;
        }

        // ------------------------------------------------------------------ and heard

        // How much of the snow is still untrodden there.
        float Fresh(Vector3 at)
        {
            float fresh = 0f;
            foreach (var s in sheets) fresh = Mathf.Max(fresh, s.Fresh(at.x, at.z));
            return fresh;
        }

        // The heavier the piece the deeper it creaks.
        static float Pitch(RagdollPawn pawn) => pawn.Piece switch
        {
            PieceKind.Rook => 0.8f,
            PieceKind.King => 0.84f,
            PieceKind.Knight => 0.89f,
            PieceKind.Queen => 0.92f,
            PieceKind.Bishop => 0.95f,
            _ => 1.04f,
        };

        void StepSound(RagdollPawn pawn, Vector3 at, float fast, float loud, bool mine)
        {
            if (stepVoices.Count == 0 && HeardForFilm == null || Away(at) > HeardWithin) return;
            var takes = fast > 1.7f ? running : walking;
            lastTake = (lastTake + Random.Range(1, StepTakes)) % StepTakes;   // never the same one twice
            float pitch = Pitch(pawn) * Random.Range(0.94f, 1.06f);
            loud *= (mine ? MyStep : TheirStep) * Mathf.Lerp(0.8f, 1.1f, Mathf.InverseLerp(0.8f, 3.6f, fast));
            HeardForFilm?.Invoke(takes[lastTake].name, at, loud, pitch, new Vector2(2.5f, HeardWithin));
            if (stepVoices.Count == 0) return;
            var voice = stepVoices[nextStepVoice++ % stepVoices.Count];
            voice.transform.position = at;
            voice.pitch = pitch;
            voice.PlayOneShot(takes[lastTake], loud * GameSettings.Effects);
        }
    }
}
