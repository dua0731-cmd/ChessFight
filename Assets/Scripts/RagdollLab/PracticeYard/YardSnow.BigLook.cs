using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
using L = ChessFight.RagdollLab.PracticeYardLayout;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// What this screen shows and sounds of the big snowballs and the snowmen (R1159 ②, YardSnow.Big.cs): the ball that turns as it
    /// rolls and leaves a track (YardSnowSheet), the hop up onto another one, and the snowman's face - coal, a carrot, twigs for
    /// arms, a scarf in the colour of its maker's collar and a hat after its maker's piece. Its head comes round to whoever is
    /// nearest. Everything is made in code, and every screen works it out by itself from where they are.
    /// </summary>
    public sealed partial class YardSnow
    {
        /// <summary>The way up onto another ball, the dress coming on, an arm's throw and a head's look round (s, s, s, degrees a second).</summary>
        const float HopSeconds = 0.42f, DressSeconds = 0.34f, SwingSeconds = 0.5f, LookTurn = 150f;
        /// <summary>A hat's jump from one head to the next as that comes up under it: how long it takes and how high it goes (s, m);
        /// and how long what is left of a snowman stands there bare before it has a face again (s).</summary>
        const float HatSeconds = 0.68f, HatJump = 0.62f, BareSeconds = 0.6f;
        /// <summary>How near somebody has to be for a snowman to look at (m), and how far round, up and down its head goes
        /// (degrees; no further down than its scarf lets its smile be seen).</summary>
        const float LooksAt = 8f, LooksRound = 75f, LooksUp = 18f, LooksDown = 8f;
        /// <summary>How high a hop goes over the straight way up (m), and so much more with every metre up.</summary>
        const float HopArc = 0.125f, HopArcMore = 0.06f;
        /// <summary>From this radius on a ball is drawn with a finer mesh (m).</summary>
        const float FineFrom = 0.62f;
        /// <summary>How uneven a big ball's skin is (Skin), and which of all such balls it is.</summary>
        const float BigRough = 0.035f;
        const int BigSeed = 5;
        /// <summary>Where and how a hat sits on a head one metre in radius.</summary>
        static readonly Vector3 HatAt = new Vector3(.06f, .74f, -.04f);
        static readonly Quaternion HatTurn = Quaternion.Euler(-6f, 0f, -7f);

        sealed partial class Big
        {
            // The hop: which of its balls went up last and all over it with it (one, or a snowman as it stood), from where, and how
            // that had turned; and how the lowest had rolled when one went up on it.
            public int hops = 1;
            public Vector3 from;
            public Quaternion fromTurn = Quaternion.identity, rolled = Quaternion.identity;
            public float hopAt = -10f;
            public bool landed = true;
            // Drawn: root, squash (pressed flat for a moment), tilt (all but the lowest, leaning), and the dress on it.
            public Transform squash, tilt, dress, head, leftArm, rightArm;
            public readonly Transform[] balls = new Transform[SnowRules.MostStacked];
            public int dressed;              // for how many balls the dress was made
            public float dressAt = -10f, shakeAt = -10f, swingAt = -10f, headTurn, headNod;
            public Vector3 shakeWay = Vector3.back, drawnAt;
            public float went, fast;         // metres since it was last heard; how fast it is seen to go (m/s)
            // The hat: the one it wears and whose that is, and the one in the air between two heads, from where and how large.
            public Transform worn, hat;
            public PieceKind wornPiece;
            public bool wornBlack;
            public Vector3 hatFrom;
            public Quaternion hatTurn = Quaternion.identity;
            public float hatSize, hatDown = -10f, bareUntil = -10f;
            public int floored;              // whom it has bowled over in one go, as this screen saw it, and when the last of them
            public float flooredAt = -10f;
        }

        Mesh bigMesh, fineMesh, speckMesh;
        Material coalLook, carrotLook, twigLook, speckLook, goldLook;
        readonly List<YardSnowSheet> sheets = new List<YardSnowSheet>();
        int menSeen;

        /// <summary>For the check: corners of the drawn snow pressed down by what went over it.</summary>
        public int Tracks { get { int n = 0; foreach (var s in sheets) n += s.Tracks; return n; } }

        void BuildBigLook()
        {
            bigMesh = Own(Lump("Yard big snowball", 1f, BigRough, 1f, BigSeed, 32, 20));
            fineMesh = Own(Lump("Yard huge snowball", 1f, BigRough, 1f, BigSeed, 72, 44));
            speckMesh = Own(Specks());
            coalLook = LastSceneArt.Lit(0x2A2630, .35f);
            carrotLook = LastSceneArt.Lit(0xF0762A, .3f);
            twigLook = LastSceneArt.Lit(0x5E3F28, .12f);
            speckLook = LastSceneArt.Lit(0x6B5A3C, .1f);
            goldLook = LastSceneArt.Lit(0xE9B93C, .6f);
        }

        // Bits of twig and grass a ball picks up as it is rolled: it is by them that one sees it turn.
        static Mesh Specks()
        {
            const int bits = 13;
            var points = new List<Vector3>();
            var tris = new List<int>();
            for (int n = 0; n < bits; n++)
            {
                // Spread evenly over the ball, each lying along it another way.
                float high = 1f - 2f * (n + .5f) / bits, round = n * 2.39996f, flat = Mathf.Sqrt(1f - high * high);
                var d = new Vector3(Mathf.Cos(round) * flat, high, Mathf.Sin(round) * flat);
                Vector3 along = Vector3.Cross(d, Quaternion.Euler(n * 71f, n * 37f, 0f) * Vector3.up).normalized, side = Vector3.Cross(d, along);
                float length = .05f + .05f * Mathf.Repeat(n * .618f, 1f), wide = .012f + .008f * Mathf.Repeat(n * .381f, 1f);
                Vector3 at = d * (Skin(d, BigRough, BigSeed) + .003f);
                int first = points.Count;
                points.Add(at + along * length); points.Add(at + side * wide); points.Add(at - along * length); points.Add(at - side * wide);
                points.Add(at + d * wide); points.Add(at - d * wide);
                for (int k = 0; k < 4; k++)
                {
                    int a = first + k, b = first + (k + 1) % 4;
                    Outward(points, tris, a, b, first + 4, at);
                    Outward(points, tris, a, b, first + 5, at);
                }
            }
            var mesh = new Mesh { name = "Yard snowball's bits" };
            mesh.SetVertices(points);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static void Outward(List<Vector3> points, List<int> tris, int a, int b, int c, Vector3 middle)
        {
            Vector3 face = Vector3.Cross(points[b] - points[a], points[c] - points[a]);
            bool turned = Vector3.Dot(face, points[a] + points[b] + points[c] - middle * 3f) < 0f;
            tris.Add(a);
            tris.Add(turned ? c : b);
            tris.Add(turned ? b : c);
        }

        // ------------------------------------------------------------------ drawing them

        void DrawBigs(float now, float dt)
        {
            foreach (var b in bigs) DrawBig(b, now, dt);
            foreach (var s in sheets) s.Step(now);
            Strikes(now);
        }

        void DrawBig(Big b, float now, float dt)
        {
            if (b.root == null) return;
            if (b.squash == null)
            {
                b.squash = LastSceneArt.Group(b.root, "Drawn", Vector3.zero).transform;
                b.tilt = LastSceneArt.Group(b.squash, "Upper", Vector3.zero).transform;
                b.drawnAt = b.root.position;
            }
            for (int i = 0; i < b.balls.Length; i++)
            {
                if (i < b.count && b.balls[i] == null)
                {
                    b.balls[i] = LastSceneArt.Part(i == 0 ? b.squash : b.tilt, "Ball " + (i + 1), bigMesh, snowLook, Vector3.zero).transform;
                    LastSceneArt.Part(b.balls[i], "Bits", speckMesh, speckLook, Vector3.zero, null, null, false);
                }
                else if (i >= b.count && b.balls[i] != null) { Destroy(b.balls[i].gameObject); b.balls[i] = null; }
                if (i < b.count) Finer(b.balls[i], b.round[i] > FineFrom);
            }
            if (b.count < SnowRules.SnowmanFrom)
            {
                Undress(b);
                b.landed = true;
                b.squash.localPosition = Vector3.zero;
                b.squash.localScale = Vector3.one;
                b.balls[0].localRotation = Quaternion.identity;
                b.balls[0].localScale = Vector3.one * b.round[0];
                Roll(b, dt);
                return;
            }
            float hop = (now - b.hopAt) / HopSeconds;
            if (hop >= 1f && !b.landed) SitDown(b);
            // Pressed flat for a moment as one lands on it, and when it is hit.
            float since = now - b.hopAt - HopSeconds, shaken = now - b.shakeAt;
            float flat = (since >= 0f && since < 1f ? .15f * Mathf.Exp(-7f * since) * Mathf.Cos(23f * since) : 0f);
            b.squash.localScale = new Vector3(1f + flat * .5f, 1f - flat, 1f + flat * .5f);
            b.squash.localPosition = Vector3.down * (b.round[0] * flat);
            b.balls[0].rotation = b.rolled;
            b.balls[0].localScale = Vector3.one * b.round[0];
            // It leans a little more with every hit its head has taken, and rocks as one lands on it.
            float lean = b.hits * 2.6f + (shaken < 1.2f ? 9f * Mathf.Exp(-4.5f * shaken) * Mathf.Cos(19f * shaken) : 0f);
            Vector3 way = Quaternion.Inverse(b.root.rotation) * b.shakeWay;
            b.tilt.localRotation = Quaternion.AngleAxis(lean, Vector3.Cross(Vector3.up, way.sqrMagnitude > .01f ? way.normalized : Vector3.back));
            for (int i = 1; i < b.count; i++)
            {
                bool hops = HopPlace(b, i, now, out Vector3 at, out Quaternion turn);
                b.balls[i].localScale = Vector3.one * b.round[i];
                b.balls[i].localPosition = at;
                if (hops) b.balls[i].localRotation = turn;
            }
            if (b.dress != null && b.dressed != b.count) Undress(b);
            if (hop >= 1f && b.dress == null && now >= b.bareUntil)
            {
                Dress(b, now);
                if (b.bareUntil > 0f) ShowFaceAgain(b);
                b.bareUntil = -10f;
            }
            if (b.dress != null) Lives(b, now, dt);
            if (b.hat != null) HatOver(b, now);
        }

        // Where one of its balls is, in the frame of all but the lowest: where it belongs (false), or still on its way up there (and
        // how it is turned meanwhile) - over the edge in a bow, turning over once, or, a snowman hopping up on a larger ball, as it
        // stood.
        bool HopPlace(Big b, int ball, float now, out Vector3 at, out Quaternion turn)
        {
            at = Vector3.up * Up(b, ball);
            turn = Quaternion.identity;
            float s = Mathf.Max(0f, (now - b.hopAt) / HopSeconds);
            int first = Mathf.Clamp(b.hops, 1, b.count - 1);
            if (ball < first || s >= 1f || b.tilt == null) return false;
            float eased = s * s * (3f - 2f * s);
            Vector3 from = b.tilt.InverseTransformPoint(b.from) + Vector3.up * (Up(b, ball) - Up(b, first)), way = Flat(at - from);
            turn = Quaternion.Inverse(b.root.rotation) * b.fromTurn;
            turn = first < b.count - 1 ? Quaternion.Slerp(turn, Quaternion.identity, eased)
                 : Quaternion.AngleAxis(360f * eased, way.sqrMagnitude > 1e-4f ? Vector3.Cross(Vector3.up, way).normalized : Vector3.right) * turn;
            float high = Mathf.Lerp(from.y, at.y, 1f - (1f - s) * (1f - s)) + (HopArc + HopArcMore * Mathf.Max(0f, at.y - from.y)) * 4f * s * (1f - s);
            at = Vector3.Lerp(from, at, eased);
            at.y = high;
            return true;
        }

        // Drawn with the mesh that goes with its size.
        void Finer(Transform ball, bool fine)
        {
            var mesh = fine ? fineMesh : bigMesh;
            var shape = ball.GetComponent<MeshFilter>();
            if (shape.sharedMesh != mesh) shape.sharedMesh = mesh;
        }

        /// <summary>For the check: the snowmen that have their face and their hat on now, and how many hats have jumped from one
        /// head to the next.</summary>
        public int SnowmenDressed { get { int n = 0; foreach (var b in bigs) if (b.worn != null && b.worn.gameObject.activeSelf) n++; return n; } }
        public int HatsOver { get; private set; }

        // From the head it sat on up into the air, over once, and down on the one that has come up under it.
        void HatOver(Big b, float now)
        {
            float s = Mathf.Clamp01((now - b.hopAt) / HatSeconds);
            int top = b.count - 1;
            Quaternion look = b.head != null ? b.head.localRotation : Quaternion.identity;
            float high = HatJump * Mathf.Max(1f, Mathf.Max(b.hatSize, b.round[top]) * 2f);
            Vector3 at = Vector3.Lerp(b.hatFrom, Vector3.up * Up(b, top) + look * HatAt * b.round[top], s) + Vector3.up * (high * 4f * s * (1f - s));
            b.hat.localPosition = at;
            b.hat.localRotation = Quaternion.AngleAxis(-360f * Smoothed(s), Vector3.right) * Quaternion.Slerp(b.hatTurn, look * HatTurn, s);
            b.hat.localScale = Vector3.one * Mathf.Lerp(b.hatSize, b.round[top], s);
            if (s < 1f || b.worn == null) return;
            Destroy(b.hat.gameObject);
            b.hat = null;
            HatsOver++;
            b.worn.gameObject.SetActive(true);
            b.hatDown = now;
            Sound(pat, b.worn.position, .5f, 1.25f);
            Powder(b.worn.position, Vector3.up * .3f, 5, .7f, .22f);
        }

        // It looks round, and its arm comes over.
        void Lives(Big b, float now, float dt)
        {
            float size = Pop((now - b.dressAt) / DressSeconds);
            int top = b.count - 1;
            b.head.localScale = Vector3.one * (b.round[top] * size);
            RagdollPawn near = null;
            float nearest = LooksAt;
            Vector3 eyes = b.head.position;
            foreach (var t in throwers)
            {
                if (t.pawn == null || t.pawn.Hips == null || !t.pawn.isActiveAndEnabled || t.play.Rolled) continue;   // (not at one it wears)
                float far = Vector3.Distance(t.pawn.Hips.position, eyes);
                if (far >= nearest) continue;
                nearest = far;
                near = t.pawn;
            }
            float turn = 0f, nod = 0f;
            if (near != null)
            {
                Vector3 to = Quaternion.Inverse(b.root.rotation) * (near.Hips.position + Vector3.up * .45f - eyes);
                turn = Mathf.Clamp(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -LooksRound, LooksRound);
                nod = Mathf.Clamp(-Mathf.Atan2(to.y, Mathf.Max(.3f, Flat(to).magnitude)) * Mathf.Rad2Deg, -LooksUp, LooksDown);
            }
            b.headTurn = Mathf.MoveTowards(b.headTurn, Mathf.Lerp(b.headTurn, turn, 1f - Mathf.Exp(-8f * dt)), LookTurn * dt);
            b.headNod = Mathf.Lerp(b.headNod, nod, 1f - Mathf.Exp(-5f * dt));
            b.head.localRotation = b.balls[top].localRotation = Quaternion.Euler(b.headNod, b.headTurn, 0f);
            // Back, over, and home again.
            float swing = (now - b.swingAt) / SwingSeconds, arm = 0f;
            if (swing >= 0f && swing < 1f) arm = swing < .14f ? Mathf.Lerp(-55f, 85f, swing / .14f) : Mathf.Lerp(85f, 0f, Smoothed((swing - .14f) / .86f));
            float wave = 3f * Mathf.Sin(now * 1.7f + b.id);
            float grown = b.round[top - 1] * size;
            b.rightArm.localRotation = Quaternion.AngleAxis(arm, Vector3.right) * ArmRest(1f, wave);
            b.leftArm.localRotation = ArmRest(-1f, -wave);
            b.rightArm.localScale = b.leftArm.localScale = Vector3.one * grown;
            // Its hat gives a little as it comes down on it.
            float down = now - b.hatDown, give = down >= 0f && down < .8f ? .3f * Mathf.Exp(-7f * down) * Mathf.Cos(26f * down) : 0f;
            b.worn.localScale = new Vector3(1f + give * .4f, 1f - give, 1f + give * .4f);
        }

        static float Smoothed(float t) => t <= 0f ? 0f : t >= 1f ? 1f : t * t * (3f - 2f * t);

        // Out and up from the body's side (+1 right, -1 left): the twig runs along its own up.
        static Quaternion ArmRest(float side, float wave) => Quaternion.FromToRotation(Vector3.up, new Vector3(side, .62f + wave * .01f, .18f).normalized);

        // A loose one turns over the snow: a crunch every step of the way, powder before it, and a track.
        void Roll(Big b, float dt)
        {
            Vector3 at = b.root.position, moved = Flat(at - b.drawnAt);
            float far = moved.magnitude, r = b.round[0];
            b.drawnAt = at;
            if (dt > 0f && far < 1.5f) b.fast = Mathf.Lerp(b.fast, far / dt, .5f);
            if (far < 1e-4f || far > 1.5f || dt <= 0f) return;
            Vector3 foot = at - Vector3.up * r;
            bool snow = YardSnowField.Enough(foot);
            if (snow) foreach (var s in sheets) s.Press(at, r);
            // Over the footprints as wide as it lies on the snow.
            if (snow && b.count == 1) prints.Smudge(foot, .1f + .4f * Mathf.Sqrt(r), Time.time);
            // Over the big keyboard it plays it, key by key.
            int key = foot.y < .3f ? YardPiano.KeyAt(foot) : -1;
            if (key != b.key && key >= 0 && course.Piano != null) course.Piano.Struck(foot, Mathf.Clamp(.45f + far / dt * .06f, .45f, .95f));
            b.key = key;
            b.went += far;
            if (b.went < .3f) return;
            b.went = 0f;
            float fast = far / dt;
            if (!snow && Mathf.Abs(foot.y) > .3f && fast < 1f) return;
            // The larger it is the deeper and the louder it goes over the snow; a huge one is felt in the ground.
            float large = Mathf.InverseLerp(.5f, 1.6f, r);
            Sound(crunch, at, Mathf.Clamp(.16f + fast * .07f, .16f, .55f) * (snow ? 1f : .6f) * (1f + .6f * large), Mathf.Max(.36f, .96f * Mathf.Sqrt(SnowRules.HeapRadius / r)) * Random.Range(.95f, 1.05f));
            if (large > 0f) Sound(thud, foot, .12f + .3f * large, Mathf.Lerp(.5f, .3f, large));
            if (!snow) return;
            Vector3 ahead = moved / far, across = Vector3.Cross(Vector3.up, ahead);
            // Powder before it and to both sides, where its skin comes down on the snow.
            for (int i = 0, n = 2 + (int)(large * 3f); i < n; i++)
            {
                Vector3 side = across * (i % 2 == 0 ? 1f : -1f);
                Powder(foot + ahead * (r * Random.Range(.25f, .6f)) + side * (r * Random.Range(.2f, .55f)) + Vector3.up * (r * .08f), ahead * (fast * .25f) + side * (.3f + .5f * large) + Vector3.up * (.6f + .5f * large), fast > 3f ? 3 : 1, .4f, .2f + r * .25f);
            }
            // And its skin lifts some of it behind.
            if (fast > .8f) Clods(foot - ahead * (r * .45f) + Vector3.up * (r * .12f), Vector3.up * (1.1f + .35f * Mathf.Min(fast, 5f)) - ahead * (fast * .1f), 1 + (int)(3f * large + Mathf.Min(fast, 4f) * .5f), .5f + .4f * large, .017f + .02f * large);
        }

        // Whom a ball bowls over, as this screen sees it: somebody goes down beside one that is rolling. Several of them in one go
        // are worth a word and a chime.
        void Strikes(float now)
        {
            foreach (var b in bigs) if (b.floored > 0 && (b.held || now - b.flooredAt > 2.5f)) b.floored = 0;
            foreach (var t in throwers)
            {
                bool lies = t.pawn != null && t.pawn.Hips != null && t.pawn.isActiveAndEnabled && t.pawn.State == PawnState.Ragdoll && !t.pawn.Diving;
                if (lies == t.lay || t.play.Rolled) continue;   // (nor whoever goes round with one)
                t.lay = lies;
                if (!lies) continue;
                foreach (var b in bigs)
                {
                    if (b.count > 1 || b.held || b.fast < 2.5f || Vector3.Distance(b.at, t.pawn.Hips.position) > b.round[0] + 1f) continue;
                    b.flooredAt = now;
                    MostFloored = Mathf.Max(MostFloored, ++b.floored);
                    if (b.floored > 1) ShowStrike(b);
                    break;
                }
            }
        }

        /// <summary>For the check: the most that one ball has bowled over in one go, as this screen saw it.</summary>
        public int MostFloored { get; private set; }

        void ShowStrike(Big b)
        {
            Sound(chime, b.at, .7f, b.floored > 2 ? 1.2f : 1.06f);
            var mine = course.Pawn;
            if (mine == null || mine.Hips == null || Vector3.Distance(mine.Hips.position, b.at) > 14f) return;
            PracticeYardHud.Current?.Notice(b.floored > 2 ? Loc.F("스트라이크! 한 번에 {0}명!", b.floored) : Loc.F("한 번에 {0}명!", b.floored), 2.5f);
        }

        // ------------------------------------------------------------------ what happens to them

        void ShowBorn(Big b)
        {
            Sound(pat, b.at, .8f, .8f);
            Powder(b.at, Vector3.up * .4f, 9, .8f, .3f);
            Crumbs(b.at, Vector3.zero, 8, 1f, .6f);
        }

        // `first`: the lowest of its balls that came up on it now.
        void ShowHop(Big low, int first, Vector3 from, Quaternion turn)
        {
            low.hops = first;
            low.from = from;
            low.fromTurn = turn;
            low.hopAt = Time.time;
            low.landed = false;
            low.shakeAt = -10f;
            low.bareUntil = -10f;
            HatGoes(low, low);
            float size = low.round[Mathf.Clamp(first, 0, low.count - 1)];
            Sound(whoosh, from, .5f, .7f);
            Powder(from, Vector3.up * .8f, 8 + (int)(size * 6f), .8f + size * .6f, .2f + size * .3f);
        }

        void HatGoes(Big wearer, Big low) => HatGoes(wearer, low, low.piece, low.black);

        // What a snowman wears as one more comes up on it, or it goes up on another itself (`low`, from now on that piece's of that
        // side): its hat jumps, and comes down on the new head (somebody else's ball: that one brings a hat of theirs). The rest
        // comes off: it is dressed again in a moment.
        void HatGoes(Big wearer, Big low, PieceKind piece, bool black)
        {
            if (wearer.dress == null || low.squash == null) return;
            Transform hat = wearer.hat == null && low.hat == null && wearer.wornPiece == piece && wearer.wornBlack == black ? wearer.worn : null;
            if (hat != null)
            {
                hat.SetParent(low.tilt, true);
                low.hatFrom = hat.localPosition;
                low.hatTurn = hat.localRotation;
                low.hatSize = hat.localScale.x;
            }
            Shed(wearer, Vector3.up * 1.2f, .25f);
            low.hat = hat;
        }

        // The one on its way up is on it.
        void SitDown(Big b)
        {
            b.landed = true;
            int top = b.count - 1;
            int first = Mathf.Clamp(b.hops, 1, top);
            float size = b.round[first], heavy = Mathf.InverseLerp(.4f, 1.6f, size);
            Vector3 neck = Middle(b, first) - Vector3.up * (size * .8f);
            Sound(pat, neck, 1f, Mathf.Lerp(.7f, .45f, heavy));
            Sound(thud, neck, Mathf.Lerp(.4f, 1f, heavy), Mathf.Lerp(.8f, .42f, heavy));
            // All round where the two meet, as wide as that is.
            float edge = Mathf.Min(size, b.round[first - 1]) * .6f;
            for (int i = 0; i < 6; i++)
            {
                Vector3 side = Quaternion.Euler(0f, 60f * i, 0f) * Vector3.forward;
                Powder(neck + side * edge, side * (.6f + size) + Vector3.up * .3f, 2, .8f, .24f + size * .16f);
            }
            Crumbs(neck, Vector3.up * .5f, 10 + (int)(14f * heavy), 1.6f + size, .8f + size * .4f);
            if (heavy > 0f) Quake(b.at, size);
            Sound(chime, neck, .55f, b.count == SnowRules.MostStacked ? 1.12f : 1f);
            var mine = course.Pawn;
            if (mine == null || mine.Hips == null || menSeen >= 2 || Vector3.Distance(mine.Hips.position, b.at) > 3f + b.round[0]) return;
            menSeen++;
            bool great = false;   // (one sticks in those: YardSnow.Bury.cs)
            for (int i = 0; i < b.count; i++) great |= b.round[i] >= SnowRules.SwallowFrom;
            PracticeYardHud.Current?.Notice(menSeen == 1 ? Loc.T("눈사람 완성! 눈덩이로 맞히면 눈을 되던집니다.")
                                          : great ? Loc.T("이만큼 큰 눈사람은 다이빙하면 머리부터 박힙니다. 큰 눈덩이를 굴려서 부딪쳐 보세요.")
                                          : Loc.T("눈사람은 다이빙하거나 큰 눈덩이를 굴려서 부술 수 있습니다."), 4.5f);
        }

        void ShowShake(Big b, Vector3 way)
        {
            b.shakeAt = Time.time;
            way = Flat(way);
            b.shakeWay = way.sqrMagnitude > .01f ? way.normalized : b.root.rotation * Vector3.back;
        }

        // Its head was there a moment ago: now that is a ball of its own, and what it wore lies about.
        void ShowHeadOff(Big b, Vector3 at, float size, Vector3 way)
        {
            HeadsOff++;
            // What it wore goes the head's way, clear of what is left of it.
            Vector3 aside = Flat(way);
            if (aside.sqrMagnitude < .01f) aside = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            Shed(b, aside.normalized * 1.5f + Vector3.up * 2.3f);
            b.bareUntil = Time.time + BareSeconds;
            Powder(at - Vector3.up * (size * .8f), Vector3.up * .8f, 16, 1.6f, .35f);
            Crumbs(at - Vector3.up * (size * .8f), Vector3.up * .6f, 16, 1.8f, 1f);
            Sound(thud, at, .9f, .8f);
            Sound(crumble, at, .6f, 1f);
            if (b.count >= SnowRules.SnowmanFrom) ShowShake(b, way);
        }

        // What was its body has a face now.
        void ShowFaceAgain(Big b)
        {
            int top = b.count - 1;
            Vector3 neck = Middle(b, top) - Vector3.up * (b.round[top] * .7f);
            Sound(pat, neck, .7f, 1.3f);
            Powder(neck, Vector3.up * .3f, 8, 1f, .28f);
        }

        void ShowBurst(Big b, Vector3 way)
        {
            BigsBurst++;
            way = Vector3.ClampMagnitude(way, 7f);
            Vector3 push = way * .3f + Vector3.up * 1.2f;
            for (int i = 0; i < b.count; i++)
            {
                float r = b.round[i];
                Vector3 middle = Middle(b, i);
                int puffs = Mathf.Min(16, 5 + (int)(Mathf.Max(0f, r - .5f) * 9f));
                for (int k = 0; k < puffs; k++) Powder(middle + Random.insideUnitSphere * (r * .8f), push * .6f, 5, 1.2f + r * 2.5f, .3f + r * .7f);
                Crumbs(middle, push, 18 + puffs, 2.4f + r, 1.8f + r);
                Lumps(middle, r, push, Mathf.Min(14, 4 + b.count + (int)(r * 4f)));
            }
            Shed(b, push + Vector3.up * 1.4f);
            float heavy = Mathf.InverseLerp(.5f, 1.8f, b.round[0]);
            Sound(thud, b.at, 1f, Mathf.Lerp(.6f, .38f, heavy));
            Sound(crumble, b.at, 1f, Mathf.Lerp(.7f, .5f, heavy));
            Quake(b.at, Mathf.Max(.5f, b.round[0]));
        }

        // Something so large (its radius, m) comes down, or goes to pieces, near this PC's player: the view shakes a little.
        void Quake(Vector3 at, float size)
        {
            var mine = course.Pawn;
            if (mine != null && mine.Hips != null && Vector3.Distance(mine.Hips.position, at) < 3f + size * 2f)
                PawnRushCourseSkills.Current?.ShakeView(Mathf.Min(.24f, .06f + size * .08f), .25f + Mathf.Min(.2f, size * .1f));
        }

        // Pieces of a big ball of this radius, flying apart and lying about for a while.
        void Lumps(Vector3 middle, float r, Vector3 push, int count)
        {
            for (int k = 0; k < count; k++)
            {
                Vector3 off = Random.onUnitSphere;
                off.y = Mathf.Abs(off.y);
                var lump = LastSceneArt.Part(transform, "Lump of snow", ballMesh, ballLook, middle + off * (r * .6f)).transform;
                float size = r * Random.Range(.22f, .42f);
                lump.localScale = Vector3.one * (size / L.SnowballRadius);
                lump.rotation = Random.rotation;
                Fall(lump, push + off * Random.Range(1.2f, 2.8f), 300f, Random.Range(2.2f, 4f), size * .55f);
            }
        }

        // One of them throws (who has no number in the packets): the one that stands where the ball begins.
        void ShowManThrow(Vector3 from)
        {
            Big best = null;
            float nearest = 0.9f;
            foreach (var b in bigs)
            {
                if (b.count < SnowRules.SnowmanFrom) continue;
                float far = Mathf.Abs(Vector3.Distance(Middle(b, b.count - 1), from) - b.round[b.count - 1]);
                if (far >= nearest) continue;
                nearest = far;
                best = b;
            }
            if (best == null) return;
            SnowmenThrew++;
            best.swingAt = Time.time;
        }

        // Its hat, its nose and its arms come off and lie about for a while (or for this share of it), the hat on its brim.
        void Shed(Big b, Vector3 speed, float share = 1f)
        {
            void Loose(Transform t, Rest rest, float high)
            {
                t.SetParent(transform, true);
                Fall(t, speed + Random.insideUnitSphere * .9f, 260f, Random.Range(5f, 6.5f) * share, high, rest);
            }
            if (b.hat != null) Loose(b.hat, Rest.Upright, .01f);   // (it was in the air)
            b.hat = null;
            if (b.dress == null) return;
            void Off(string part, Rest rest, float high)
            {
                foreach (var t in b.dress.GetComponentsInChildren<Transform>()) if (t.name == part) Loose(t, rest, high);
            }
            float head = b.round[b.count - 1];
            Off("Hat", Rest.Upright, .01f);
            Off("Nose", Rest.Along, head * .1f);
            Off("Twig", Rest.Along, .02f);
            Undress(b);
        }

        static void Undress(Big b)
        {
            if (b.dress != null) Destroy(b.dress.gameObject);
            if (b.hat != null) Destroy(b.hat.gameObject);
            b.dress = b.head = b.leftArm = b.rightArm = b.worn = b.hat = null;
            b.dressed = 0;
        }

        // ------------------------------------------------------------------ the face and the clothes

        // The parts of one look in something that is made of many, as one mesh.
        sealed class Piece
        {
            public Material look;
            public bool shadow;
            public Mesh mesh;
            public readonly List<Vector3> points = new List<Vector3>(), normals = new List<Vector3>();
            public readonly List<int> tris = new List<int>();
        }

        readonly Dictionary<string, List<Piece>> kits = new Dictionary<string, List<Piece>>();

        // A hat, a face, a twig: a dozen parts that never move against each other are drawn as one mesh for every look, put
        // together once (`key` says of what), for there may be nine snowmen about.
        void Made(Transform on, string key, Action<Transform> build)
        {
            if (!kits.TryGetValue(key, out var kit))
            {
                kit = kits[key] = new List<Piece>();
                var bench = new GameObject("Parts").transform;
                build(bench);
                foreach (var part in bench.GetComponentsInChildren<MeshRenderer>())
                {
                    bool shadow = part.shadowCastingMode != ShadowCastingMode.Off;
                    var piece = kit.Find(p => p.look == part.sharedMaterial && p.shadow == shadow);
                    if (piece == null) kit.Add(piece = new Piece { look = part.sharedMaterial, shadow = shadow });
                    var mesh = part.GetComponent<MeshFilter>().sharedMesh;
                    Matrix4x4 to = part.transform.localToWorldMatrix, faces = to.inverse.transpose;
                    int first = piece.points.Count;
                    foreach (var p in mesh.vertices) piece.points.Add(to.MultiplyPoint3x4(p));
                    foreach (var n in mesh.normals) piece.normals.Add(faces.MultiplyVector(n).normalized);
                    foreach (int i in mesh.triangles) piece.tris.Add(first + i);
                }
                Destroy(bench.gameObject);
                bench.gameObject.SetActive(false);
                foreach (var piece in kit)
                {
                    piece.mesh = Own(new Mesh { name = "Yard " + key });
                    piece.mesh.SetVertices(piece.points);
                    piece.mesh.SetNormals(piece.normals);
                    piece.mesh.SetTriangles(piece.tris, 0);
                    piece.mesh.RecalculateBounds();
                }
            }
            foreach (var piece in kit) LastSceneArt.Part(on, "Part", piece.mesh, piece.look, Vector3.zero, null, null, piece.shadow);
        }

        static Vector3 On(float round, float up) => Quaternion.Euler(-up, round, 0f) * Vector3.forward;

        void Dress(Big b, float now)
        {
            b.dressed = b.count;
            b.dressAt = now;
            b.headTurn = b.headNod = 0f;
            int top = b.count - 1;
            FaceOn(b, top, b.balls[top].rotation, b.tilt.rotation);
            float head = b.round[top], body = b.round[top - 1];
            Vector3 headAt = Vector3.up * Up(b, top), bodyAt = Vector3.up * Up(b, top - 1);
            b.dress = LastSceneArt.Group(b.tilt, "Dress", Vector3.zero).transform;
            b.head = LastSceneArt.Group(b.dress, "Head", headAt).transform;
            b.head.localScale = Vector3.one * .01f;
            Face(b.head, "snowman's face", Quaternion.identity);
            b.worn = Hat(b.head, b.piece, b.black);
            b.worn.gameObject.SetActive(b.hat == null);   // (it is on its way down)
            b.wornPiece = b.piece;
            b.wornBlack = b.black;
            // (The bits a ball has picked up would be moles on its face.)
            for (int i = 0; i < b.count; i++) b.balls[i].Find("Bits").gameObject.SetActive(i != top);
            // Three pieces of coal down its front, on the skin of a ball that lies there as it was rolled.
            Quaternion rolled = Quaternion.Inverse(b.balls[top - 1].rotation) * b.tilt.rotation;
            foreach (float up in new[] { 22f, -2f, -26f })
                LastSceneArt.Part(b.dress, "Button", LastSceneArt.Sphere(.5f, 12, 8), coalLook, bodyAt + On(0f, up) * (body * (Skin(rolled * On(0f, up), BigRough, BigSeed) + .005f)), Quaternion.LookRotation(On(0f, up)),
                                  new Vector3(.16f, .16f, .1f) * body, false);
            b.leftArm = Twig(b.dress, bodyAt + new Vector3(-.78f, .42f, .06f) * body);
            b.rightArm = Twig(b.dress, bodyAt + new Vector3(.78f, .42f, .06f) * body);
            // The scarf lies where the two balls meet.
            float apart = SnowRules.Rise(body, head), neck = (apart * apart + body * body - head * head) / (2f * apart);
            float round = Mathf.Sqrt(Mathf.Max(.0025f, body * body - neck * neck)) * 1.1f;
            var wool = LastSceneArt.Lit(b.black ? 0xE9B93C : 0x4F6FD0, .08f);
            var scarf = LastSceneArt.Group(b.dress, "Scarf", bodyAt + Vector3.up * neck).transform;
            scarf.localScale = Vector3.one * round;
            LastSceneArt.Part(scarf, "Round", Torus("yard scarf", .3f, .26f), wool, Vector3.zero);
            // Its two ends hang down over the ball below, one longer than the other.
            float edge = Mathf.Asin(Mathf.Clamp(neck / body, -1f, 1f)) * Mathf.Rad2Deg;
            for (int i = 0; i < 2; i++)
            {
                float length = i == 0 ? .78f : .56f, side = i == 0 ? 24f : 40f, up = edge - length * .5f * Mathf.Rad2Deg + 7f;
                LastSceneArt.Part(b.dress, "End", LastSceneArt.RoundedBox(new Vector3(.25f, .84f, .11f), .05f, 4), wool, bodyAt + On(side, up) * (body * 1.02f),
                                  Quaternion.LookRotation(On(side, up), On(side, up + 90f)) * Quaternion.Euler(0f, 0f, i == 0 ? 3f : -9f), new Vector3(1f, length / .84f, 1f) * body);
            }
        }

        // On a ball one metre in radius that looks along +z: eyes and a smile of coal, and a carrot. `ball`: how that ball lies in
        // the face's own frame, for its skin is uneven and the coal lies on it (`key`: a name for each such face).
        void Face(Transform head, string key, Quaternion ball)
        {
            Made(head, key, on =>
            {
                var round = LastSceneArt.Sphere(.5f, 12, 8);
                Quaternion within = Quaternion.Inverse(ball);
                void Coal(string title, float side, float up, Vector3 size)
                {
                    Vector3 at = On(side, up);
                    LastSceneArt.Part(on, title, round, coalLook, at * (Skin(within * at, BigRough, BigSeed) + .005f), Quaternion.LookRotation(at), size, false);
                }
                foreach (float side in new[] { -21f, 21f }) Coal("Eye", side, 17f, new Vector3(.21f, .27f, .12f));
                for (int i = -3; i <= 3; i++) Coal("Mouth", i * 9.5f, -25f + i * i * 1.7f, new Vector3(.12f, .12f, .09f));
            });
            LastSceneArt.Part(head, "Nose", LastSceneArt.Cone(.12f, .62f, 12), carrotLook, On(0f, 1f) * 1.2f, Quaternion.FromToRotation(Vector3.up, On(0f, -2f)));
        }

        // A twig with a fork, a metre long along its own up from where it is stuck in.
        Transform Twig(Transform on, Vector3 at)
        {
            var arm = LastSceneArt.Group(on, "Arm", at).transform;
            Made(LastSceneArt.Group(arm, "Twig", Vector3.zero).transform, "snowman's twig", twig =>
            {
                LastSceneArt.Part(twig, "Stick", LastSceneArt.Cylinder(.06f, .035f, 1.05f, 7), twigLook, Vector3.up * .5f);
                LastSceneArt.Part(twig, "Stick", LastSceneArt.Cylinder(.035f, .018f, .4f, 6), twigLook, new Vector3(.11f, .92f, .02f), Quaternion.Euler(0f, 0f, -42f));
                LastSceneArt.Part(twig, "Stick", LastSceneArt.Cylinder(.035f, .018f, .34f, 6), twigLook, new Vector3(-.1f, .84f, -.02f), Quaternion.Euler(8f, 0f, 46f));
            });
            return arm;
        }

        // A ring lying level, one metre round its middle line: `wide` half its thickness outwards, `high` upwards.
        static Mesh Torus(string key, float wide, float high)
        {
            const int n = 14;
            var profile = new Vector2[n + 1];
            for (int i = 0; i <= n; i++)
            {
                float a = 2f * Mathf.PI * i / n - Mathf.PI * .5f;   // up its outer side, down its inner one
                profile[i] = new Vector2(1f + Mathf.Cos(a) * wide, Mathf.Sin(a) * high);
            }
            return LastSceneArt.Lathe(key, profile, 28);
        }

        // A hat after its maker's piece, on a head one metre in radius: a bobble cap for a pawn, a tower, a horse's ears and mane,
        // a mitre, and the two crowns.
        Transform Hat(Transform head, PieceKind piece, bool black)
        {
            var hat = LastSceneArt.Group(head, "Hat", HatAt, HatTurn).transform;
            Made(hat, "hat of a " + (black ? "black " : "white ") + piece, on => HatParts(on, piece, black));
            return hat;
        }

        void HatParts(Transform hat, PieceKind piece, bool black)
        {
            var main = LastSceneArt.Lit(black ? 0x3A3541 : 0x4F6FD0, .2f);
            var trim = LastSceneArt.Lit(black ? 0xE9B93C : 0xF7EBD2, .25f);
            var round = LastSceneArt.Sphere(.5f, 16, 10);
            GameObject Put(Mesh mesh, Material look, Vector3 at, Quaternion? turn = null, Vector3? size = null) => LastSceneArt.Part(hat, "Part", mesh, look, at, turn, size);
            // What is seen of it from below as it tumbles through the air: a hollow this wide and deep, and dark.
            void Inside(float wide, float deep, float high) =>
                Put(LastSceneArt.Lathe("yard hat's inside " + wide + "_" + deep, new[] { new Vector2(0f, deep), new Vector2(wide * .72f, deep * .8f), new Vector2(wide, 0f) }, 20),
                    LastSceneArt.Lit(black ? 0x1D1A21 : 0x2B3F85, .05f), Vector3.up * high);
            switch (piece)
            {
                case PieceKind.Rook:
                    Inside(.6f, 0f, -.03f);
                    Put(LastSceneArt.Cylinder(.7f, .6f, .56f, 20), main, Vector3.up * .26f);
                    Put(LastSceneArt.Cylinder(.74f, .76f, .2f, 20), trim, Vector3.up * .6f);
                    for (int i = 0; i < 6; i++)
                        Put(LastSceneArt.RoundedBox(new Vector3(.3f, .28f, .22f), .04f, 2), trim, Quaternion.Euler(0f, i * 60f, 0f) * new Vector3(0f, .8f, .63f), Quaternion.Euler(0f, i * 60f, 0f));
                    break;
                case PieceKind.Knight:
                    Inside(.74f, .16f, -.05f);
                    Put(LastSceneArt.Lathe("yard hood", new[] { new Vector2(.75f, -.06f), new Vector2(.75f, .16f), new Vector2(.68f, .36f), new Vector2(.5f, .54f), new Vector2(.26f, .63f), new Vector2(0f, .65f) }, 24), main, Vector3.zero);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        Quaternion turn = Quaternion.Euler(6f, 0f, side * -17f);
                        Put(LastSceneArt.Cone(.2f, .66f, 14), main, new Vector3(side * .4f, .74f, .1f), turn, new Vector3(1f, 1f, .62f));
                        Put(LastSceneArt.Cone(.115f, .42f, 12), trim, new Vector3(side * .385f, .69f, .1f) + turn * new Vector3(0f, 0f, .085f), turn, new Vector3(1f, 1f, .5f));
                    }
                    for (int i = 0; i < 12; i++)   // the mane, from the forelock over the crown and down behind
                    {
                        float back = -46f + i * 14f, thick = i == 0 || i == 11 ? .8f : 1f;
                        Vector3 up = Quaternion.Euler(-back, 0f, 0f) * Vector3.up;
                        Put(LastSceneArt.RoundedBox(new Vector3(.19f, .26f, .28f), .09f, 4), trim, new Vector3(0f, up.y * .6f, up.z * .72f), Quaternion.Euler(-back + (i % 2 == 0 ? 9f : -5f), 0f, 0f), Vector3.one * thick);
                    }
                    break;
                case PieceKind.Bishop:
                {
                    // An egg of a mitre with the chess piece's slit across its front, a band and a ball on top.
                    float Wide(float up) => .68f * Mathf.Pow(Mathf.Max(0f, 1f - Mathf.Pow(Mathf.Clamp01((up - .16f) / .96f), 1.9f)), .62f);
                    var egg = new Vector2[13];
                    for (int i = 0; i < egg.Length; i++)
                    {
                        float up = i == 0 ? 0f : Mathf.Lerp(.12f, 1.12f, (i - 1) / (egg.Length - 2f));
                        egg[i] = new Vector2(i == 0 ? .64f : Wide(up), up);
                    }
                    Inside(.63f, .16f, .01f);
                    Put(LastSceneArt.Lathe("yard mitre", egg, 24), main, Vector3.zero);
                    Put(Torus("yard band", .1f, .12f), trim, Vector3.up * .06f, null, new Vector3(.67f, 1f, .67f));
                    for (int i = 0; i < 6; i++)
                    {
                        float up = .93f - i * .085f, side = -12f + i * 12f, steep = Mathf.Atan2(Wide(up - .03f) - Wide(up + .03f), .06f) * Mathf.Rad2Deg;
                        Quaternion turn = Quaternion.Euler(0f, side, 0f);
                        Put(LastSceneArt.RoundedBox(new Vector3(.1f, .19f, .07f), .03f, 3), trim, turn * new Vector3(0f, up, Wide(up)), turn * Quaternion.Euler(-steep, 0f, 0f) * Quaternion.Euler(0f, 0f, 48f));
                    }
                    Put(round, trim, Vector3.up * 1.19f, null, Vector3.one * .26f);
                    break;
                }
                case PieceKind.Queen:
                    Inside(.52f, 0f, -.02f);
                    Put(LastSceneArt.Cylinder(.6f, .74f, .34f, 24), goldLook, Vector3.up * .16f);
                    Put(round, main, Vector3.up * .3f, null, new Vector3(1.24f, .62f, 1.24f));
                    for (int i = 0; i < 8; i++)
                    {
                        Quaternion turn = Quaternion.Euler(0f, i * 45f, 0f);
                        Put(LastSceneArt.Cone(.14f, .4f, 8), goldLook, turn * new Vector3(0f, .5f, .7f), turn * Quaternion.Euler(12f, 0f, 0f));
                        Put(round, trim, turn * new Vector3(0f, .74f, .75f), null, Vector3.one * .15f);
                    }
                    Put(round, goldLook, Vector3.up * .68f, null, Vector3.one * .24f);
                    break;
                case PieceKind.King:
                    Inside(.54f, 0f, -.02f);
                    Put(LastSceneArt.Cylinder(.62f, .72f, .36f, 24), goldLook, Vector3.up * .17f);
                    Put(round, main, Vector3.up * .34f, null, new Vector3(1.2f, .76f, 1.2f));
                    for (int i = 0; i < 6; i++)
                    {
                        Quaternion turn = Quaternion.Euler(0f, i * 60f, 0f);
                        Put(LastSceneArt.RoundedBox(new Vector3(.24f, .26f, .1f), .05f, 2), goldLook, turn * new Vector3(0f, .42f, .7f), turn * Quaternion.Euler(8f, 0f, 45f));
                    }
                    Put(LastSceneArt.RoundedBox(new Vector3(.13f, .56f, .13f), .04f, 2), goldLook, Vector3.up * .96f);
                    Put(LastSceneArt.RoundedBox(new Vector3(.4f, .13f, .13f), .04f, 2), goldLook, Vector3.up * 1.02f);
                    break;
                default:
                    Inside(.74f, .16f, .01f);
                    Put(LastSceneArt.Lathe("yard cap", new[] { new Vector2(.76f, 0f), new Vector2(.75f, .2f), new Vector2(.66f, .42f), new Vector2(.46f, .6f), new Vector2(.2f, .69f), new Vector2(0f, .71f) }, 26), main, Vector3.zero);
                    Put(Torus("yard rim", .15f, .16f), trim, Vector3.up * .05f, null, new Vector3(.76f, 1f, .76f));
                    Put(round, trim, Vector3.up * .8f, null, Vector3.one * .4f);
                    break;
            }
        }
    }
}
