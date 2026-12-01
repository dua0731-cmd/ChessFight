using System.Collections.Generic;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// What happens when: each emote's effects, sounds and eyes, in the confirmed previews' frames (30 per second,
    /// F(n) = n frames into the performance). The free basic emote gets a little dust and a sparkle; the paid four get
    /// stage work (user 11-29: "유료는 왜 유료인지 확실하게").
    /// </summary>
    public sealed partial class PawnEmotePlayer
    {
        static float F(int frame) => frame / 30f;

        struct Cue { public float at; public System.Action act; }
        struct Stream { public float from, to, every; public System.Action<int> act; }

        readonly List<Cue> cues = new List<Cue>();
        readonly List<Stream> streams = new List<Stream>();
        int round;      // which round of a looping emote the cue fires in

        void At(float t, System.Action act) => cues.Add(new Cue { at = t, act = act });
        void Every(float from, float to, float every, System.Action<int> act) =>
            streams.Add(new Stream { from = from, to = to, every = every, act = act });

        void RunCues(float from, float to)
        {
            if (!Info.loop)
            {
                Fire(from, to, 0f);
                return;
            }
            float length = Info.length;
            int first = from < 0f ? 0 : Mathf.FloorToInt(from / length), last = Mathf.FloorToInt(to / length);
            for (int r = first; r <= last; r++)
            {
                round = r;
                Fire(from - r * length, to - r * length, r * length);
            }
        }

        void Fire(float from, float to, float offset)
        {
            float length = Info.loop ? Info.length : float.PositiveInfinity;
            foreach (var c in cues)
                if (c.at > from && c.at <= to && c.at < length) c.act();
            foreach (var s in streams)
            {
                int i0 = from < s.from ? 0 : Mathf.FloorToInt((from - s.from) / s.every) + 1;
                for (int i = i0; ; i++)
                {
                    float at = s.from + i * s.every;
                    if (at > to || at >= s.to || at >= length) break;
                    if (at > from) s.act(i);
                }
            }
        }

        void Play(string name, float level = 1f, float pitch = 1f) => Sound?.Invoke(name, level, pitch, HeadCentre);

        // ------------------------------------------------------------------ shared effects

        static readonly Color Gold = new Color(1f, 0.82f, 0.2f), White = Color.white, Pink = new Color(1f, 0.45f, 0.65f),
            Sky = new Color(0.35f, 0.75f, 1f), Purple = new Color(0.66f, 0.45f, 1f), Red = new Color(1f, 0.28f, 0.2f),
            Mint = new Color(0.4f, 0.95f, 0.6f), Dirt = new Color(0.78f, 0.72f, 0.62f, 0.8f),
            Stone = new Color(0.52f, 0.5f, 0.48f), Tear = new Color(0.45f, 0.78f, 1f, 0.92f), Ink = new Color(0.12f, 0.1f, 0.1f);

        static Color A(Color c, float a) { c.a = a; return c; }

        void Dust(Vector3 at, int count, float size, float speed = 0.55f)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = fx.OnCircle();
                var b = fx.Spawn(PawnEmoteFx.Shape.Ball, time, Down(at) + dir * 0.05f, Dirt, fx.Range(0.35f, 0.55f), size * fx.Range(0.6f, 1f));
                b.velocity = dir * speed * fx.Range(0.6f, 1.2f) + Vector3.up * fx.Range(0.05f, 0.3f);
                b.drag = 4f;
                b.size1 = b.size0 * 1.8f;
                b.fadeFrom = 0.15f;
                b.popIn = 0.03f;
            }
        }

        void Twinkles(Vector3 at, int count, Color color, float size, float spread, float life = 0.45f)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 off = Random3() * spread;
                var b = fx.Spawn(PawnEmoteFx.Shape.Spark, time, at + off, color, life * fx.Range(0.7f, 1.2f), size * fx.Range(0.6f, 1.2f), true);
                b.velocity = off * 0.8f;
                b.drag = 3f;
                b.spin = fx.Range(-120f, 120f);
                b.size1 = size * 0.2f;
                b.fadeFrom = 0.4f;
            }
        }

        void StarBurst(Vector3 at, int count, Color color, float size, float speed, float gravity = 0.8f)
        {
            for (int i = 0; i < count; i++)
            {
                float a = (i + fx.Range(0f, 0.6f)) * Mathf.PI * 2f / count;
                Vector3 dir = Side * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a) + Fwd * fx.Range(-0.2f, 0.4f);
                var b = fx.Spawn(PawnEmoteFx.Shape.Star, time, at, i % 2 == 0 ? color : White, fx.Range(0.45f, 0.7f), size * fx.Range(0.7f, 1.2f), true);
                b.velocity = dir * speed * fx.Range(0.7f, 1.2f);
                b.drag = 3f;
                b.gravity = gravity;
                b.spin = fx.Range(-300f, 300f);
                b.size1 = size * 0.3f;
            }
        }

        void Wave(Vector3 at, Color color, float from, float to, float life, bool flat = true, bool glowing = true)
        {
            var b = fx.Spawn(PawnEmoteFx.Shape.Ring, time, flat ? Down(at) : at, color, life, from, glowing);
            b.size1 = to;
            b.popIn = 0f;
            b.fadeFrom = 0.25f;
            if (!flat)
            {
                // a ring facing out of the pawn's front
                b.billboard = false;
                b.facing = Quaternion.FromToRotation(Vector3.up, Fwd);
            }
        }

        /// <summary>Short strokes radiating out of a point: the comic "flash" marks.</summary>
        void Flash(Vector3 at, Color color, int rays, float inner, float length, float life, float from = 0f, float arc = 360f)
        {
            for (int i = 0; i < rays; i++)
            {
                float a = (from + arc * (rays == 1 ? 0.5f : i / (float)(arc >= 360f ? rays : rays - 1))) * Mathf.Deg2Rad;
                Vector3 dir = Side * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a);
                var b = fx.Spawn(PawnEmoteFx.Shape.Quad, time, at + dir * inner, color, life, length);
                b.billboard = false;
                b.stretch = new Vector3(0.16f, 1f, 1f);
                b.facing = Quaternion.LookRotation(-Fwd, dir);
                b.velocity = dir * 0.35f;
                b.drag = 6f;
                b.size1 = length * 0.55f;
                b.popIn = 0.04f;
                b.fadeFrom = 0.55f;
            }
        }

        void Confetti(Vector3 at, int count, float speed)
        {
            Color[] colors = { Pink, Sky, Gold, Mint, Purple, Red };
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = fx.OnCircle() * fx.Range(0.2f, 1f) + Vector3.up * fx.Range(0.8f, 1.6f);
                var b = fx.Spawn(PawnEmoteFx.Shape.Cube, time, at, colors[i % colors.Length], fx.Range(1.1f, 1.7f), fx.Range(0.035f, 0.055f));
                b.velocity = dir * speed;
                b.drag = 2.6f;
                b.gravity = 0.9f;
                b.floor = Ground.y + 0.01f;
                b.stretch = new Vector3(1f, 0.12f, 0.65f);
                float spin = fx.Range(300f, 800f), phase = fx.Range(0f, 360f);
                Vector3 axis = Random3().normalized;
                b.update = (bit, age) => bit.t.rotation = Quaternion.AngleAxis(phase + spin * age, axis);
                b.fadeFrom = 0.75f;
            }
        }

        void Chips(Vector3 at, int count, float speed, float size)
        {
            for (int i = 0; i < count; i++)
            {
                Vector3 dir = fx.OnCircle() * fx.Range(0.4f, 1f) + Vector3.up * fx.Range(0.7f, 1.8f);
                var b = fx.Spawn(PawnEmoteFx.Shape.Cube, time, Down(at), Stone, fx.Range(0.5f, 0.8f), size * fx.Range(0.6f, 1.4f));
                b.velocity = dir * speed;
                b.gravity = 5f;
                b.floor = Ground.y + 0.01f;
                Vector3 axis = Random3().normalized;
                float spin = fx.Range(400f, 900f);
                b.update = (bit, age) => bit.t.rotation = Quaternion.AngleAxis(spin * Mathf.Min(age, 0.45f), axis);
            }
        }

        void Note(Vector3 at, Color color)
        {
            var b = fx.Spawn(PawnEmoteFx.Shape.Note, time, at, color, 1.1f, fx.Range(0.13f, 0.17f));
            b.velocity = Vector3.up * 0.42f;
            float phase = fx.Range(0f, 6f);
            Vector3 side = Side;
            b.update = (bit, age) => bit.t.position += side * (Mathf.Sin(age * 6f + phase) * 0.07f);
            b.roll = fx.Range(-15f, 15f);
        }

        Vector3 Random3() => new Vector3(fx.Range(-1f, 1f), fx.Range(-1f, 1f), fx.Range(-1f, 1f));

        // ------------------------------------------------------------------ the timelines

        void BuildCues()
        {
            switch (Id)
            {
                case PawnEmoteId.March: March(); break;
                case PawnEmoteId.FistPump: FistPump(); break;
                case PawnEmoteId.HopDance: HopDance(); break;
                case PawnEmoteId.CoverEyes: CoverEyes(); break;
                case PawnEmoteId.Tantrum: Tantrum(); break;
            }
        }

        // ---- 한 칸 행진 (free): heels, four drums, one stomp onto a chess square, the paper crown

        void March()
        {
            At(F(7), () => { Play("click"); Dust(Ground, 4, 0.05f, 0.3f); });
            int[] steps = { 21, 30, 39, 48 };
            for (int i = 0; i < steps.Length; i++)
            {
                int k = i;
                At(F(steps[k]), () => { Play("drum", 0.8f, 1f + 0.03f * (k % 2)); Dust(Foot(k % 2 == 0), 4, 0.06f); });
            }
            At(F(57), () =>
            {
                Play("stomp");
                Dust(Ground + Fwd * 0.12f, 9, 0.08f, 0.8f);
                var tile = fx.Spawn(PawnEmoteFx.Shape.Cube, time, Down(Ground + Fwd * 0.2f), A(new Color(1f, 0.93f, 0.6f), 0.85f), 0.55f, 0.42f, true);
                tile.stretch = new Vector3(1f, 0.04f, 1f);
                tile.facing = root.rotation;
                tile.size1 = 0.5f;
            });
            At(F(68), () => { Play("pop"); Twinkles(HeadTop, 6, Gold, 0.09f, 0.16f); });
            At(F(70), () => Play("chime", 0.7f));
            At(F(88), () => Play("flutter", 0.8f));
            At(F(100), () => Twinkles(HeadCentre + Side * 0.22f, 3, White, 0.06f, 0.06f, 0.3f));
        }

        // ---- 주먹 불끈 (taunt): charge, a star off the raised fist, a burning aura and two flashing biceps, "덤벼"

        void FistPump()
        {
            At(0.02f, () => { Play("rubber"); Wave(Ground, A(Gold, 0.7f), 1.5f, 0.35f, 0.45f); });
            Every(0.02f, F(13), 0.025f, i =>
            {
                Vector3 to = HeadCentre - Vector3.up * 0.22f + Fwd * 0.18f;
                Vector3 from = to + (fx.OnCircle() + Vector3.up * fx.Range(-0.4f, 0.8f)).normalized * 0.65f;
                var b = fx.Spawn(PawnEmoteFx.Shape.Spark, time, from, i % 2 == 0 ? Gold : White, 0.22f, 0.07f, true);
                b.velocity = (to - from) / 0.22f;
                b.size1 = 0.03f;
            });
            At(F(16), () => { Play("whoosh"); Wave(Ground, A(White, 0.9f), 0.3f, 1.8f, 0.4f); Dust(Ground, 12, 0.08f, 1.1f); });
            At(F(19), () =>
            {
                Vector3 fist = Hand(true) + Vector3.up * 0.08f;
                Play("chime");
                var big = fx.Spawn(PawnEmoteFx.Shape.Star, time, fist + Vector3.up * 0.06f, Gold, 0.85f, 0.42f, true);
                big.spin = 90f;
                big.size1 = 0.3f;
                var core = fx.Spawn(PawnEmoteFx.Shape.Star, time, fist + Vector3.up * 0.06f + Fwd * 0.01f, White, 0.6f, 0.2f, true);
                core.spin = -140f;
                StarBurst(fist, 10, Gold, 0.1f, 1.7f);
                Flash(fist, A(White, 0.95f), 10, 0.2f, 0.2f, 0.25f);
                // a pillar of light up from the fist
                var beam = fx.Spawn(PawnEmoteFx.Shape.Quad, time, fist + Vector3.up * 0.6f, A(Gold, 0.5f), 0.6f, 1.2f, true);
                beam.stretch = new Vector3(0.16f, 1f, 1f);
                beam.size1 = 1.7f;
                beam.popIn = 0.06f;
                beam.fadeFrom = 0.2f;
            });
            Every(F(22), F(46), 0.09f, i => Twinkles(Hand(true) + Vector3.up * 0.08f, 1, i % 2 == 0 ? Gold : White, 0.1f, 0.18f, 0.3f));
            // the aura while flexing: sparks and flame streaks rising all round
            At(F(50), () => { Play("aura"); Wave(Ground, Gold, 0.4f, 1.7f, 0.5f); });
            Every(F(50), F(100), 0.028f, i =>
            {
                Vector3 at = Ground + fx.OnCircle() * fx.Range(0.32f, 0.48f) + Vector3.up * fx.Range(0f, 0.25f);
                var b = fx.Spawn(PawnEmoteFx.Shape.Quad, time, at, A(i % 3 == 0 ? White : i % 3 == 1 ? Gold : new Color(1f, 0.55f, 0.15f), 0.75f),
                    fx.Range(0.35f, 0.55f), fx.Range(0.14f, 0.26f), true);
                b.stretch = new Vector3(0.16f, 1f, 1f);
                b.velocity = Vector3.up * fx.Range(0.9f, 1.6f);
                b.size1 = 0.05f;
                b.fadeFrom = 0.3f;
            });
            Every(F(52), F(98), 0.4f, i => Wave(Ground, A(Gold, 0.65f), 0.5f, 1.25f, 0.4f));
            int[] pops = { 70, 85 };
            foreach (int p in pops)
            {
                int frame = p;
                At(F(frame), () =>
                {
                    Play("bulge", 1f, frame == 70 ? 1f : 1.12f);
                    foreach (bool right in new[] { true, false })
                    {
                        Vector3 bicep = Vector3.Lerp(HeadCentre - Vector3.up * 0.2f, Hand(right), 0.7f) + Vector3.up * 0.1f;
                        Flash(bicep, Gold, 5, 0.09f, 0.13f, 0.3f, right ? -30f : 90f, 120f);
                        var s = fx.Spawn(PawnEmoteFx.Shape.Spark, time, bicep + Fwd * 0.05f, White, 0.35f, 0.24f, true);
                        s.spin = 60f;
                        s.size1 = 0.05f;
                    }
                    Wave(HeadCentre - Vector3.up * 0.25f, A(Gold, 0.8f), 0.3f, 1.3f, 0.3f, false);
                });
            }
            int[] flicks = { 120, 128 };
            foreach (int p in flicks)
            {
                int frame = p;
                At(F(frame), () =>
                {
                    Play("tick", 1f, frame == 120 ? 1f : 1.15f);
                    Flash(Hand(true) + Vector3.up * 0.1f, White, 3, 0.08f, 0.09f, 0.22f, 40f, 100f);
                });
            }
            At(F(108), () =>
            {
                var glint = fx.Spawn(PawnEmoteFx.Shape.Spark, time, EyeAt(false) + Fwd * 0.07f + Vector3.up * 0.02f, White, 0.5f, 0.16f, true);
                glint.spin = 220f;
                glint.size1 = 0.03f;
                Play("chime", 0.45f, 1.5f);
            });
        }

        // ---- 깡충깡충 춤 (joy): a dancing chessboard underfoot, notes, sparkling claps, confetti on the spin

        void HopDance()
        {
            Color[] board = { Pink, Sky, Gold, Purple };
            At(0.001f, () =>
            {
                if (round > 0) return;
                for (int x = -1; x <= 1; x++)
                    for (int z = -1; z <= 1; z++)
                    {
                        int cell = (x + 1) * 3 + (z + 1);
                        bool dark = (x + z) % 2 != 0;
                        Vector3 at = Down(Ground + root.rotation * new Vector3(x * 0.44f, 0f, z * 0.44f));
                        var tile = fx.Spawn(PawnEmoteFx.Shape.Cube, time, at, A(White, 0.5f), 1e6f, 0.42f);
                        tile.stretch = new Vector3(1f, 0.02f, 1f);
                        tile.facing = root.rotation;
                        tile.popIn = 0.1f + 0.03f * cell;
                        tile.update = (bit, age) =>
                        {
                            float beats = age / 0.6f;
                            int beat = Mathf.FloorToInt(beats);
                            float hit = 1f - (beats - beat);
                            Color c = board[(beat + cell) % board.Length];
                            bool lit = (beat + (dark ? 1 : 0)) % 2 == 0;
                            bit.color = A(lit ? Color.Lerp(c, White, 0.25f * hit) : c * 0.45f, lit ? 0.45f + 0.4f * hit : 0.3f);
                        };
                        tile.color = A(board[cell % board.Length], 0.5f);
                    }
            });
            float Volume() => round >= 3 ? 0.55f : 1f;
            // the two side hops land
            int[] lands = { 13, 31 };
            for (int i = 0; i < lands.Length; i++)
            {
                int k = i;
                At(F(lands[k]), () =>
                {
                    Play("hop", Volume(), k == 0 ? 1f : 1.08f);
                    Dust(Hips(), 7, 0.06f, 0.7f);
                    Note(HeadCentre + Side * (k == 0 ? -0.42f : 0.42f), k == 0 ? Pink : Sky);
                });
            }
            int[] claps = { 41, 50 };
            foreach (int c in claps)
            {
                int frame = c;
                At(F(frame), () =>
                {
                    Play("clap", Volume(), frame == 41 ? 1f : 1.06f);
                    Vector3 between = (Hand(true) + Hand(false)) * 0.5f + Fwd * 0.06f;
                    var star = fx.Spawn(PawnEmoteFx.Shape.Spark, time, between, White, 0.28f, 0.24f, true);
                    star.size1 = 0.05f;
                    StarBurst(between, 6, Gold, 0.06f, 1f, 1.5f);
                });
            }
            At(F(48), () => Note(HeadCentre + Side * 0.35f + Vector3.up * 0.1f, Gold));
            // the spin: a ribbon of sparks round the body, then confetti as it lands
            Every(F(58), F(68), 0.02f, i =>
            {
                float a = i * 34f * Mathf.Deg2Rad;
                Vector3 at = Hips() + (Side * Mathf.Cos(a) + Fwd * Mathf.Sin(a)) * 0.45f + Vector3.up * (0.05f + 0.03f * i);
                var b = fx.Spawn(PawnEmoteFx.Shape.Spark, time, at, board[i % board.Length], 0.4f, 0.09f, true);
                b.size1 = 0.02f;
                b.spin = 180f;
            });
            At(F(57), () => Play("whoosh", 0.6f * Volume(), 1.3f));
            At(F(68), () =>
            {
                bool big = round % 4 == 3;
                Play("hop", Volume(), 1.2f);
                Play(big ? "confetti" : "chime", (big ? 1f : 0.45f) * Volume(), big ? 1f : 1.2f);
                Confetti(HeadTop + Vector3.up * 0.1f, big ? 90 : 30, big ? 1.9f : 1.2f);
                Dust(Hips(), 10, 0.07f, 0.9f);
                Note(HeadCentre - Side * 0.36f + Vector3.up * 0.15f, Purple);
                if (big)
                {
                    StarBurst(HeadTop, 12, Gold, 0.13f, 1.8f);
                    Wave(Ground, Gold, 0.5f, 2.1f, 0.6f);
                }
            });
        }

        Vector3 Hips() => hips != null ? hips.position : root.position + Vector3.up * 0.26f;

        // ---- 눈 가리고 숨기 (dismay): "띠용" with eyes popping, sweat flying while hiding, two peeks, "휴"

        void CoverEyes()
        {
            At(0.01f, () =>
            {
                Play("boing");
                Flash(HeadCentre, A(White, 0.95f), 9, 0.34f, 0.16f, 0.35f, -10f, 200f);
                Dust(Ground, 8, 0.07f, 0.8f);
            });
            At(F(14), () => { Play("slap"); Flash(HeadCentre + Fwd * 0.22f, White, 6, 0.2f, 0.09f, 0.2f); });
            Every(F(24), F(78), 0.62f, i => Play("shiver", 0.7f));
            // sweat flicking off both sides of the head
            Every(F(20), F(80), 0.11f, i =>
            {
                float s = i % 2 == 0 ? 1f : -1f;
                Vector3 at = HeadCentre + Side * s * 0.2f + Vector3.up * fx.Range(0.06f, 0.16f);
                var b = fx.Spawn(PawnEmoteFx.Shape.Ball, time, at, Tear, 0.5f, fx.Range(0.035f, 0.055f));
                b.velocity = Side * s * fx.Range(0.6f, 1f) + Vector3.up * fx.Range(0.5f, 1f) + Fwd * fx.Range(-0.2f, 0.3f);
                b.gravity = 4f;
                b.alongVelocity = true;
                b.billboard = false;
                b.stretch = new Vector3(0.75f, 1.35f, 0.75f);
                b.popIn = 0.04f;
            });
            // trembling lines beside the body
            Every(F(26), F(76), 0.2f, i =>
            {
                float s = i % 2 == 0 ? 1f : -1f;
                Flash(Hips() + Side * s * 0.34f + Vector3.up * 0.12f, A(White, 0.7f), 3, 0.04f, 0.08f, 0.18f, s > 0 ? -30f : 150f, 60f);
            });
            int[] peeks = { 33, 57 };
            foreach (int p in peeks)
            {
                int frame = p;
                At(F(frame), () =>
                {
                    Play("peek", 1f, frame == 33 ? 1f : 1.15f);
                    foreach (bool right in new[] { true, false })
                    {
                        var s = fx.Spawn(PawnEmoteFx.Shape.Spark, time, EyeAt(right) + Side * (right ? 0.2f : -0.2f) + Vector3.up * 0.1f + Fwd * 0.05f, White, 0.4f, 0.11f, true);
                        s.size1 = 0.02f;
                        s.spin = 200f;
                    }
                });
            }
            At(F(47), () => Play("slap", 0.8f, 1.1f));
            At(F(72), () => Play("slap", 0.8f, 1.2f));
            At(F(96), () =>
            {
                Play("sigh");
                for (int i = 0; i < 4; i++)
                {
                    var b = fx.Spawn(PawnEmoteFx.Shape.Ball, time, HeadCentre + Fwd * 0.2f - Vector3.up * 0.13f - Side * 0.08f,
                        A(White, 0.5f), 0.65f, 0.022f + 0.009f * i);
                    b.velocity = -Side * (0.22f + 0.11f * i) - Vector3.up * 0.09f + Fwd * 0.08f;
                    b.drag = 2.5f;
                    b.size1 = b.size0 * 1.7f;
                    b.fadeFrom = 0.2f;
                }
            });
        }

        // ---- 땅 치며 울상 (rage, the set's face): steam and red, stomps, six cracking blows with tear fountains,
        //      a "쾅" that sends the floor flying, a forehead "콩" with the eyes spinning, a wiped eye

        void Tantrum()
        {
            At(0.02f, () => Play("kettle"));
            Every(0.03f, F(34), 0.075f, i =>
            {
                float s = i % 2 == 0 ? 1f : -1f;
                Vector3 at = HeadCentre + Side * s * 0.17f + Vector3.up * 0.14f;
                var b = fx.Spawn(PawnEmoteFx.Shape.Ball, time, at, A(White, 0.85f), 0.55f, 0.07f);
                b.velocity = Side * s * fx.Range(0.4f, 0.8f) + Vector3.up * fx.Range(0.6f, 1f);
                b.drag = 3f;
                b.size1 = 0.19f;
                b.fadeFrom = 0.25f;
            });
            Every(0.05f, F(34), 0.3f, i => Play("steam", 0.7f, 1f + 0.08f * (i % 3)));
            // the comic vein of anger by the temple
            Every(0.06f, F(36), 0.36f, i => Flash(HeadCentre + Side * 0.2f + Vector3.up * 0.2f + Fwd * 0.06f, Red, 4, 0.04f, 0.07f, 0.3f, 45f));
            foreach (int p in new[] { 25, 33 })
            {
                int frame = p;
                At(F(frame), () =>
                {
                    Play("stomp", 1f, frame == 25 ? 1f : 1.08f);
                    Dust(Foot(frame == 25), 9, 0.08f, 0.9f);
                    Wave(Ground, A(Dirt, 0.6f), 0.4f, 1.4f, 0.35f, true, false);
                });
            }
            At(F(45), () => { Play("flop"); Dust(Ground, 12, 0.09f, 0.8f); });
            // tear fountains, both sides, from the knees to getting up
            Every(F(46), F(130), 0.022f, i =>
            {
                float s = i % 2 == 0 ? 1f : -1f;
                Vector3 at = EyeAt(s > 0) + Fwd * 0.03f + Side * s * 0.04f;
                var b = fx.Spawn(PawnEmoteFx.Shape.Ball, time, at, Tear, 0.75f, fx.Range(0.03f, 0.06f));
                b.velocity = Side * s * fx.Range(0.75f, 1.15f) + Vector3.up * fx.Range(0.9f, 1.5f) + Fwd * fx.Range(0f, 0.3f);
                b.gravity = 5f;
                b.floor = Ground.y + 0.015f;
                b.alongVelocity = true;
                b.billboard = false;
                b.stretch = new Vector3(0.75f, 1.5f, 0.75f);
                b.popIn = 0.03f;
                b.fadeFrom = 0.8f;
            });
            Every(F(46), F(130), 0.35f, i => Play("squirt", 0.45f, 0.9f + 0.12f * (i % 3)));
            int[] hits = { 57, 70, 81, 90, 98, 105 };
            for (int i = 0; i < hits.Length; i++)
            {
                int k = i;
                At(F(hits[k]), () =>
                {
                    bool right = k % 2 == 0;
                    Vector3 at = Down(Hand(right));
                    Play("punch", 0.9f, 0.92f + 0.05f * k);
                    Play("crack", 0.6f, 1f + 0.04f * k);
                    Chips(at, 6 + k, 0.75f, 0.035f);
                    Dust(at, 5, 0.06f, 0.6f);
                    Crack(at, 3 + k / 2, 0.16f + 0.035f * k, Info.length - time);
                    Wave(at, A(White, 0.8f), 0.08f, 0.5f + 0.06f * k, 0.22f);
                });
            }
            At(F(117), () => Play("whoosh", 0.8f, 0.8f));
            At(F(118), () =>
            {
                Vector3 at = Down((Hand(true) + Hand(false)) * 0.5f);
                Play("boom");
                Wave(Ground, White, 0.25f, 2.6f, 0.5f);
                Wave(Ground, A(Dirt, 0.8f), 0.2f, 1.9f, 0.6f, true, false);
                Dust(at, 18, 0.08f, 1.8f);
                Chips(at, 22, 1.25f, 0.055f);
                Crack(at, 9, 0.75f, Info.length - time);
                StarBurst(at + Vector3.up * 0.1f, 9, Gold, 0.11f, 1.6f, 2f);
                // the puddle of tears spreading under the head
                var puddle = fx.Spawn(PawnEmoteFx.Shape.Disc, time, Down(Ground + Fwd * 0.22f) - Vector3.up * 0.004f, A(Tear, 0.55f), Info.length - time + 0.15f, 0.2f);
                puddle.size1 = 1.05f;
                puddle.popIn = 0.2f;
                puddle.fadeFrom = 0.75f;
                puddle.facing = root.rotation;
                puddle.stretch = new Vector3(1.2f, 1f, 0.8f);
            });
            At(F(123), () =>
            {
                Play("bonk");
                Flash(HeadCentre + Fwd * 0.2f, Gold, 8, 0.2f, 0.12f, 0.3f);
            });
            At(Info.holdAt, () =>
            {
                Play("dizzy", 0.9f);
                // stars circling the head while it sways
                for (int i = 0; i < 5; i++)
                {
                    float phase = i * Mathf.PI * 0.4f;
                    var s = fx.Spawn(PawnEmoteFx.Shape.Star, time, HeadTop, i % 2 == 0 ? Gold : White, Info.holdFor + 0.25f, 0.12f, true);
                    s.update = (bit, age) =>
                    {
                        float a = phase + age * 9f;
                        bit.t.position = HeadTop + (Side * Mathf.Cos(a) + Fwd * Mathf.Sin(a)) * 0.27f + Vector3.up * 0.02f * Mathf.Sin(a * 2f);
                    };
                }
            });
            float after = Info.holdFor;
            At(F(133) + after, () => Play("sniff", 0.9f));
            At(F(137) + after, () => Play("wipe", 0.9f));
            At(F(147) + after, () => Twinkles(EyeAt(true) + Fwd * 0.08f, 2, White, 0.06f, 0.04f, 0.3f));
        }

        /// <summary>Jagged dark cracks running out from a hit, staying until <paramref name="life"/>.</summary>
        void Crack(Vector3 at, int arms, float length, float life)
        {
            for (int a = 0; a < arms; a++)
            {
                float angle = (a + fx.Range(-0.3f, 0.3f)) * 360f / arms;
                Vector3 p = at;
                const int pieces = 3;
                for (int k = 0; k < pieces; k++)
                {
                    angle += fx.Range(-38f, 38f);
                    Vector3 dir = Quaternion.Euler(0f, angle, 0f) * Vector3.forward;
                    float step = length / pieces * fx.Range(0.75f, 1.25f);
                    var b = fx.Spawn(PawnEmoteFx.Shape.Cube, time, p + dir * step * 0.5f, A(Ink, 0.85f), life, 1f);
                    b.stretch = new Vector3(0.022f * (1f - 0.24f * k), 0.006f, step);
                    b.facing = Quaternion.LookRotation(dir, Vector3.up);
                    b.popIn = 0.03f + 0.03f * k;
                    b.fadeFrom = 0.85f;
                    p += dir * step;
                }
            }
        }

        // ------------------------------------------------------------------ eyes and colour over time

        /// <summary>Key poses (frame, eyes); in between they blend over the last tenth of a second before the next key.</summary>
        EyePose Keys(float t, params (int frame, EyePose pose)[] keys)
        {
            EyePose p = keys[0].pose;
            foreach (var k in keys)
            {
                float w = Mathf.Clamp01((t - F(k.frame)) / 0.09f);
                if (w <= 0f) break;
                p = EyePose.Lerp(p, k.pose, w);
            }
            return p;
        }

        static EyePose E(float open = 1f, float size = 1f, float slant = 0f, float lookX = 0f, float lookY = 0f, float openR = -1f) =>
            new EyePose { openL = open, openR = openR < 0f ? open : openR, size = size, slant = slant, look = new Vector2(lookX, lookY) };

        EyePose EyesAt(float t)
        {
            switch (Id)
            {
                case PawnEmoteId.March:
                    return Keys(t, (0, E()), (63, E(0.72f)), (84, E(0.42f, 1f, -14f, -0.025f, -0.02f)), (99, E()));

                case PawnEmoteId.FistPump:
                {
                    var p = Keys(t,
                        (0, E()),
                        (3, E(0.45f, 1.05f, 24f)),              // squeezing up the strength
                        (17, E(1f, 1.4f, 0f, 0f, 0.012f)),      // eyes shining at the raised fist
                        (49, E(0.38f, 1.15f, 30f)),             // fierce slits while flexing
                        (69, E(1f, 1.45f, 18f)),                // the pop
                        (75, E(0.38f, 1.15f, 30f)),
                        (84, E(1f, 1.45f, 18f)),
                        (90, E(0.38f, 1.15f, 30f)),
                        (102, E(0.65f, 1.05f, 10f, 0.012f, 0f)),
                        (108, E(0.7f, 1.1f, 8f, 0.012f, 0f, 0.09f)),   // a cocky wink
                        (130, E()));
                    return p;
                }

                case PawnEmoteId.HopDance:
                    return Keys(t,
                        (0, E(0.34f, 1.25f, -12f)),             // happy squeezed eyes
                        (39, E(1f, 1.25f)),                     // open on the claps
                        (44, E(0.34f, 1.25f, -12f)),
                        (49, E(1f, 1.25f)),
                        (53, E(0.34f, 1.25f, -12f)),
                        (58, E(1f, 1.4f)),                      // wide for the spin and the landing
                        (70, E(0.34f, 1.25f, -12f)));

                case PawnEmoteId.CoverEyes:
                {
                    var p = Keys(t,
                        (0, E(1f, 1.75f)),                      // popped
                        (11, E(0.1f, 1f, -20f)),                // squeezed shut behind the mittens
                        (32, E(1f, 1.5f, 0f, -0.018f, 0f)),     // peek, glance one way
                        (39, E(1f, 1.5f, 0f, 0.018f, 0f)),
                        (46, E(0.1f, 1f, -20f)),
                        (56, E(1f, 1.6f, 0f, 0.02f, 0f)),       // second peek, the other way first
                        (64, E(1f, 1.6f, 0f, -0.02f, 0f)),
                        (71, E(0.1f, 1f, -20f)),
                        (80, E(1f, 1.2f, -10f, -0.032f, 0f)),   // sneaking: left...
                        (86, E(1f, 1.2f, -10f, 0.032f, 0f)),    // ...right
                        (96, E(0.35f, 1f, -14f)),               // phew
                        (108, E()));
                    return p;
                }

                case PawnEmoteId.Tantrum:
                {
                    var p = Keys(PawnEmoteCatalog.Baked(Info, t),
                        (0, E(0.6f, 1.1f, 32f)),                // furious
                        (18, E(0.9f, 1.2f, 32f)),
                        (44, E(0.12f, 1.25f, -32f)),            // bawling: > <
                        (110, E(1f, 1.55f, -10f)),              // the big swing, eyes wide
                        (121, E(1f, 1.6f)),
                        (138, E(0.45f, 1.1f, -24f, 0f, -0.012f)),
                        (146, E(0.8f, 1.05f, -12f)));
                    // 눈알 돌아가기: in the hold after the forehead hits the floor
                    float dizzy = DizzyWeight(t);
                    if (dizzy > 0f)
                    {
                        float into = t - Info.holdAt;
                        p.spin = into * 900f * dizzy;
                        p.roll = into * 820f;
                        p.orbit = 0.034f * dizzy;
                        p.openL = p.openR = Mathf.Lerp(p.openL, 0.62f, dizzy);
                        p.size = Mathf.Lerp(p.size, 1.6f, dizzy);
                        p.slant *= 1f - dizzy;
                    }
                    return p;
                }
            }
            return EyePose.Plain;
        }

        Color TintAt(float t)
        {
            if (Id != PawnEmoteId.Tantrum) return Color.white;
            float hot = Mathf.Clamp01(t / F(14)) * (1f - Mathf.Clamp01((t - F(40)) / 0.4f));
            float pulse = hot * (0.85f + 0.15f * Mathf.Sin(t * 26f));
            return Color.Lerp(Color.white, new Color(1f, 0.42f, 0.34f), pulse);
        }
    }
}
