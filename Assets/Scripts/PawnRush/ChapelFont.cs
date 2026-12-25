using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using ChessFight.ProtectKing;
using UnityEngine;
using RC = ChessFight.Network.RoyalChapelRules;

namespace ChessFight.PawnRush
{
    // ① One of the font's floating dishes (R1186 v3, 12-23; v8, 12-25: or one of the marble shells of the wide ring round them, which has no
    // candles and changes no ring). It goes round the font on the shared clock, back and forth with the whirl (v9), and changes
    // rings by the round's timetable (RoyalChapelRules.DishAtTime, its own turn with it, like a horse on a carousel); its
    // candles flare before it turns in or out and until it is half way there; its rim blinks red before it carries whoever is on it
    // into a wall of water, and as long as it is in it. It leans to where its riders' weight lies (`lean`, which
    // ChapelFont judges and sends). Riders are carried as on any obstacle (IMovingSurface); leaning past SlipFrom, the wax round
    // its edge (SlipIn out) carries whoever stands on it down the lean, off the dish.
    //   The body's origin is the middle of the dish's top; its parent is the font (its middle, the section's axes).
    public sealed class ChapelDish : ChapelMover, IMovingSurface
    {
        [SerializeField] int dish;
        [SerializeField] Renderer wax;      // the edge's warning, shown while it is slippery, blinking before a wall of water
        [SerializeField] Renderer[] flames = new Renderer[0];   // its candles' flare

        public int Index => dish;
        // The lean shown now: which way is down in the dish's own frame (x to its right, y out from the font's middle), its
        // length the degrees.
        public Vector2 Lean { get; private set; }
        public bool Slippery => Lean.magnitude >= (float)RC.SlipFrom;

        public void Configure(ChapelRound seed, int index, Renderer edge, Renderer[] flare)
        {
            round = seed;
            dish = index;
            wax = edge;
            flames = flare;
        }

        // Whether its candles flare now; whether it is about to go through a wall of water, or in it.
        public bool Flares { get; private set; }
        public bool NearsWall { get; private set; }

        void Update()
        {
            double now = ObstacleClock.Now;
            Flares = RC.DishTurns(now, Seed, dish);
            foreach (var flame in flames)
                if (flame != null && flame.enabled != Flares) flame.enabled = Flares;
            NearsWall = RC.DishNearsWall(now, Seed, dish);
            Edge(now);
        }

        void Edge(double now)
        {
            bool red = Slippery || NearsWall && RoyalVaultRules.Blink(now);
            if (wax != null && wax.enabled != red) wax.enabled = red;
        }

        public void LeanTo(Vector2 want, float rate, float dt)
        {
            Lean = Vector2.MoveTowards(Lean, want, rate * dt);
            Edge(ObstacleClock.Now);
        }

        protected override void Evaluate(double time, out Vector3 position, out Quaternion rotation)
        {
            var frame = transform.parent;
            var state = RC.DishAtTime(time, Seed, dish);
            RC.FontPoint(state.Angle, state.Out, out double x, out double z);
            var local = new Vector3((float)(x - RC.FontX), (float)RC.DishTop, (float)(z - RC.FontZ));
            float degrees = Lean.magnitude;
            var turn = Quaternion.Euler(0f, (float)state.Angle, 0f);
            if (degrees > 1e-3f) turn *= Quaternion.AngleAxis(degrees, new Vector3(Lean.y, 0f, -Lean.x) / degrees);
            position = frame != null ? frame.TransformPoint(local) : local;
            rotation = frame != null ? frame.rotation * turn : turn;
        }

        // The wax's pull at a world point: down the lean, past SlipIn, for whoever stands on the dish.
        Vector3 SlipAt(Vector3 worldPoint)
        {
            if (!Slippery) return Vector3.zero;
            var at = transform.InverseTransformPoint(worldPoint);
            float r = new Vector2(at.x, at.z).magnitude;
            if (at.y < 0f || r > (float)RC.DishR + .1f) return Vector3.zero;
            float speed = (float)RC.Slip(Lean.magnitude, r);
            return speed <= 0f ? Vector3.zero : transform.TransformDirection(new Vector3(Lean.x, 0f, Lean.y).normalized) * speed;
        }

        Vector3 IMovingSurface.PointVelocity(Vector3 worldPoint) => PointVelocity(worldPoint) + SlipAt(worldPoint);

        // A rider turns with the dish's way round the font, not with the lean.
        Quaternion IMovingSurface.DeltaRotation => Quaternion.AngleAxis((float)RC.DishAtTime(ObstacleClock.Now, Seed, dish).Rate * Time.fixedDeltaTime, Vector3.up);
    }

    // ① The font (R1186 v3): what its water, its dishes' riders and its angel do. On the PC that simulates the characters:
    //   the lean    each dish's riders and where they stand give the lean it moves towards (RoyalChapelRules.TiltFor); a byte
    //               a dish is sent, and the other PCs lean theirs after it.
    //   the lives   the water is a KillVolume (whoever falls in goes back to his checkpoint, as anywhere on the course), and so are the
    //               two walls of it that come down from the channels (v9): whoever is carried into one, or leaps at it, is knocked over
    //               and swept off backwards. Each fall lights one of the angel's candles.
    //   the jet     the fifth sends it up: it rises for JetWarn, blows for JetBlow, and whoever is on the basin then is carried up
    //               to the terrace before the doors (Launch: straight up, then over, and aimed again whenever he strays from it: limp,
    //               getting up, knocked), once a blow. The phase, how long it has been in it and the lives left over are two bytes.
    // The dishes' ways and the pictures are the clock's, alike on every PC. This object: the font's middle at the section's
    // height 0, the section's axes.
    public sealed class ChapelFont : MonoBehaviour, ISectionPart, ISectionNetPart
    {
        [SerializeField] ChapelRound round;
        [SerializeField] ChapelDish[] dishes = new ChapelDish[0];
        [SerializeField] Renderer face, onward, back;       // the pool's water, the whirl's marks on it as it runs forward and back
        [SerializeField] Transform jet;
        [SerializeField] KillVolume water;
        [SerializeField] KillVolume[] walls = new KillVolume[0];

        const float JetFull = 7.5f;

        // Someone the jet has hold of: from where, when and how fast it last sent him (about the font), when he turns over
        // towards the terrace, when he is to be down and where, and the skills he had used by then.
        struct Ride
        {
            public ICharacterDriver Who;
            public Vector3 From, Speed;
            public double At, Turn, Down, LandX, LandZ;
            public bool Over;
            public int Skills;
        }
        // JetOff m off his arc a rider is aimed again; JetGone off it in one step he was put somewhere else (a respawn).
        const float JetOff = .3f, JetGone = 1.6f;

        readonly List<Ride> rides = new List<Ride>();
        readonly List<ICharacterDriver> near = new List<ICharacterDriver>();
        readonly HashSet<ICharacterDriver> thrown = new HashSet<ICharacterDriver>();
        readonly Dictionary<ICharacterDriver, float> drowned = new Dictionary<ICharacterDriver, float>();
        readonly Vector2[] want = new Vector2[RC.DishCount], weight = new Vector2[RC.DishCount];
        readonly int[] riders = new int[RC.DishCount];
        int phase = RC.JetRest, souls;      // the lives taken and not yet spent
        float phaseAt;                      // Time.time the phase began

        // Lives the water has taken (of them by its walls), times the jet has blown and pawns it has thrown since the round began (on this PC).
        public int Drowned { get; private set; }
        public int Swept { get; private set; }
        public int Blows { get; private set; }
        public int Thrown { get; private set; }
        public int Phase => phase;
        public int Souls => souls;
        public float Since => phase == RC.JetRest ? 0f : Time.time - phaseAt;
        public RC.Cue JetCue => RC.JetCue(phase);
        public RC.Cue SoulCue(int k) => RC.SoulCue(k, phase, souls);

        int Seed => round != null ? round.Seed : 1;
        public ChapelDish Dish(int i) => dishes[i];
        public int Riders(int dish) => riders[dish];

        public void Configure(ChapelRound seed, ChapelDish[] all, KillVolume pool, KillVolume[] curtains, Renderer poolFace, Renderer marksOn, Renderer marksBack, Transform jetPicture)
        {
            round = seed;
            dishes = all;
            water = pool;
            walls = curtains;
            face = poolFace;
            onward = marksOn;
            back = marksBack;
            jet = jetPicture;
        }

        public void OnSection(PawnRushSection section)
        {
            Drowned = Swept = Blows = Thrown = souls = 0;
            thrown.Clear();
            rides.Clear();
            drowned.Clear();
            Enter(RC.JetRest, Time.time);
            for (int i = 0; i < want.Length; i++) want[i] = Vector2.zero;
            foreach (var d in dishes)
                if (d != null) d.LeanTo(Vector2.zero, 1e6f, 1f);
        }

        void OnEnable() => KillVolume.Entered += OnFall;
        void OnDisable() => KillVolume.Entered -= OnFall;

        // The water takes a life. Once a fall: whoever bobs out of the volume with every limb and in again before he is put back
        // has not died twice.
        const float OneFall = 2f;

        void OnFall(ICharacterDriver who, KillVolume volume)
        {
            if (volume == null || !ObstacleClock.Authority) return;
            bool wall = System.Array.IndexOf(walls, volume) >= 0;
            if (volume != water && !wall) return;
            if (drowned.TryGetValue(who, out float at) && Time.time - at < OneFall) return;
            drowned[who] = Time.time;
            Drowned++;
            souls++;
            if (!wall) return;
            Swept++;
            Sweep(who, volume.transform);
        }

        // Out of the curtain on the side he came at it from, off his dish: the wall's own frame has it along z. What speed he
        // had into it is gone first: whoever leaps at it is thrown back too, not only knocked down on its far side.
        void Sweep(ICharacterDriver who, Transform wall)
        {
            if (who == null || who is Object o && o == null || who.FollowTarget == null) return;
            float side = wall.InverseTransformPoint(ChapelReach.Hips(who)).x >= 0f ? 1f : -1f;
            var pawn = ChapelReach.Part<IMiniGamePawn>(who);
            float into = pawn != null ? -side * wall.InverseTransformDirection(pawn.HipsVelocity).x : 0f;
            ChapelReach.Hit(who, this, wall.TransformDirection(new Vector3(side * (float)RC.SweepBack, (float)RC.SweepUp, 0f)), (float)RC.SweepDown);
            if (into > 0f) pawn.AddVelocity(wall.TransformDirection(new Vector3(side * into, 0f, 0f)));
        }

        // The checks' way to light the candles without anybody falling.
        public void Pay(int lives) => souls += lives;

        void Enter(int newPhase, float at)
        {
            phase = newPhase;
            phaseAt = at;
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            bool judge = ObstacleClock.Authority;
            if (judge)
            {
                double now = ObstacleClock.Now;
                ChapelReach.Near(transform.position, (float)RC.WaterR + 1.5f, near);
                Weigh();
                Carry(now);
                Spend(Time.time);
                if (phase == RC.JetBlowing) Jet(now);
            }
            for (int i = 0; i < dishes.Length; i++)
                if (dishes[i] != null) dishes[i].LeanTo(want[i], (float)RC.TiltRate * (judge ? 1f : 2f), dt);
        }

        // Who stands on which dish, and the lean that asks for.
        void Weigh()
        {
            for (int i = 0; i < riders.Length; i++)
            {
                riders[i] = 0;
                weight[i] = Vector2.zero;
            }
            foreach (var who in near)
            {
                Vector3 hips = ChapelReach.Hips(who);
                for (int i = 0; i < dishes.Length; i++)
                {
                    var at = dishes[i].transform.InverseTransformPoint(hips);
                    if (at.y < -.1f || at.y > 1f || at.x * at.x + at.z * at.z > (RC.DishR + .1) * (RC.DishR + .1)) continue;
                    riders[i]++;
                    weight[i] += new Vector2(at.x, at.z) * GalleryKit.Weight(who);
                    break;
                }
            }
            for (int i = 0; i < want.Length; i++)
            {
                RC.TiltFor(riders[i], weight[i].x, weight[i].y, out double x, out double z);
                want[i] = new Vector2((float)x, (float)z);
            }
        }

        // Five lives send the jet up; it blows, and what more the water took meanwhile stays for the next.
        void Spend(float now)
        {
            if (phase == RC.JetRest)
            {
                if (souls >= RC.JetSouls) Enter(RC.JetRising, now);
                return;
            }
            double length = RC.JetPhaseSeconds(phase);
            if (now - phaseAt < length) return;
            if (phase == RC.JetRising)
            {
                souls -= RC.JetSouls;
                Blows++;
                thrown.Clear();
                Enter(RC.JetBlowing, phaseAt + (float)length);
            }
            else Enter(RC.JetRest, now);
        }

        // Whoever is on the basin while it blows goes up, once.
        void Jet(double now)
        {
            foreach (var who in near)
            {
                var at = transform.InverseTransformPoint(ChapelReach.Hips(who));
                if (at.x * at.x + at.z * at.z > (RC.BasinR + .1) * (RC.BasinR + .1) || at.y < RC.BasinTop - .1 || at.y > RC.BasinTop + 1.8 || !thrown.Add(who)) continue;
                var pawn = ChapelReach.Part<IMiniGamePawn>(who);
                var ride = new Ride { Who = who, From = at, Speed = Vector3.up * (float)RC.JetUp, At = now, Turn = now + RC.JetLift, Skills = pawn != null ? pawn.SkillUses : 0 };
                ride.Down = now + RC.JetRide(at.x + RC.FontX, at.y, at.z + RC.FontZ, out ride.LandX, out ride.LandZ, out _);
                ChapelReach.Launch(who, transform.TransformDirection(ride.Speed));
                rides.Add(ride);
                Thrown++;
            }
        }

        // The riders on their way: over to the terrace once they are clear of the angel, and held to it till they are all but
        // down. One who uses a skill on the way goes where that takes him.
        void Carry(double now)
        {
            for (int i = rides.Count - 1; i >= 0; i--)
            {
                var ride = rides[i];
                float since = (float)(now - ride.At);
                double left = ride.Down - now;
                bool gone = ride.Who == null || ride.Who is Object o && o == null || ride.Who.FollowTarget == null;
                var pawn = gone ? null : ChapelReach.Part<IMiniGamePawn>(ride.Who);
                bool own = pawn != null && (pawn.SkillUses != ride.Skills || pawn.SkillDashing || pawn.Carried);
                if (gone || own || since < 0f || left < RC.JetHold) { rides.RemoveAt(i); continue; }
                var at = transform.InverseTransformPoint(ChapelReach.Hips(ride.Who));
                float off = (at - ride.From - ride.Speed * since + Vector3.up * (float)(RC.Gravity / 2 * since * since)).magnitude;
                if (off > JetGone) { rides.RemoveAt(i); continue; }
                if (ride.Over ? off < JetOff : now < ride.Turn) continue;
                RC.JetAim(at.x + RC.FontX, at.y, at.z + RC.FontZ, ride.LandX, ride.LandZ, left, out double vx, out double vy, out double vz);
                ride.From = at;
                ride.Speed = new Vector3((float)vx, (float)vy, (float)vz);
                ride.At = now;
                ride.Over = true;
                rides[i] = ride;
                ChapelReach.Launch(ride.Who, transform.TransformDirection(ride.Speed));
            }
        }

        static readonly int Colour = Shader.PropertyToID("_BaseColor"), Centre = Shader.PropertyToID("_Center");
        MaterialPropertyBlock tint;

        // The water and the whirl's marks on it go round with the outer ring; the marks trail the way it runs, tremble before it turns
        // and are gone while it stands.
        void Whirl(double now)
        {
            double whirl = RC.WhirlAt(now, Seed, out double pace);
            float turned = (float)(360 * RC.Wrap(whirl, RC.OuterTurn) / RC.OuterTurn);
            float tremble = RC.WhirlTurns(now, Seed, out _) < RC.WhirlWarn ? .55f + .45f * Mathf.Sin(Time.time * 26f) : 1f;
            tint ??= new MaterialPropertyBlock();
            Marks(onward, turned, (float)pace * tremble);
            Marks(back, turned, -(float)pace * tremble);
            if (face == null || !face.sharedMaterial.HasProperty(Centre)) return;
            var centre = face.sharedMaterial.GetVector(Centre);
            centre.w = turned * Mathf.Deg2Rad;
            tint.Clear();
            tint.SetVector(Centre, centre);
            face.SetPropertyBlock(tint);
        }

        void Marks(Renderer marks, float turned, float shown)
        {
            if (marks == null) return;
            if (marks.enabled != shown > .02f) marks.enabled = shown > .02f;
            if (!marks.enabled) return;
            marks.transform.localRotation = Quaternion.Euler(0f, turned, 0f);
            var colour = marks.sharedMaterial.GetColor(Colour);
            colour.a *= shown;
            tint.Clear();
            tint.SetColor(Colour, colour);
            marks.SetPropertyBlock(tint);
        }

        // The jet's column swells with every life, bubbles up as it is about to blow and stands tall while it does.
        void Update()
        {
            Whirl(ObstacleClock.Now);
            if (jet == null) return;
            float since = Since, rise = Mathf.Clamp01(since / (float)RC.JetWarn);
            float tall = phase == RC.JetBlowing ? JetFull * Mathf.Sin(Mathf.PI * (.18f + .82f * Mathf.Clamp01(since / (float)RC.JetBlow)))
                       : phase == RC.JetRising ? .3f + .5f * rise + .3f * Mathf.Abs(Mathf.Sin(since * 9f)) : .1f + .06f * Mathf.Min(souls, RC.JetSouls);
            tall = Mathf.Max(.1f, tall);
            jet.localScale = new Vector3(jet.localScale.x, tall * .5f, jet.localScale.z);
            jet.localPosition = new Vector3(0f, (float)RC.BasinTop + tall * .5f, 0f);
        }

        // ------------------------------------------------------------------ online

        public int NetBytes => RC.NetBytes;

        public void WriteNet(ref NetBlock block)
        {
            for (int i = 0; i < RC.DishCount; i++)
            {
                var lean = i < dishes.Length && dishes[i] != null ? dishes[i].Lean : Vector2.zero;
                block.U8(RC.TiltCode(lean.x, lean.y));
            }
            block.U8(RC.JetCode0(phase, souls));
            block.U8(RC.SinceCode(Since));
        }

        public void ReadNet(ref NetBlock block)
        {
            for (int i = 0; i < RC.DishCount; i++)
            {
                RC.CodeTilt(block.ReadU8(), out double x, out double z);
                want[i] = new Vector2((float)x, (float)z);
            }
            // Not the host: its lives and its jet's phase, from about when that began there (within NetSlack of this PC's own
            // time it keeps its own, so it does not jitter).
            int code = block.ReadU8(), since = block.ReadU8(), told = RC.JetPhaseOf(code);
            souls = RC.JetSoulsOf(code);
            float at = Time.time - (float)RC.CodeSince(since);
            if (told != phase) Enter(told, told == RC.JetRest ? Time.time : at);
            else if (told != RC.JetRest && since < 255 && Mathf.Abs(phaseAt - at) > NetSlack) phaseAt = at;
        }

        const float NetSlack = .15f;
    }
}
