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
    /// R1029 ⑧ (2027-01-01, the user's plan for the ultimates, ③ 룩앤롤: "기준은 성채검 … 상아색 돌과 주황 불빛"; later that day, instead
    /// of the plan's column of walls built round him: "룩앤룩은 지금처럼 커지는 게 재밌을 듯"): the rook's ultimate in Sword Fight - he
    /// himself, huge, as before - with the board, the stone and the end of it drawn as his 성채검 is, in place of the charred
    /// copies, the squares drawn in light ahead of him and the scorched rings (PawnRushSkillFx.RookRoll.cs keeps those for anyone else):
    /// <list type="number">
    /// <item>he swells as he topples, out of a burst of stone and dust, a little past his size and back;</item>
    /// <item>his crown and his foot press a furrow each into the board, the crown's teeth bite notches beside it, embers fly
    /// off where stone grinds on wood;</item>
    /// <item>whoever he runs down goes in a spray of splinters and lumps of stone;</item>
    /// <item>at the end he shrinks back to himself in a bank of white dust and walks out of it.</item>
    /// </list>
    /// Where he is about to roll: the same squares as before, their edges red-hot. Sounds, words and times as they were.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        sealed class RrBreakFx
        {
            public readonly Dictionary<Vector2Int, (BreakPart part, float heat)> file = new Dictionary<Vector2Int, (BreakPart part, float heat)>();
            public readonly List<Vector4> been = new List<Vector4>();
            public BreakTrail edgeA, edgeB, teeth;
            public float born, phase = -1f, embers, dust;
            public int nicks;
            public bool down;
            public Vector3 vel;
            public Matrix4x4 drawn;
        }

        /// <summary>How long he takes to swell to his size as he topples (s), and to shrink back at the end.</summary>
        const float RrSwell = 0.34f, RrShrink = 0.24f;
        Material rrStoneWhite, rrStoneBlack;
        Mesh[] meshRrLumps;

        /// <summary>Lumps broken off a wall: as thick as they are wide (the board's own chips are splinters).</summary>
        Mesh[] RrLumps() => meshRrLumps ??= new[] { RrLump(3), RrLump(11), RrLump(27), RrLump(42) };

        /// <summary>A broken lump of stone, about 0.15 m: twelve corners knocked in and out, flat faces between them. It wears the
        /// bare stone of the castle's own picture (RookKeep: ivory in the white one, ash in the black one).</summary>
        static Mesh RrLump(int seed)
        {
            const float g = 1.618034f;
            var at = new[]
            {
                new Vector3(-1f, g, 0f), new Vector3(1f, g, 0f), new Vector3(-1f, -g, 0f), new Vector3(1f, -g, 0f), new Vector3(0f, -1f, g), new Vector3(0f, 1f, g),
                new Vector3(0f, -1f, -g), new Vector3(0f, 1f, -g), new Vector3(g, 0f, -1f), new Vector3(g, 0f, 1f), new Vector3(-g, 0f, -1f), new Vector3(-g, 0f, 1f),
            };
            int[] faces =
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11, 1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9, 4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            };
            var dice = new System.Random(seed);
            float Roll(float lo, float hi) => lo + (hi - lo) * (float)dice.NextDouble();
            var shape = new Vector3(Roll(0.8f, 1.25f), Roll(0.6f, 0.95f), Roll(0.75f, 1.1f));
            for (int i = 0; i < at.Length; i++) at[i] = Vector3.Scale(at[i].normalized, shape) * (0.075f * Roll(0.72f, 1.18f));
            var v = new Vector3[faces.Length]; var uv = new Vector2[faces.Length]; var t = new int[faces.Length];
            for (int i = 0; i < faces.Length; i++)
            {
                var p = at[faces[i]];
                v[i] = p; t[i] = i;
                uv[i] = new Vector2(0.1225f + Mathf.Clamp(p.x + p.z * 0.4f, -0.1f, 0.1f) * 0.11f, 0.50f + Mathf.Clamp(p.y + p.z * 0.3f, -0.1f, 0.1f) * 0.35f);
            }
            var m = new Mesh { name = "Stone lump", hideFlags = HideFlags.HideAndDontSave, vertices = v, uv = uv, triangles = t };
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        /// <summary>The stone his sword-castle is of (the F's, RookKeep), for the lumps that fly.</summary>
        Material RrStone(UltShow u)
        {
            if (rrStoneWhite == null) rrStoneWhite = Resources.Load<Material>("SwordFightSkillFx/RookKeep/RookKeep_White");
            if (rrStoneBlack == null) rrStoneBlack = Resources.Load<Material>("SwordFightSkillFx/RookKeep/RookKeep_Black");
            return u.by != null && u.by.Team == Teams.Black ? rrStoneBlack : rrStoneWhite;
        }

        /// <summary>The white dust of his stones (a black rook's is greyer).</summary>
        static Color RrDust(UltShow u) => u.by != null && u.by.Team == Teams.Black ? new Color(0.36f, 0.35f, 0.35f, 0.62f) : new Color(0.66f, 0.62f, 0.55f, 0.66f);

        void RrPuff(UltShow u, Vector3 at, int count, float spread, float speed, float up, float size, float life, Vector3 push = default)
        {
            Color c = RrDust(u);
            for (int i = 0; i < count; i++)
            {
                float a = Random.value * Mathf.PI * 2f;
                var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                smoke.Emit(at + way * Random.Range(0f, spread) + Vector3.up * Random.Range(0.05f, 0.3f), way * speed * Random.Range(0.2f, 1f) + push + Vector3.up * up * Random.Range(0.2f, 1f),
                    size * Random.Range(0.6f, 1.25f), life * Random.Range(0.65f, 1.2f), (Color32)Color.Lerp(c * 0.8f, c, Random.value), Random.Range(-40f, 40f));
            }
        }

        /// <summary>Lumps of stone thrown from <paramref name="at"/>.</summary>
        void RrStones(UltShow u, Vector3 at, int count, Vector3 way, float wide, float speed, float floor, float big = 1f)
        {
            var stone = RrStone(u);
            if (stone == null) return;
            for (int i = 0; i < count; i++)
            {
                var v = (way + Random.insideUnitSphere * wide + Vector3.up * 0.6f).normalized * speed * Random.Range(0.4f, 1f);
                BreakFling("stone", RrLumps()[Random.Range(0, 4)], stone, at + Random.insideUnitSphere * 0.3f, v, big * Random.Range(0.8f, 2.1f), Random.Range(1.2f, 2f), floor, true);
            }
        }

        // ---------------------------------------------------------------- 1: he swells

        /// <summary>The key: he goes down and up at once - the board splits under him, stone and dust burst out.</summary>
        void RrBreakTopple(UltShow u, RrFx f, SkillFxEvent e)
        {
            BreakBuild();
            var b = BreakOf(u);
            f.broke = new RrBreakFx { born = Clock };
            var k = f.broke;
            if (b != null)
            {
                k.edgeA = BreakTrailMake(BreakRook, b.y + 0.026f, 0.11f * CellSize * 0.5f, 4.2f, 0.55f, 0.4f);
                k.edgeB = BreakTrailMake(BreakRook, b.y + 0.026f, 0.11f * CellSize * 0.5f, 4.2f, 0.55f, 0.4f);
                k.teeth = BreakTrailMake(BreakRook, b.y + 0.028f, 0.06f * CellSize * 0.5f, 3.6f, 0.9f, 0.35f);
            }
            Vector3 floor = Ground(e.at);
            BreakStrike(b, floor, 1.9f, 0.9f, 0.45f, 2.4f, 1.6f);
            BreakChips(b, floor, 12, Vector3.zero, 5f);
            RrStones(u, floor + Vector3.up * 0.8f, 10, Vector3.up, 1.3f, 7f, floor.y);
            RrPuff(u, floor, 26, 0.7f, 5f, 0.9f, 1f, 1.2f);
            SparkBurst(floor + Vector3.up * 0.6f, 20, BreakSpark(u, true), Vector3.up, 85f, 3f, 10f, 0.5f, 0.04f);
            RrSound(RrSnd.Topple, SwordCueLevel(u));
            f.loop = RrRollLoop();
            f.loopLevel = 0f;
            UltAudioBuild();
        }

        /// <summary>His body this frame: from himself, standing, to the great one on its side - a little past its size and back.</summary>
        Matrix4x4 RrBreakBody(RrFx f, Vector3 center, Vector3 dir, Quaternion turn)
        {
            float t = Mathf.Clamp01((Clock - f.broke.born) / RrSwell), w = t - 1f, grown = 1f + 2.9f * w * w * w + 1.9f * w * w;
            Quaternion q = Quaternion.Slerp(Quaternion.LookRotation(dir, Vector3.up), turn, Smooth01(t / 0.7f));
            var m = Matrix4x4.TRS(center, q, Vector3.one) * Matrix4x4.Scale(new Vector3(Mathf.LerpUnclamped(1f, f.width, grown), Mathf.LerpUnclamped(1f, f.length, grown), Mathf.LerpUnclamped(1f, f.width, grown))) * f.canon;
            f.broke.drawn = m;
            return m;
        }

        /// <summary>What he does to the board as he rolls, this frame.</summary>
        void RrBreakRoll(UltShow u, RrFx f, PawnRushSkillParams s, Vector3 center, Vector3 dir, float speed, float fast, bool air, float dt, Camera cam)
        {
            var k = f.broke;
            var b = BreakOf(u);
            Vector3 right = new Vector3(dir.z, 0f, -dir.x), ground = center - Vector3.up * s.rrRadius;
            k.vel = dir * speed;
            if (b != null) RrFurrows(u, f, k, b, s, center, dir, right, speed, fast, air);
            if (!air && dt > 0f)
            {
                k.embers += dt * Mathf.Lerp(10f, 60f, fast);
                while (k.embers >= 1f)
                {
                    // Stone grinding on wood: out from under him, thrown back and up.
                    k.embers -= 1f;
                    float across = (Random.value < 0.5f ? -0.43f : 0.43f) + Random.Range(-0.06f, 0.06f);
                    Vector3 at = ground + right * (across * s.rrLength) - dir * (0.2f * s.rrRadius) + Vector3.up * 0.06f;
                    sparks.Emit(at, -dir * (speed * Random.Range(0.1f, 0.5f)) + Vector3.up * Random.Range(0.8f, 3.6f) + right * Random.Range(-1.2f, 1.2f), Random.Range(0.02f, 0.045f), Random.Range(0.25f, 0.55f), Tint(BreakSpark(u, Random.value < 0.6f), 0.2f));
                }
                k.dust += dt * Mathf.Lerp(16f, 46f, fast);
                while (k.dust >= 1f)
                {
                    k.dust -= 1f;
                    float across = Random.Range(-0.5f, 0.5f) * s.rrLength;
                    RrPuff(u, ground + right * across - dir * (s.rrRadius * 0.5f), 1, 0.15f, 0.9f, 0.7f, 0.85f + 0.45f * fast, 1.15f, -dir * (speed * 0.12f) + right * (across * 0.6f));
                }
            }
            RrBreakFile(u, f, k, s, center, dir, right, speed, dt);
        }

        // ---------------------------------------------------------------- 2: the roll

        /// <summary>What he leaves in the board: a furrow under his foot and one under his crown, and beside that the notches of
        /// its teeth, one for each that comes round; the board splits behind him, splinters and grit fly where they bite.</summary>
        void RrFurrows(UltShow u, RrFx f, RrBreakFx k, BreakBoard b, PawnRushSkillParams s, Vector3 center, Vector3 dir, Vector3 right, float speed, float fast, bool air)
        {
            if (k.been.Count == 0 || new Vector2(k.been[k.been.Count - 1].x - center.x, k.been[k.been.Count - 1].z - center.z).sqrMagnitude > 0.16f) k.been.Add(new Vector4(center.x, b.y, center.z, Clock));
            while (k.been.Count > 60) k.been.RemoveAt(0);
            float phase = Mathf.Repeat(f.angle, 60f);
            bool bit = k.phase >= 0f && phase < k.phase - 20f;
            k.phase = phase;
            if (air || Clock - k.born < RrSwell * 0.7f)
            {
                BreakTrailLift(k.edgeA);
                BreakTrailLift(k.edgeB);
                return;
            }
            Vector3 under = new Vector3(center.x, b.y, center.z);
            float half = 0.45f * s.rrLength;
            Vector3 crown = under + right * half, foot = under - right * half;
            BreakTrailTo(k.edgeA, crown, 0.10f);
            BreakTrailTo(k.edgeB, foot, 0.10f);
            if (!bit) return;
            k.nicks++;
            Vector3 from = crown - right * (0.17f * s.rrLength), to = crown + right * (0.07f * s.rrLength);
            BreakTrailLift(k.teeth);
            for (int i = 0; i <= 4; i++) BreakTrailTo(k.teeth, Vector3.Lerp(from, to, i / 4f) + dir * (0.02f * Mathf.Sin(i * 2.1f + k.nicks)), 0.01f);
            BreakTrailLift(k.teeth);
            BreakStrike(b, (k.nicks & 1) == 0 ? crown : foot, 0.75f + 0.35f * fast, 0.62f + 0.25f * fast, 0.22f, 2.0f, 1.6f);
            for (int i = 0; i < 6; i++)
                sparks.Emit(Vector3.Lerp(from, to, Random.value) + Vector3.up * 0.05f, -dir * (speed * Random.Range(0.25f, 0.8f)) + Vector3.up * Random.Range(1f, 4f) + right * Random.Range(-1f, 1f), Random.Range(0.02f, 0.045f), Random.Range(0.2f, 0.45f), Tint(BreakSpark(u, Random.value < 0.6f), 0.2f));
            BreakChips(b, ((k.nicks & 1) == 0 ? crown : foot) - dir * 0.3f, 2, -dir * (speed * 0.2f), 3f);
            if (k.nicks % 3 == 0) RrStones(u, foot + Vector3.up * 0.1f, 1, -dir, 0.5f, 3.5f, b.y, 0.6f);
        }

        /// <summary>Where it is about to roll (the squares RrDrawFile takes, no more and no fewer): their edges hot iron, brighter
        /// for the other side; each comes up and cools by itself, so nothing jumps as it turns.</summary>
        void RrBreakFile(UltShow u, RrFx f, RrBreakFx k, PawnRushSkillParams s, Vector3 center, Vector3 dir, Vector3 right, float speed, float dt)
        {
            var me = Viewer;
            bool ours = me == null || !Teams.AreEnemies(me.Team, u.by.Team);
            float floorY = center.y - s.rrRadius, len = Mathf.Clamp(Mathf.Max(speed, 15f) * 0.6f, 9f, 24f);
            rrSeen.Clear();
            for (float x = s.rrRadius; x <= len + s.rrRadius; x += 1f)
                for (float across = -FamSquare; across <= FamSquare + 0.01f; across += FamSquare)
                {
                    var c = Cell(center + dir * x + right * across);
                    if (!rrSeen.Add(c)) continue;
                    float fy = BoardFloor(u, c, floorY);
                    if (float.IsNaN(fy)) continue;
                    float want = (ours ? 0.42f : 0.95f) * (1f - Smooth01((x - len * 0.7f) / (len * 0.3f + 1f)));
                    if (!k.file.TryGetValue(c, out var cell))
                    {
                        if (want < 0.03f) continue;
                        var part = BreakMake("file", meshBreakFlat, matBreakRim, BreakRook);
                        Vector3 p = CellFlat(c);
                        p.y = fy + 0.029f;
                        part.tf.position = p;
                        part.tf.localScale = new Vector3(2.4f, 1f, 2.4f);
                        cell = (part, 0f);
                    }
                    cell.heat = Mathf.MoveTowards(cell.heat, want, dt * 5f);
                    k.file[c] = cell;
                }
            RrFileDraw(k, rrSeen, dt);
        }

        readonly List<Vector2Int> rrCold = new List<Vector2Int>();

        void RrFileDraw(RrBreakFx k, HashSet<Vector2Int> wanted, float dt)
        {
            rrCold.Clear();
            rrCold.AddRange(k.file.Keys);
            foreach (var c in rrCold)
            {
                var cell = k.file[c];
                if (wanted == null || !wanted.Contains(c))
                {
                    cell.heat = Mathf.MoveTowards(cell.heat, 0f, dt * 2.2f);
                    if (cell.heat <= 0.001f)
                    {
                        cell.part.Free();
                        k.file.Remove(c);
                        continue;
                    }
                    k.file[c] = cell;
                }
                BreakPaint(cell.part, 1f);
                cell.part.block.SetFloat(BreakHalfId, 1.2f);
                cell.part.block.SetVector(BreakThickId, new Vector4(CellSize * 0.5f - 0.02f, 0f, 0f, 0f));
                cell.part.block.SetFloat(BreakHeatId, cell.heat);
                cell.part.block.SetFloat(BreakFlareId, 0f);
                cell.part.block.SetFloat(BreakClockId, RealClock % 600f);
                cell.part.Show(true);
                cell.part.Apply();
            }
        }

        // ---------------------------------------------------------------- 3: the pins

        /// <summary>He runs one down: splinters off the board, lumps of stone off himself, a cloud of white dust.</summary>
        void RrBreakHit(UltShow u, SkillFxEvent e, Vector3 at)
        {
            if (!(u.state is RrFx f) || f.broke == null) return;
            var b = BreakOf(u);
            Vector3 dir = Flat(e.dir).sqrMagnitude > 1e-4f ? Flat(e.dir).normalized : Vector3.forward, feet = Ground(e.target.Hips.position);
            BreakStrike(b, feet, 1.5f, 1f, 0.5f, 2.6f, 1.6f);
            BreakChips(b, feet, 10, dir * 3f, 5.5f);
            RrPuff(u, feet, 24, 0.6f, 4f, 1.3f, 1.1f, 1.2f, dir * 2.5f);
            SparkBurst(at, 24, BreakSpark(u, true), dir + Vector3.up * 0.5f, 60f, 4f, 13f, 0.5f, 0.045f);
            RrStones(u, at, 9, dir, 0.9f, 8f, feet.y);
            RrStones(u, at + Vector3.up * 0.2f, 3, dir + Vector3.up * 0.4f, 0.6f, 6.5f, feet.y, 2.2f);
        }

        /// <summary>The rook lift, its landing, a crash into something: the board splits under it, stone and dust.</summary>
        void RrBreakLand(UltShow u, RrFx f, Vector3 floor, float hard)
        {
            var b = BreakOf(u);
            BreakStrike(b, floor, 1.2f + 1.3f * hard, 0.7f + 0.3f * hard, 0.3f + 0.4f * hard, 2.4f, 1.6f);
            BreakChips(b, floor, Mathf.RoundToInt(6 + 12 * hard), Vector3.zero, 4f + 3f * hard);
            RrPuff(u, floor, Mathf.RoundToInt(12 + 16 * hard), 0.8f, 3f + 4f * hard, 0.8f, 0.9f + 0.4f * hard, 1.1f);
            RrStones(u, floor + Vector3.up * 0.2f, Mathf.RoundToInt(3 + 8 * hard), Vector3.up, 1.2f, 4f + 3f * hard, floor.y);
            SparkBurst(floor + Vector3.up * 0.15f, Mathf.RoundToInt(10 + 24 * hard), BreakSpark(u, true), Vector3.up, 80f, 3f, 10f, 0.5f, 0.04f);
        }

        /// <summary>Into a wall, or down off something.</summary>
        void RrBreakCrash(UltShow u, RrFx f, SkillFxEvent e, Vector3 floor)
        {
            RrBreakLand(u, f, floor, 0.8f);
            Vector3 dir = Flat(e.dir).sqrMagnitude > 1e-4f ? Flat(e.dir).normalized : Vector3.forward;
            RrStones(u, e.at + dir * 0.6f, 8, -dir, 0.9f, 6f, floor.y);
            RrPuff(u, e.at + dir * 0.6f, 14, 0.7f, 2.5f, 1.4f, 0.8f, 1f, -dir * 2f);
            SparkBurst(e.at + dir * 0.6f, 20, BreakSpark(u, true), -dir, 70f, 4f, 12f, 0.5f, 0.04f);
        }

        /// <summary>A piece of its own side sent on ahead (castling): the board's dust off its feet as it goes.</summary>
        void RrBreakMate(UltShow u, RagdollPawn mate, float life)
        {
            float left = 0f;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (age >= life || mate == null) return false;
                left += dt * 40f;
                while (left >= 1f)
                {
                    left -= 1f;
                    RrPuff(u, FloorUnder(mate), 1, 0.2f, 0.8f, 0.6f, 0.45f, 0.7f);
                }
                return true;
            }));
        }

        // ---------------------------------------------------------------- 4: the end

        /// <summary>The end: he shrinks back to himself, upright, in a bank of white dust.</summary>
        void RrBreakDown(UltShow u, RrFx f, bool full)
        {
            var k = f.broke;
            if (k == null || k.down) return;
            k.down = true;
            var b = BreakOf(u);
            Vector3 mid = u.by != null ? u.by.Hips.position : k.been.Count > 0 ? (Vector3)k.been[k.been.Count - 1] : Vector3.zero;
            Vector3 floor = Ground(mid), on = Vector3.ClampMagnitude(k.vel, 5f) * 0.45f;
            var body = f.baked;
            var mats = f.mats;
            f.baked = null;   // (this draws it, and lets it go)
            if (body != null)
            {
                var by = u.by;
                var skin = by != null ? by.skin : null;
                Vector3 was = k.drawn.MultiplyPoint3x4(f.canon.inverse.MultiplyPoint3x4(Vector3.zero)), wide = new Vector3(f.width, f.length, f.width);
                Vector3 way = k.vel.sqrMagnitude > 0.1f ? k.vel.normalized : Vector3.forward;
                Quaternion lay = Quaternion.LookRotation(way, Vector3.up) * Quaternion.AngleAxis(f.angle, Vector3.right) * Quaternion.Euler(0f, 0f, -90f);
                Matrix4x4 canon = f.canon;
                anims.Add(new Ongoing((age, dt) =>
                {
                    float t = age / RrShrink;
                    if (t >= 1f || by == null || mats == null || mats.Length == 0) return false;
                    float gone = BreakEase(t);
                    Vector3 face = Flat(by.Facing);
                    Quaternion up = Quaternion.LookRotation(face.sqrMagnitude > 1e-4f ? face.normalized : way, Vector3.up);
                    var m = Matrix4x4.TRS(Vector3.Lerp(was, by.Hips.position, gone), Quaternion.Slerp(lay, up, gone), Vector3.Lerp(wide, Vector3.one, gone)) * canon;
                    for (int i = 0; i < body.subMeshCount; i++)
                    {
                        var mat = mats[Mathf.Min(i, mats.Length - 1)];
                        if (mat == null) continue;
                        Graphics.RenderMesh(new RenderParams(mat)
                        {
                            shadowCastingMode = ShadowCastingMode.On, receiveShadows = true, layer = skin != null ? skin.gameObject.layer : 0,
                            renderingLayerMask = skin != null ? skin.renderingLayerMask : 1u, worldBounds = new Bounds(mid, Vector3.one * 12f),
                        }, body, i, m);
                    }
                    return true;
                }, () => Object.Destroy(body)));
            }
            if (k.edgeA != null) k.edgeA.done = k.edgeB.done = k.teeth.done = true;
            var file = k.file;
            anims.Add(new Ongoing((age, dt) =>
            {
                RrFileDraw(k, null, dt * 1.6f);
                return file.Count > 0;
            }, () =>
            {
                foreach (var c in file.Values) c.part.Free();
                file.Clear();
            }));
            if (!full) return;
            BreakStrike(b, floor, 2.4f, 0.95f, 0.5f, 2.6f, 1.6f);
            BreakChips(b, floor, 12, on * 0.5f, 5f);
            RrStones(u, floor + Vector3.up * 1.2f, 16, Vector3.zero, 1f, 5f, floor.y, 1.5f);
            // White dust: a bank of it low all round, and a cloud he comes out of.
            RrPuff(u, floor, 44, 1.5f, 4.6f, 0.7f, 1.5f, 1.7f, on * 0.3f);
            RrPuff(u, floor + Vector3.up * 0.5f, 34, 0.8f, 1.1f, 1.5f, 1.35f, 1.35f, on * 0.2f);
            SparkBurst(floor + Vector3.up * 0.6f, 26, BreakSpark(u, true), Vector3.up, 80f, 2f, 8f, 0.7f, 0.04f);
            var me = Viewer;
            Shake(me != null && me == u.by ? 0.22f : 0.16f * (me != null ? Mathf.Clamp01(1f - Vector3.Distance(me.Hips.position, mid) / 20f) : 0.5f), 0.4f);
            if (b == null) return;
            // The night parts along its last stretch, and the squares lift off that way.
            Vector3 last = new Vector3(mid.x, b.y, mid.z), early = last - (k.vel.sqrMagnitude > 0.1f ? k.vel.normalized : Vector3.forward) * 3f;
            for (int i = k.been.Count - 1; i >= 0; i--)
            {
                early = new Vector3(k.been[i].x, b.y, k.been[i].z);
                if ((early - last).magnitude > 6f) break;
            }
            if ((early - last).magnitude < 1.5f) early = last - (k.vel.sqrMagnitude > 0.1f ? k.vel.normalized : Vector3.forward) * 3f;
            b.cutSet = true;
            b.cutA = early + Vector3.up * 0.9f;
            b.cutB = last + (last - early) * 0.4f + Vector3.up * 0.9f;
            b.fanAt = last;
            b.fanWay = (last - early).normalized;
            Vector3 lineA = early, lineB = last;
            b.order = c =>
            {
                Vector3 ab = lineB - lineA, off = Flat(c - lineA);
                float t = Mathf.Clamp01(Vector3.Dot(off, ab) / Mathf.Max(0.01f, ab.sqrMagnitude));
                return (off - ab * t).magnitude / 26f + 0.16f * t;
            };
        }

        void RrBreakClear(RrFx f)
        {
            var k = f.broke;
            if (k == null) return;
            if (k.edgeA != null) k.edgeA.done = k.edgeB.done = k.teeth.done = true;
            foreach (var c in k.file.Values) c.part.Free();
            k.file.Clear();
            f.broke = null;
        }
    }
}
