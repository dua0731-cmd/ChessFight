using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1227: the rook's two skills on the course, for real (PawnRushSkillFx.RealKit.cs). 힘세지기: two clean bands of air round its
    /// body, thin dust under each heavy step, the ring over it running down with its time, a square let into the floor under
    /// the one it could take; a thrown piece leaves a soft streak and lands in dust. 성벽 짓기: the rook turned to grey stone, a
    /// hammer of wood and iron tapping over it, its double running where the wall goes with the squares ahead of it, the
    /// wall of real stone (PawnRushRealStone) coming up behind in stone dust, a tower at each corner, a cloth flag on its
    /// end. The same show as PawnRushSkillFx.SetFourJYC.cs's own: its rules' looks, times, sizes and sounds.
    /// </summary>
    public partial class PawnRushSkillFx
    {
        // ---------------------------------------------------------------- 힘세지기

        // (12-28, the user: "힘세지기 이펙트가 약간 밋밋함", then "깔끔하게 다듬어주고 연기를 좀 줄여줘": what shows its strength is the two clean
        // bands of air round its body, its weight and what it throws. Dust only where something heavy meets the floor, one thin
        // low layer of it; steam only as it grows and as its strength goes.)

        /// <summary>Growing (JyStrongFx 0), a frame of it: a thin wisp off its shoulders, grit hopping round its feet.</summary>
        void RealStrongSteam(RagdollPawn by, float dt)
        {
            if (Random.value < 7f * dt)
            {
                Vector3 off = RealShoulder(by, out Vector3 from);
                RealPuff(from, CmSteam, 1, 0.16f, 0.17f, 0.26f, 0.9f, off, 0.92f, 0.22f);
            }
            if (Random.value < 14f * dt)
            {
                Vector3 out2 = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward, at = FloorUnder(by) + out2 * Random.Range(0.35f, 0.7f);
                RealChips(at + Vector3.up * 0.04f, Vector3.up, FloorColor(at), 1, 2f, 1f, null, 0.2f);
            }
        }

        /// <summary>Somewhere round its shoulders as drawn (under the rook's battlements), and the way out from there.</summary>
        Vector3 RealShoulder(RagdollPawn by, out Vector3 at)
        {
            float k = GiantScaleOf(by);
            Vector3 way = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
            at = by.FeetPoint + Vector3.up * (0.82f * GiantBaseHeight(by) * k) + way * (0.3f * k);
            return way;
        }

        /// <summary>One thin layer of dust pushed out low over the floor, soon gone.</summary>
        void RealLowDust(Vector3 at, float radius, float size, int n, float density)
        {
            var dust = kit != null ? kit.realDust : null;
            if (dust == null || hush || n <= 0) return;
            SkillDust.Tint(ToneDust.main, ToneDust.deep, out var lit, out var shade, 0.75f);
            float floor = SkillDust.FloorY(at + Vector3.up * 0.2f), start = Random.Range(0f, 360f);
            if (float.IsNegativeInfinity(floor)) floor = at.y;
            for (int i = 0; i < n; i++)
            {
                Vector3 way = Quaternion.Euler(0f, start + (i + Random.Range(-0.25f, 0.25f)) * 360f / n, 0f) * Vector3.forward;
                float s = size * Random.Range(0.85f, 1.15f);
                dust.Emit(new Vector3(at.x, floor + s * 0.25f, at.z) + way * (radius * 0.35f), way * (radius * Random.Range(0.85f, 1.05f) * 3.6f), s, Random.Range(0.4f, 0.55f),
                          lit, shade, Random.Range(0.8f, 1.1f), 0.02f, density * Random.Range(0.85f, 1.15f), floor);
            }
        }

        /// <summary>Its strength come: it sets both feet down and the floor feels it.</summary>
        void RealStrongOn(RagdollPawn by)
        {
            Vector3 floor = FloorUnder(by);
            RealLowDust(floor, 1.15f, 0.24f, 12, 0.2f);
            RealChips(floor + Vector3.up * 0.06f, Vector3.up, FloorColor(floor), 8, 3f);
            SkSay("RkReady", S3Heard(floor));
            JyShake(floor, 0.1f);
            kit.Run(0.3f, (fx, d) =>
            {
                if (by == null) return false;
                float k = Mathf.Sin(Mathf.Clamp01(fx.age / 0.3f) * Mathf.PI);
                WantStretch(by, new Vector3(1f + 0.12f * k, 1f - 0.1f * k, 1f + 0.12f * k));   // (its weight, taken by the knees)
                return true;
            });
        }

        void RealHeavyStep(RagdollPawn by)
        {
            Vector3 floor = RealGround(by.FeetPoint + Vector3.up * 0.3f);
            RealLowDust(floor, 0.6f, 0.17f, 6, 0.17f);
            RealChips(floor + Vector3.up * 0.06f, Vector3.up, FloorColor(floor), 3, 2.4f);
            JyShake(floor, 0.035f);
        }

        /// <summary>While it is strong: two clean bands of air going round its body in its team's colour, one low and one high, leaning
        /// against each other. Growing, they wind up into their places from the floor.</summary>
        sealed class RealMight
        {
            readonly PawnRushSkillFx owner;
            readonly RagdollPawn by;
            readonly Kit.Strip[] air = new Kit.Strip[2];
            readonly float rise;
            float nextStreak = 0.6f;

            /// <param name="rise">still growing, for so long: the bands come up from the floor (0: they are in their places)</param>
            public RealMight(PawnRushSkillFx owner, Kit.Fx fx, RagdollPawn by, float rise = 0f)
            {
                this.owner = owner;
                this.by = by;
                this.rise = rise;
                Color main = Color.Lerp(Color.Lerp(owner.TonePaint(by), owner.ToneLine(by), 0.7f), Color.black, 0.16f);
                for (int i = 0; i < air.Length; i++) fx.strips.Add(air[i] = owner.WispStrip(main, owner.ToneLine(by), true, true));
            }

            public void Step(float age, float dt)
            {
                float k = owner.GiantScaleOf(by), up = rise > 0f ? Mathf.Clamp01(age / rise) : 1f, left = 1f - up;
                // (By the clock, so the strong ones go on from where the growing ones came to.)
                float turn = Mathf.Repeat(owner.Clock * 260f, 360f) - left * left * 220f;
                float tall = owner.GiantBaseHeight(by) * k, on = rise > 0f ? Mathf.Clamp01(up / 0.3f) : 1f;
                Vector3 feet = by.FeetPoint;
                for (int i = 0; i < air.Length; i++)
                {
                    float high = Mathf.Lerp(0.04f, i == 0 ? 0.3f : 0.62f, Kit.EaseOut(up)), way = turn + i * 180f;
                    Vector3 axis = Quaternion.AngleAxis(i == 0 ? 13f : -13f, Vector3.right) * Vector3.up;
                    Vector3 mid = Vector3.ProjectOnPlane(Quaternion.AngleAxis(way, Vector3.up) * Vector3.forward, axis).normalized;
                    owner.RealArc(air[i], feet + Vector3.up * (tall * high), mid, axis, (i == 0 ? 0.56f : 0.47f) * k, 115f, 0.1f * k, on * 0.85f, true);
                }
                if (rise > 0f || by.HorizontalSpeed <= 2f || age < nextStreak) return;
                nextStreak = age + 0.9f;
                var p = owner.TeamPaint(by, CmOrange);
                owner.RealStreak(by, p.main, owner.PaintCore(by) ?? p.light, 0.3f, 0.16f, 0.18f, 0.5f, true);
            }
        }

        /// <summary>One taken off its feet: a little of the floor comes up with it.</summary>
        void RealLifted(RagdollPawn by, RagdollPawn who)
        {
            Vector3 floor = FloorUnder(who);
            RealLowDust(floor, 0.6f, 0.17f, 6, 0.17f);
            RealChips(floor + Vector3.up * 0.06f, Vector3.up, FloorColor(floor), 5, 2.8f);
            HitStop(2f * Frame);
        }

        /// <summary>The square under the one its hands would take.</summary>
        void RealLiftCell(FloorMarks cells, RagdollPawn by, RagdollPawn who)
        {
            cells.taken = 1f;   // (it lies under nobody but an enemy it can lift)
            if (who == null || NoAim) cells.Hide(0);
            else cells.Draw(0, RealGround(who.FeetPoint + Vector3.up * 0.4f), FlatDir(by.Facing), 1f, 0.75f, 1f);
        }

        void RealThrown(RagdollPawn by, RagdollPawn who, Vector3 dir)
        {
            var p = TeamPaint(by, CmOrange);
            // (What shows the throw is the one clean streak behind it.)
            RealStreak(who, p.main, PaintCore(by) ?? p.light, 0.8f, 0.3f, 0.26f, 1f, true);
            dir = FlatDirOr(dir);
            Vector3 floor = FloorUnder(by);
            RealBurst(who.Hips.position, dir + Vector3.up * 0.35f, 5, 0.6f, 0.04f, Color.Lerp(ToneDust.light, ToneLight(by), 0.6f), 26f);
            RealLowDust(floor, 0.75f, 0.19f, 7, 0.18f);
            RealChips(floor + Vector3.up * 0.06f, Vector3.up, FloorColor(floor), 4, 2.8f);
            HitStop(3f * Frame);
            JyShake(floor, 0.07f);
        }

        void RealThrownDown(RagdollPawn who)
        {
            Vector3 floor = FloorUnder(who);
            RealLowDust(floor, 1.2f, 0.26f, 12, 0.22f);
            RealChips(floor + Vector3.up * 0.06f, Vector3.up, FloorColor(floor), 10, 3.4f);
            RealChips(floor + Vector3.up * 0.15f, Vector3.up, BodyColor(who), 6, 4f, 1.2f);
            JyShake(floor, 0.14f);
        }

        /// <summary>Its strength gone: one breath of steam off its shoulders.</summary>
        void RealStrongOut(RagdollPawn by)
        {
            for (int i = 0; i < 3; i++)
            {
                Vector3 off = RealShoulder(by, out Vector3 from);
                RealPuff(from, CmSteam, 1, 0.2f, 0.2f, 0.32f, 0.9f, off, 0.92f, 0.26f);
            }
        }

        // ---------------------------------------------------------------- 성벽 짓기

        void RealBuildFx(SkillFxEvent e, float lvl)
        {
            var by = e.by;
            switch (e.count)
            {
                case 0:
                {
                    if (by == null) return;
                    var look = new JyBuildLook { phase = 0 };
                    jyBuilds[by] = look;
                    SkSay("RkBuildStart", lvl);
                    RealBuildRun(by, look);
                    break;
                }
                case 1:
                {
                    SkSay("RkBrick", 1.4f * lvl, 0.85f);
                    var leg = JyWallAt(by, e.at);
                    if (leg != null) RealTower(RealGround(e.at + Vector3.up * 0.5f), FlatDirOr(e.dir), (Params != null ? Params.jyBuildSeconds : 5f) + 6f, false, by, leg);
                    break;
                }
                case 2:
                {
                    // Shut in: a red ring round it on the floor.
                    var who = e.target;
                    if (who == null) return;
                    SkSay("RkTrap", lvl);
                    var inlay = RealInlayMaterial();
                    if (inlay == null) return;
                    var (ring, ringR) = RealQuad("Shut in ring", inlay);
                    var block = new MaterialPropertyBlock();
                    var run = kit.Run(1.2f, (fx, d) =>
                    {
                        if (who == null) return false;
                        float outer = 0.6f * Mathf.Lerp(1.35f, 1f, Kit.EaseOut(Mathf.Clamp01(fx.age / 0.15f)));
                        RealInlay(ring, ringR, block, by, RealGround(who.FeetPoint + Vector3.up * 0.4f), Vector3.forward, outer, outer * 0.8f, 0.7f, 1f, 0f,
                                  (1f - Mathf.Clamp01((fx.age - 0.8f) / 0.4f)) * Mathf.Clamp01(fx.age / 0.06f));
                        return true;
                    });
                    run.end = () => { if (ring != null) Destroy(ring.gameObject); };
                    break;
                }
                default:
                {
                    if (by == null) return;
                    bool done = e.count == 3;
                    if (jyBuilds.TryGetValue(by, out var look)) look.phase = done ? 2 : 3;
                    Vector3 at = RealGround(e.at + Vector3.up * 0.5f);
                    if (done)
                    {
                        var last = JyWallAt(by, e.at);
                        if (last != null) RealTower(at, FlatDirOr(e.dir), Params != null ? Params.jyBuildSeconds : 5f, true, by, last);
                        SkSay("RkDone", lvl);
                    }
                    else SkSay("RkFail", lvl);
                    break;
                }
            }
        }

        void RealBuildRun(RagdollPawn by, JyBuildLook look)
        {
            var grey = JyGreyMaterial();
            bool threat = kit.Threat(by);
            var mesh = SkillMeshes.Piece(PieceKind.Rook);
            float size = mesh != null ? 1.7f / Mathf.Max(0.2f, mesh.bounds.size.y) : 1f;
            // Its double: the rook in its team's own paint, half there (red on the screens of the side it walls in), as it was.
            Color stuff = threat ? CmRed.main : TonePaint(by);
            var clone = new Kit.Prop(kit, mesh, RealPalette(Kit.A(stuff, 0.78f)), "Wall double", null, RealSpiritMaterial()) { inkWidth = 0f };
            var handle = RealSolid(kit.RoundBox(new Vector3(0.06f, 0.4f, 0.06f), 0.02f), new Color(0.46f, 0.29f, 0.15f), "Hammer handle");
            var head = RealMetal(kit.RoundBox(new Vector3(0.28f, 0.14f, 0.14f), 0.03f), new Color(0.42f, 0.42f, 0.44f), "Hammer head");
            Vector3 was = by.PlanPoint;
            float run = 0f, nextDust = 0f, nextBrick = 0.16f, brickNote = 0.92f;
            var f = kit.Run(40f, null);
            var cells = new FloorMarks(this, f, 3, by) { warns = true };
            f.props.Add(clone);
            f.props.Add(handle);
            f.props.Add(head);
            f.step = (fx, d) =>
            {
                if (by == null || look.phase >= 2 || !by.JyBuilding && fx.age > 0.5f)
                {
                    RealPuff(clone.t.position + Vector3.up * 0.7f, CmRock, 5, 0.6f, 0.4f, 0.5f, 0.3f, default, 0.85f, 0.46f);
                    return false;
                }
                // A grey stone rook sat down while its double runs, unless it may walk (PawnRushQueenRookFun.WallWalk).
                if (!PawnRushQueenRookFun.WallWalkOn)
                {
                    if (grey != null) WantGiant(by, 1f, 60f, grey);
                    WantStretch(by, new Vector3(1.08f, 0.86f, 1.08f));
                }
                Vector3 h = DrawnHead(by) + Vector3.up * (0.7f * GiantScaleOf(by));
                Quaternion tap = Quaternion.Euler(0f, fx.age * 60f, 25f * Mathf.Sin(fx.age * 8f));
                CmPlace(handle, h, tap, Vector3.one);
                CmPlace(head, h + tap * Vector3.up * 0.22f, tap, Vector3.one);
                Vector3 c = by.PlanPoint, dir = FlatDirOr(by.PlanDir);
                clone.colors = RealPalette(Kit.A(stuff, 0.78f * Mathf.Clamp01(fx.age / 0.15f)));
                CmPlace(clone, c, Quaternion.LookRotation(dir, Vector3.up) * Quaternion.Euler(0f, 0f, 6f * Mathf.Sin(fx.age * 5f)), Vector3.one * size);
                // The wall comes up behind it out of the floor: stone dust all along, every metre of it the floor breaks a little.
                Vector3 floor = RealGround(c - dir * 0.35f + Vector3.up * 0.8f), side = Vector3.Cross(Vector3.up, dir);
                float step = Flat(c - was).magnitude;
                run += step;
                // Brick set on brick all the way along, a little higher the longer the wall.
                if (step > 1e-4f && fx.age >= nextBrick)
                {
                    nextBrick = fx.age + 0.16f;
                    SkSay("RkBrick", S3Heard(floor), brickNote);
                    brickNote = Mathf.Min(1.25f, brickNote + 0.02f);
                }
                if (step > 1e-4f && fx.age >= nextDust)
                {
                    nextDust = fx.age + 0.09f;
                    RealPuff(floor + side * Random.Range(-0.4f, 0.4f) + Vector3.up * 0.1f, CmRock, 1, 0.5f, 0.42f, 0.5f, 0.3f, default, 0.85f, 0.46f);
                }
                if (step > 1e-4f && run >= 1f)
                {
                    run = 0f;
                    Color stone = FloorColor(floor);
                    for (int s = -1; s <= 1; s += 2) RealChips(floor + side * (0.35f * s) + Vector3.up * 0.05f, side * s + Vector3.up * 1.1f, stone, 6, 3f, 1.6f);
                }
                was = c;
                // (each found from the one before: up a ramp the third lies well over the first)
                Vector3 cell = c;
                for (int i = 0; i < 3; i++)
                {
                    cell = RealGround(cell + dir + Vector3.up * 0.8f);
                    Vector3 tilt = RealGround(cell + dir * 0.25f + Vector3.up * 0.4f) - RealGround(cell - dir * 0.25f + Vector3.up * 0.4f);
                    if (Mathf.Abs(tilt.y) > 0.45f) tilt.y = 0f;   // (an edge, not a slope)
                    cells.Draw(i, cell, dir, 0.72f, 0.6f - 0.1f * i, (1f - 0.25f * i) * Mathf.Clamp01(fx.age / 0.12f), 1f, Vector3.Cross(tilt, side).normalized);
                }
                return true;
            };
        }

        Material realSpiritMat;

        /// <summary>A piece half there: lit as it is, seen through by its palette's alpha.</summary>
        Material RealSpiritMaterial()
        {
            if (realSpiritMat != null) return realSpiritMat;
            realSpiritMat = LitMaterials.NewLit(Color.white, 0.35f);
            LitMaterials.MakeTransparent(realSpiritMat);
            realSpiritMat.hideFlags = HideFlags.HideAndDontSave;
            realSpiritMat.name = "Real spirit";
            return realSpiritMat;
        }

        Mesh realTowerMesh;

        /// <summary>A little keep a metre high (scaled up its height), a metre of its stone to a repeat: a round shaft drawn in
        /// a little, its head standing out over it, eight teeth.</summary>
        Mesh RealTowerMesh(float high)
        {
            if (realTowerMesh != null) return realTowerMesh;
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var tri = new List<int>();
            const int N = 32;
            float cap = high - 0.42f;
            // (its radius, its height)
            var profile = new[]
            {
                new Vector2(0.66f, 0f), new Vector2(0.64f, 0.18f), new Vector2(0.58f, 0.2f), new Vector2(0.55f, cap - 0.12f), new Vector2(0.71f, cap), new Vector2(0.71f, high - 0.16f),
                new Vector2(0.56f, high - 0.16f), new Vector2(0.55f, high - 0.3f), new Vector2(0f, high - 0.3f),
            };
            for (int p = 0; p + 1 < profile.Length; p++)
            {
                int start = v.Count;
                for (int e = 0; e < 2; e++)
                    for (int i = 0; i <= N; i++)
                    {
                        float a = i * Mathf.PI * 2f / N;
                        var q = profile[p + e];
                        v.Add(new Vector3(Mathf.Cos(a) * q.x, q.y, Mathf.Sin(a) * q.x));
                        bool level = Mathf.Abs(profile[p].y - profile[p + 1].y) < 0.03f || q.x < 0.1f;
                        uv.Add(level ? new Vector2(Mathf.Cos(a) * q.x, Mathf.Sin(a) * q.x) : new Vector2(i * 4f / N, q.y));
                    }
                for (int i = 0; i < N; i++)
                {
                    int a = start + i, b = start + N + 1 + i;
                    tri.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            }
            for (int m = 0; m < 8; m++)
            {
                Quaternion turn = Quaternion.Euler(0f, m * 45f, 0f);
                Vector3 c = new Vector3(0f, high - 0.08f, 0.635f), half = new Vector3(0.14f, 0.09f, 0.08f);
                foreach (var n in new[] { Vector3.forward, Vector3.back, Vector3.left, Vector3.right, Vector3.up })
                {
                    Vector3 up = n == Vector3.up ? Vector3.forward : Vector3.up, side = Vector3.Cross(up, n);
                    int s = v.Count;
                    for (int k = 0; k < 4; k++)
                    {
                        float x = k == 1 || k == 2 ? 1f : -1f, y = k >= 2 ? 1f : -1f;
                        Vector3 at = c + Vector3.Scale(n + side * x + up * y, half);
                        v.Add(turn * at);
                        uv.Add(new Vector2(x * 0.14f + m * 0.3f, y * 0.09f + 0.5f));
                    }
                    tri.AddRange(new[] { s, s + 1, s + 2, s, s + 2, s + 3 });
                }
            }
            realTowerMesh = new Mesh { name = "Real tower", hideFlags = HideFlags.HideAndDontSave };
            realTowerMesh.SetVertices(v);
            realTowerMesh.SetUVs(0, uv);
            realTowerMesh.SetTriangles(tri, 0);
            realTowerMesh.RecalculateNormals();
            realTowerMesh.RecalculateBounds();
            return realTowerMesh;
        }

        Material realClothMat;

        Material RealClothMaterial()
        {
            if (realClothMat != null) return realClothMat;
            realClothMat = LitMaterials.NewLit(Color.white, 0.12f);
            realClothMat.SetFloat("_Cull", 0f);
            realClothMat.hideFlags = HideFlags.HideAndDontSave;
            realClothMat.name = "Real cloth";
            return realClothMat;
        }

        /// <summary>JyTowerFx's corner tower and flag tower for real: the same place, time and falling with its wall.</summary>
        void RealTower(Vector3 at, Vector3 dir, float seconds, bool flag, RagdollPawn by, PawnRushKitWall wall)
        {
            bool black = by != null && by.Team == Teams.Black;
            bool ours = Viewer != null && by != null && by.Team != Teams.None && Viewer.Team == by.Team;
            float high = (Params != null ? Params.jyWallHigh : 2f) + 0.6f, drop = TowerFoot(wall, ref at);
            var keep = new Kit.Prop(kit, RealTowerMesh(high), RealPalette(Color.white), "Real tower", null, PawnRushRealStone.Wall(black, false)) { inkWidth = 0f };
            var pole = new Kit.Prop(kit, kit.RoundBox(new Vector3(0.045f, 1.15f, 0.045f), 0.02f), RealPalette(black ? new Color(0.8f, 0.58f, 0.24f) : new Color(0.72f, 0.74f, 0.77f)), "Flag pole", null, RealMetalMaterial()) { inkWidth = 0f };
            // The flag: a real cloth, a swallow's tail, waves running down it from the pole.
            const int Long = 12, Tall = 4;
            var sheet = new Mesh { name = "Real flag", hideFlags = HideFlags.HideAndDontSave };
            sheet.MarkDynamic();
            var verts = new Vector3[(Long + 1) * (Tall + 1)];
            var tri = new List<int>();
            for (int x = 0; x < Long; x++)
                for (int y = 0; y < Tall; y++)
                {
                    int a = x * (Tall + 1) + y, b = a + Tall + 1;
                    tri.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
                }
            sheet.vertices = verts;
            sheet.SetTriangles(tri, 0);
            var cloth = new Kit.Prop(kit, sheet, RealPalette(black ? new Color(0.09f, 0.075f, 0.07f) : new Color(0.9f, 0.86f, 0.77f)), "Real flag", null, RealClothMaterial()) { inkWidth = 0f };
            var hem = LightStrip(ToneLine(by));
            bool foe = PawnRushKitWall.ViewerTeam >= 0 && !ours;
            var (ring, ringR) = RealQuad("Tower foot", foe ? RealInlayMaterial() : null);
            var block = new MaterialPropertyBlock();
            var edge = new List<Vector3>(Long + 1);
            bool tied = wall != null, broke = false;
            RealThud(at, 1.2f, 5, 0.34f, 6);
            RealPuff(at + Vector3.up * 0.3f, CmRock, 3, 0.8f, 0.42f, 0.5f, 0.4f, default, 0.85f, 0.46f);
            var f = kit.Run(seconds + 0.4f, (fx, d) =>
            {
                if (tied && (wall == null || !wall.Standing))
                {
                    tied = false;
                    seconds = Mathf.Min(seconds, fx.age);
                }
                if (fx.age > seconds + 0.4f) return false;
                float rise = Kit.EaseOut(Mathf.Clamp01(fx.age / 0.22f)), fall = Mathf.Clamp01((fx.age - seconds) / 0.35f);
                if (fall > 0f && !broke)
                {
                    broke = true;
                    Color stone = PawnRushRealStone.Chip(black);
                    RealChips(at + Vector3.up * (high * 0.8f), Vector3.up * 0.4f, stone, 9, 2.6f, 7f);
                    RealChips(at + Vector3.up * (high * 0.4f), Vector3.up * 0.6f, stone, 14, 3f, 3f);
                    for (int i = 0; i < 3; i++) RealPuff(at + Vector3.up * (0.3f + 0.7f * i), CmRock, 2, 0.8f, 0.46f, 0.55f, 0.35f, default, 0.85f, 0.46f);
                }
                float k = Mathf.Max(0.01f, rise * (1f - fall * fall));
                keep.t.SetPositionAndRotation(at + Vector3.down * drop, Quaternion.LookRotation(dir, Vector3.up));
                keep.t.localScale = new Vector3(1f, k * (high + drop) / high, 1f);
                keep.Apply();
                if (foe && ringR.sharedMaterial != null) RealInlay(ring, ringR, block, by, at, Vector3.forward, 0.9f, 0.72f, 0.5f, 1f, 0f, rise * (1f - fall));
                if (!flag)
                {
                    pole.Show(false);
                    cloth.Show(false);
                    return true;
                }
                float up = Mathf.Max(0.02f, Kit.EaseOut(Mathf.Clamp01((fx.age - 0.12f) / 0.2f)) * (1f - fall)), top = (high + drop) * k - drop;
                pole.t.SetPositionAndRotation(at + Vector3.up * (top - 0.3f + 0.575f * up), Quaternion.identity);
                pole.t.localScale = new Vector3(1f, up, 1f);
                pole.Apply();
                // It hangs off the pole down the wind, square to the wall.
                Vector3 way = Vector3.Cross(Vector3.up, dir), out2 = dir;
                Vector3 root0 = at + Vector3.up * (top - 0.3f + 1.12f * up);
                const float Wide = 0.78f, High = 0.42f;
                edge.Clear();
                for (int x = 0; x <= Long; x++)
                {
                    float u = x / (float)Long;
                    float wave = Mathf.Sin(u * 7.5f - fx.age * 7f) * 0.085f * Mathf.Sqrt(u) + Mathf.Sin(u * 13f - fx.age * 11f) * 0.025f * u;
                    for (int y = 0; y <= Tall; y++)
                    {
                        float w = y / (float)Tall, tail = 1f - 0.22f * Mathf.Clamp01((u - 0.6f) / 0.4f) * (1f - Mathf.Abs(w - 0.5f) * 2f);
                        verts[x * (Tall + 1) + y] = way * (Wide * u * tail * up) + out2 * wave
                                                    + Vector3.down * ((High * w * (1f - 0.12f * u) + 0.1f * u * u + 0.02f * Mathf.Sin(u * 9f - fx.age * 8f + w * 2f)) * up);
                    }
                    edge.Add(root0 + verts[x * (Tall + 1) + Tall]);
                }
                sheet.vertices = verts;
                sheet.RecalculateNormals();
                sheet.RecalculateBounds();
                cloth.t.SetPositionAndRotation(root0, Quaternion.identity);
                cloth.t.localScale = Vector3.one;
                cloth.Apply();
                hem.Build(edge, i => 0.035f * up, kit.Eye);
                hem.taper = 0f;
                hem.opacity = 0.95f;
                hem.Apply();
                return true;
            });
            f.props.Add(keep);
            f.props.Add(pole);
            f.props.Add(cloth);
            f.strips.Add(hem);
            f.end = () =>
            {
                if (sheet != null) Destroy(sheet);
                if (ring != null) Destroy(ring.gameObject);
            };
        }

        /// <summary>A wall coming down: its stone broken off along its length, big pieces and small, in its dust.</summary>
        void RealCrumble(PawnRushKitWall w, Vector3 a, Vector3 b)
        {
            float len = Flat(b - a).magnitude;
            SkSay("RkCrumble", S3Heard(a));
            Color stone = PawnRushRealStone.Chip(w.Owner != null && w.Owner.Team == Teams.Black);
            Vector3 along = FlatDirOr(b - a), side = Vector3.Cross(Vector3.up, along);
            int n = Mathf.Clamp(Mathf.CeilToInt(len / 1.2f), 1, 9);
            for (int i = 0; i <= n; i++)
            {
                Vector3 at = w.LinePoint(1f - i / (float)n);
                float s = (i & 1) == 0 ? 1f : -1f;
                RealChips(at + Vector3.up * Random.Range(0.8f, 1.7f), side * s + Vector3.up * 0.7f, stone, 3, 2.8f, 8f);
                RealChips(at + Vector3.up * 0.6f, Vector3.up, stone, 5, 2.6f, 2.6f);
                RealPuff(at + Vector3.up * 0.6f, CmRock, 2, 0.7f, 0.46f, 0.55f, 0.35f, default, 0.85f, 0.46f);
            }
        }
    }
}
