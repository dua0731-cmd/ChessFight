using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1260: the rook's build mode on every screen, from RookBlocks' lists alone (no moments of its own): stone blocks in a small
    /// square-pixelled stone of our own (limestone for the white team, basalt for the black, a rook cut into each face), the one in the
    /// builder's hand, on its player's screen the grid and the cell it looks at; a falling one's shade; and the shape an enemy leaves in the floor
    /// under one - cut from the body itself as it lies there. All sounds made in code.
    /// </summary>
    public sealed partial class PawnRushSkillFx
    {
        // ---------------------------------------------------------------- the stone

        const int RbPixels = 16;
        static Mesh rbCube, rbEdges, rbSheet, rbWallLines, rbRoofLines;
        static readonly Material[] rbStone = new Material[8];   // (white's four stages of wear, then black's)
        static Material rbPaint;
        static MaterialPropertyBlock rbBlock;
        static readonly int RbColour = Shader.PropertyToID("_Color");   // (Skill Flat's, and the sprite shader's it falls back on)

        // The rook on a face, eight pixels wide.
        static readonly string[] RbRook = { "##.##.##", "########", ".######.", "..####..", "..####..", ".######.", "########", "########" };
        // The cracks: where each stage's run (pixels).
        static readonly int[][] RbCracks =
        {
            new[] { 7, 15, 7, 14, 6, 13, 6, 12, 7, 11, 8, 10, 12, 15, 11, 14, 11, 13 },
            new[] { 8, 9, 9, 8, 10, 7, 10, 6, 9, 5, 5, 11, 4, 10, 3, 10, 2, 9, 1, 9, 12, 12, 13, 11, 14, 11 },
            new[] { 8, 4, 8, 3, 7, 2, 7, 1, 7, 0, 11, 6, 12, 5, 13, 5, 14, 4, 15, 3, 3, 8, 4, 7, 4, 6, 3, 5, 2, 4, 2, 3, 1, 2, 10, 9, 11, 9, 12, 9, 5, 6, 6, 5 },
        };

        static Material RbStoneMaterial(bool black, int stage)
        {
            int k = (black ? 4 : 0) + Mathf.Clamp(stage, 0, 3);
            if (rbStone[k] != null) return rbStone[k];
            var tex = new Texture2D(RbPixels, RbPixels, TextureFormat.RGBA32, true) { name = "Rook block", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, anisoLevel = 0 };
            Color stone = black ? new Color(0.34f, 0.325f, 0.36f) : new Color(0.83f, 0.78f, 0.69f);
            var px = new Color[RbPixels * RbPixels];
            var dice = new System.Random(black ? 7 : 3);
            for (int y = 0; y < RbPixels; y++)
                for (int x = 0; x < RbPixels; x++)
                {
                    // Speckled in squares of two, a pixel here and there.
                    float v = 1f + (((x / 2 * 7 + y / 2 * 13) * 31 % 11) / 11f - 0.5f) * 0.09f + (float)(dice.NextDouble() - 0.5) * 0.08f;
                    if (dice.NextDouble() < 0.05) v -= 0.12f;
                    if (y == 15 || x == 0) v += black ? 0.34f : 0.14f;
                    if (y == 0 || x == 15) v -= black ? 0.34f : 0.3f;
                    if (y == 14 && x > 0 && x < 15 || x == 1 && y > 0 && y < 15) v += black ? 0.1f : 0.04f;
                    int rx = x - 4, ry = 11 - y;
                    bool cut = rx >= 0 && rx < 8 && ry >= 0 && ry < 8 && RbRook[ry][rx] == '#';
                    bool lit = rx >= 1 && rx < 9 && ry >= 1 && ry < 9 && RbRook[ry - 1][rx - 1] == '#' && !cut;
                    if (cut) v -= black ? 0.26f : 0.2f;
                    else if (lit) v += black ? 0.2f : 0.09f;
                    px[y * RbPixels + x] = new Color(stone.r * v, stone.g * v, stone.b * v, 1f);
                }
            for (int s = 0; s < stage && s < RbCracks.Length; s++)
                for (int i = 0; i + 1 < RbCracks[s].Length; i += 2)
                {
                    int at = RbCracks[s][i + 1] * RbPixels + RbCracks[s][i];
                    px[at] *= black ? 0.32f : 0.42f;
                    px[at].a = 1f;
                }
            tex.SetPixels(px);
            tex.Apply(true, false);
            var m = LitMaterials.NewLit(Color.white, 0.12f);
            m.name = "Rook block " + (black ? "basalt " : "limestone ") + stage;
            m.hideFlags = HideFlags.HideAndDontSave;
            m.SetTexture("_BaseMap", tex);
            m.EnableKeyword("_EMISSION");
            m.SetTexture("_EmissionMap", tex);
            m.SetColor("_EmissionColor", Color.white * (black ? 0.2f : 0.1f));
            return rbStone[k] = m;
        }

        /// <summary>The picture of a whole one (the builder's own screen shows the one in its hand).</summary>
        public static Texture RookStone(bool black) => RbStoneMaterial(black, 0).GetTexture("_BaseMap");

        /// <summary>One metre across, the whole picture on each face.</summary>
        static Mesh RbCube()
        {
            if (rbCube != null) return rbCube;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            foreach (var face in new[] { Vector3.up, Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back })
            {
                Vector3 up = Mathf.Abs(face.y) > 0.5f ? Vector3.forward : Vector3.up, side = Vector3.Cross(up, face);
                int i = v.Count;
                for (int k = 0; k < 4; k++)
                {
                    float a = k == 0 || k == 3 ? -0.5f : 0.5f, b = k < 2 ? -0.5f : 0.5f;
                    v.Add(face * 0.5f + side * a + up * b);
                    n.Add(face);
                    uv.Add(new Vector2(a + 0.5f, b + 0.5f));
                }
                bool turn = Vector3.Dot(Vector3.Cross(v[i + 1] - v[i], v[i + 2] - v[i]), face) < 0f;
                t.AddRange(turn ? new[] { i, i + 2, i + 1, i, i + 3, i + 2 } : new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            rbCube = new Mesh { name = "Rook block", hideFlags = HideFlags.HideAndDontSave };
            rbCube.SetVertices(v);
            rbCube.SetNormals(n);
            rbCube.SetUVs(0, uv);
            rbCube.SetTriangles(t, 0);
            rbCube.RecalculateBounds();
            return rbCube;
        }

        /// <summary>A cube's twelve edges as thin bars.</summary>
        static Mesh RbEdges()
        {
            if (rbEdges != null) return rbEdges;
            const float w = 0.02f;
            var bars = new List<CombineInstance>();
            for (int axis = 0; axis < 3; axis++)
                for (int k = 0; k < 4; k++)
                {
                    float a = (k & 1) == 0 ? -0.5f : 0.5f, b = (k & 2) == 0 ? -0.5f : 0.5f;
                    Vector3 at = axis == 0 ? new Vector3(0f, a, b) : axis == 1 ? new Vector3(a, 0f, b) : new Vector3(a, b, 0f);
                    Vector3 size = axis == 0 ? new Vector3(1f + w, w, w) : axis == 1 ? new Vector3(w, 1f + w, w) : new Vector3(w, w, 1f + w);
                    bars.Add(new CombineInstance { mesh = RbCube(), transform = Matrix4x4.TRS(at, Quaternion.identity, size) });
                }
            rbEdges = new Mesh { name = "Rook block edges", hideFlags = HideFlags.HideAndDontSave };
            rbEdges.CombineMeshes(bars.ToArray(), true, true);
            return rbEdges;
        }

        static Mesh RbSheet()
        {
            if (rbSheet != null) return rbSheet;
            rbSheet = new Mesh { name = "Rook block shade", hideFlags = HideFlags.HideAndDontSave };
            rbSheet.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f) };
            rbSheet.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
            rbSheet.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            rbSheet.colors = new[] { Color.white, Color.white, Color.white, Color.white };
            rbSheet.RecalculateBounds();
            return rbSheet;
        }

        /// <summary>The grid's lines, a cell one across, in x and y: so many columns to either side of the middle one, the rows from
        /// <paramref name="low"/> to <paramref name="high"/>; fainter to the sides (and, a roof, towards the rook).</summary>
        static Mesh RbLines(int beside, int low, int high, bool roof)
        {
            const float w = 0.011f;
            var v = new List<Vector3>();
            var c = new List<Color>();
            var t = new List<int>();
            float side = beside + 0.5f;
            Color At(float x, float y) => new Color(1f, 1f, 1f, Mathf.Clamp01(1f - Mathf.Abs(x) / side) * (roof ? Mathf.Clamp01(1f - y / high) : y < 0f ? 0.5f : 1f));
            void Line(Vector2 a, Vector2 b)
            {
                Vector2 off = a.x == b.x ? new Vector2(w, 0f) : new Vector2(0f, w);
                int i = v.Count;
                v.AddRange(new Vector3[] { a - off, a + off, b + off, b - off });
                c.AddRange(new[] { At(a.x, a.y), At(a.x, a.y), At(b.x, b.y), At(b.x, b.y) });
                t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3, i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            for (int y = low; y <= high; y++)
                for (int x = 0; x < beside * 2 + 1; x++) Line(new Vector2(x - side, y), new Vector2(x + 1 - side, y));
            for (int x = 0; x <= beside * 2 + 1; x++)
                for (int y = low; y < high; y++) Line(new Vector2(x - side, y), new Vector2(x - side, y + 1));
            var mesh = new Mesh { name = "Rook build grid", hideFlags = HideFlags.HideAndDontSave };
            mesh.SetVertices(v);
            mesh.SetColors(c);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Plain see-through colour (Skill Flat is in every build whole).</summary>
        static Material RbPaint()
        {
            if (rbPaint == null) rbPaint = new Material(SkillMarks.FlatShader) { name = "Rook build paint", hideFlags = HideFlags.HideAndDontSave };
            return rbPaint;
        }

        sealed class RbPart
        {
            public Transform t;
            public MeshRenderer r;
            public void Show(bool on)
            {
                if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on);
            }
            public void Paint(Color c)
            {
                if (rbBlock == null) rbBlock = new MaterialPropertyBlock();
                rbBlock.Clear();
                rbBlock.SetColor(RbColour, c);
                r.SetPropertyBlock(rbBlock);
            }
            public void Put(Vector3 at, float size)
            {
                t.position = at;
                t.localScale = Vector3.one * size;
            }
        }

        RbPart RbMade(Mesh mesh, Material m, string name, bool shadow)
        {
            var go = new GameObject(name);
            go.transform.SetParent(rbRoot, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = shadow ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = shadow;
            return new RbPart { t = go.transform, r = r };
        }

        // ---------------------------------------------------------------- every frame

        sealed class RbLook
        {
            public RookBlock b;
            public RbPart cube, shade;
            public float age;
            public int stage = -1;
        }

        sealed class RbHand
        {
            public RagdollPawn who;
            public RbPart cube;
            public int blocks;
            public float swing = 1f, seen;
        }

        Transform rbRoot;
        bool rbListens;
        float rbWait;
        readonly List<RbLook> rbLooks = new List<RbLook>();
        readonly List<RbHand> rbHands = new List<RbHand>();
        readonly List<RbStamp> rbStamps = new List<RbStamp>();
        RbPart rbGhost, rbGhostEdge, rbWall, rbRoof, rbFloor, rbSpot;
        float rbPitch, rbPlacedAt = -10f, rbDenied = -10f;
        // How many have shaken, come down, gone to bits within the same blink (one sound for each of twenty would be a crash).
        readonly float[] rbManyAt = { -10f, -10f, -10f };
        readonly int[] rbMany = new int[3];

        int RbAtOnce(int what)
        {
            if (Clock - rbManyAt[what] > 0.09f) rbMany[what] = 0;
            rbManyAt[what] = Clock;
            return rbMany[what]++;
        }

        void RookBuildFrame(float dt)
        {
            RookBlocks.Eye = ViewCamera;
            if (kit == null || root == null) return;
            if (!rbListens)
            {
                rbListens = true;
                RookBlocks.Happened += RookHappened;
            }
            if ((rbWait -= dt) <= 0f)
            {
                rbWait = 1f;
                foreach (var p in RagdollPawn.All)
                    if (p != null && p.HasSkill(PawnRushSkillIds.RookBuild))
                    {
                        // (Its stones and sounds are made while everybody still stands about.)
                        RbSoundsWarm();
                        RbStoneMaterial(p.Team == ChessFight.Gameplay.Teams.Black, 0);
                        rbWait = 1e9f;
                        break;
                    }
            }
            if (rbRoot == null)
            {
                if (RookBlocks.All.Count == 0 && RookBlocks.Prints.Count == 0 && !RbAnyBuilder()) return;
                rbRoot = new GameObject("Rook build").transform;
                rbRoot.SetParent(root, false);
            }
            foreach (var b in RookBlocks.All)
            {
                if (b.look != null) continue;
                var look = new RbLook { b = b, cube = RbMade(RbCube(), RbStoneMaterial(b.black, 0), "Rook block", true), stage = 0, age = b.age < 0.7f ? 0f : 1f };
                b.look = look;
                rbLooks.Add(look);
            }
            for (int i = rbLooks.Count - 1; i >= 0; i--) if (!RbBlockStep(rbLooks[i], dt)) rbLooks.RemoveAt(i);
            RbHandsStep(dt);
            RbLookingStep();
            foreach (var p in RookBlocks.Prints)
            {
                if (p.look != null || p.who == null) continue;
                var s = new RbStamp { p = p, who = p.who, at = p.at, late = p.age > 1f };
                p.look = s;
                rbStamps.Add(s);
            }
            for (int i = rbStamps.Count - 1; i >= 0; i--)
                if (!RbStampStep(rbStamps[i], dt))
                {
                    RbPressEnd(ref rbStamps[i].press);
                    rbStamps[i].End();
                    rbStamps.RemoveAt(i);
                }
        }

        static bool RbAnyBuilder()
        {
            foreach (var p in RagdollPawn.All) if (p != null && p.RookBuilding) return true;
            return false;
        }

        bool RbBlockStep(RbLook l, float dt)
        {
            var b = l.b;
            if (b.go == null)
            {
                if (l.cube.t != null) Destroy(l.cube.t.gameObject);
                if (l.shade != null) Destroy(l.shade.t.gameObject);
                return false;
            }
            l.age += dt;
            int stage = RookBlocks.Stage(b.Worn);
            if (stage != l.stage)
            {
                l.stage = stage;
                l.cube.r.sharedMaterial = RbStoneMaterial(b.black, stage);
            }
            // Put down with a small pop, shaking as it is about to fall, to go, or leant on.
            float grow = l.age < 0.06f ? Mathf.Lerp(0.72f, 1.07f, l.age / 0.06f) : l.age < 0.13f ? Mathf.Lerp(1.07f, 1f, (l.age - 0.06f) / 0.07f) : 1f;
            float shake = b.state == RookBlock.Shakes || b.state == RookBlock.Stands && Time.time < b.askedUntil ? 0.02f : b.state == RookBlock.Stands ? 0.013f * Mathf.Max(b.crack, Mathf.Clamp01(b.Worn * 1.4f - 0.4f)) : 0f;
            Vector3 off = shake > 0f ? new Vector3(Mathf.Sin(Clock * 71f + b.x), Mathf.Sin(Clock * 59f + b.z) * 0.5f, Mathf.Sin(Clock * 83f + b.uid)) * shake : Vector3.zero;
            l.cube.Put(b.Centre + off, RookBlocks.S * grow * (l.age < 0.13f ? 1f : 0.9985f));
            // Where it is going to come down.
            bool falls = b.state != RookBlock.Stands;
            if (falls && RookBlocks.FloorAt(b.x, b.z, b.y + 0.1f, 30f, true, out float floor, b))
            {
                if (l.shade == null) l.shade = RbMade(RbSheet(), RbPaint(), "Rook block shade", false);
                l.shade.Show(true);
                float near = Mathf.Clamp01(1f - (b.y - floor) / 6f);
                l.shade.Put(new Vector3(b.Centre.x, floor + 0.02f, b.Centre.z), RookBlocks.S * Mathf.Lerp(1.5f, 1.12f, near));
                l.shade.Paint(new Color(0.05f, 0.03f, 0.03f, Mathf.Lerp(0.3f, 0.6f, near)));
            }
            else if (l.shade != null) l.shade.Show(false);
            return true;
        }

        void RookHappened(RookMoment what, RookBlock b)
        {
            if (this == null || kit == null)
            {
                RookBlocks.Happened -= RookHappened;
                return;
            }
            Vector3 c = b.Centre, foot = new Vector3(c.x, b.y, c.z);
            switch (what)
            {
                case RookMoment.Placed:
                    // Quickly one after another each a little higher.
                    rbPitch = Clock - rbPlacedAt < 0.45f ? Mathf.Min(rbPitch + 0.025f, 0.22f) : 0f;
                    rbPlacedAt = Clock;
                    RbSound(RbSnd.Place, c, 0.9f, (b.black ? 0.86f : 0.91f) + rbPitch + Random.Range(-0.03f, 0.03f), 26f);
                    if (RookBlocks.FloorAt(b.x, b.z, b.y + 0.2f, 0.27f, true, out _, b)) RealPuff(foot, ToneDust, 3, 0.4f, 0.24f, 0.25f, 0.1f);
                    break;
                case RookMoment.Shakes:
                    if (RbAtOnce(0) < 2) RbSound(RbSnd.Loose, c, 0.7f, 0.8f, 26f);
                    RealChips(foot, Vector3.down, PawnRushRealStone.Chip(b.black), 1, 0.8f, 0.9f);
                    break;
                case RookMoment.Landed:
                {
                    int n = RbAtOnce(1);
                    if (n < 3) RbSound(RbSnd.Thud, foot, 1f - 0.2f * n, Random.Range(0.8f, 0.92f), 38f);
                    else if (n == 3) RbSound(RbSnd.Break, foot, 0.9f, 0.6f, 38f);
                    RealThud(foot, 1f, n < 5 ? 3 : 1, 0.34f, n < 5 ? 6 : 2);
                    JyShake(foot, Mathf.Min(0.3f, 0.15f + 0.02f * n));
                    break;
                }
                case RookMoment.Broken:
                {
                    int n = RbAtOnce(2);
                    if (n < 3) RbSound(RbSnd.Break, c, 0.85f - 0.2f * n, Random.Range(0.82f, 0.95f), 30f);
                    for (int i = 0; i < (n < 4 ? 5 : 2); i++) RealChips(c + Random.insideUnitSphere * 0.42f, Random.insideUnitSphere + Vector3.up * 0.7f, PawnRushRealStone.Chip(b.black), 3, 2.8f, 4.2f);
                    RealPuff(c, ToneDust, n < 4 ? 4 : 2, 0.55f, 0.6f, 0.4f, 0.3f);
                    break;
                }
            }
        }

        // ---------------------------------------------------------------- the builder's hand, and what its player looks at

        void RbHandsStep(float dt)
        {
            foreach (var p in RagdollPawn.All)
            {
                if (p == null || p.bodies == null || !p.RookBuilding) continue;
                RbHand h = null;
                foreach (var each in rbHands) if (each.who == p) { h = each; break; }
                if (h == null)
                {
                    rbHands.Add(h = new RbHand { who = p, blocks = p.RookBuildBlocks, cube = RbMade(RbCube(), RbStoneMaterial(p.Team == ChessFight.Gameplay.Teams.Black, 0), "Rook block in hand", true) });
                    RbSound(RbSnd.On, p.Hips.position, 0.7f, 1f, 24f);
                }
                h.seen = Clock;
            }
            for (int i = rbHands.Count - 1; i >= 0; i--)
            {
                var h = rbHands[i];
                if (h.who == null || Clock - h.seen > 0.25f)
                {
                    if (h.who != null) RbSound(RbSnd.Off, h.who.Hips.position, 0.6f, 1f, 24f);
                    if (h.cube.t != null) Destroy(h.cube.t.gameObject);
                    rbHands.RemoveAt(i);
                    continue;
                }
                int left = h.who.RookBuildBlocks;
                if (left < h.blocks) h.swing = 0f;
                h.blocks = left;
                h.swing = Mathf.Min(1f, h.swing + dt / 0.2f);
                h.cube.Show(left > 0);
                var hand = h.who.bodies[(int)BodyId.HandR].transform;
                Vector3 ahead = h.who.Facing;
                float push = Mathf.Sin(h.swing * Mathf.PI);
                h.cube.t.SetPositionAndRotation(hand.position + ahead * (0.13f + 0.16f * push) + Vector3.up * (0.06f - 0.05f * push), Quaternion.LookRotation(ahead, Vector3.up) * Quaternion.Euler(12f + 50f * push, 28f, 0f));
                h.cube.t.localScale = Vector3.one * (0.26f * (h.swing < 0.5f ? 0.55f + 0.9f * h.swing : 1f));
            }
        }

        static readonly Color RbFine = new Color(1f, 1f, 1f, 0.2f), RbFineEdge = new Color(1f, 1f, 1f, 0.95f), RbNo = new Color(1f, 0.2f, 0.16f, 0.05f), RbNoEdge = new Color(1f, 0.25f, 0.2f, 0.6f),
                              RbLine = new Color(0.78f, 0.93f, 1f, 0.6f);

        void RbLookingStep()
        {
            var me = Viewer;
            bool here = me != null && me.RookBuilding && !NoGui;
            var grid = here ? me.RookLattice : default;
            if (!here || !grid.on)
            {
                if (rbGhost != null) foreach (var p in new[] { rbGhost, rbGhostEdge, rbWall, rbRoof, rbFloor, rbSpot }) p.Show(false);
                return;
            }
            if (rbGhost == null)
            {
                if (rbWallLines == null) rbWallLines = RbLines(4, -1, RookBuildFeel.GridRoof, false);
                if (rbRoofLines == null) rbRoofLines = RbLines(4, 0, 4, true);
                rbGhost = RbMade(RbCube(), RbPaint(), "Rook build cell", false);
                rbGhostEdge = RbMade(RbEdges(), RbPaint(), "Rook build cell edge", false);
                rbWall = RbMade(rbWallLines, RbPaint(), "Rook build grid wall", false);
                rbRoof = RbMade(rbRoofLines, RbPaint(), "Rook build grid roof", false);
                rbFloor = RbMade(rbRoofLines, RbPaint(), "Rook build grid floor", false);
                rbSpot = RbMade(RbSheet(), RbPaint(), "Rook build spot", false);
            }
            const float S = RookBlocks.S;
            var aim = me.RookLooks;
            bool fine = aim.why == RookBlocks.Why.Fine, cell = aim.on && me.RookBuildBlocks > 0 && aim.why != RookBlocks.Why.Taken;

            // The grid: its wall before the rook, its roof from there back over the rook's head.
            Vector3 out_ = grid.axis == 0 ? new Vector3(grid.side, 0f, 0f) : new Vector3(0f, 0f, grid.side), hips = me.Hips.position;
            float along = aim.on ? (grid.axis == 0 ? aim.z : aim.x) : RookBlocks.CellOf(grid.axis == 0 ? hips.z : hips.x);
            float mid = (along + 0.5f) * S, wall = grid.WallAt;
            Vector3 foot = grid.axis == 0 ? new Vector3(wall, grid.foot, mid) : new Vector3(mid, grid.foot, wall);
            var line = RbLine;
            line.a *= me.RookBuildBlocks > 0 ? 1f : 0.4f;
            rbWall.Show(true);
            rbWall.t.SetPositionAndRotation(foot - out_ * 0.012f, Quaternion.LookRotation(out_, Vector3.up));
            rbWall.t.localScale = Vector3.one * S;
            rbWall.Paint(line);
            rbRoof.Show(true);
            rbRoof.t.SetPositionAndRotation(foot + out_ * S + Vector3.up * (grid.roof * S - 0.012f), Quaternion.LookRotation(Vector3.up, -out_));
            rbRoof.t.localScale = Vector3.one * S;
            rbRoof.Paint(line);
            // (Over a drop the floor goes on.)
            rbFloor.Show(aim.on && aim.bridge);
            rbFloor.t.SetPositionAndRotation(foot + out_ * S + Vector3.up * 0.012f, rbRoof.t.rotation);
            rbFloor.t.localScale = Vector3.one * S;
            rbFloor.Paint(line);

            // The cell looked at, and where it would come down.
            Vector3 c = RookBlocks.CentreOf(aim.x, aim.y, aim.z);
            rbGhost.Show(cell);
            rbGhostEdge.Show(cell);
            rbGhost.Put(c, S * 0.985f);
            rbGhostEdge.Put(c, S);
            rbGhost.Paint(fine ? RbFine : RbNo);
            rbGhostEdge.Paint(fine ? RbFineEdge : RbNoEdge);
            float floor = 0f;
            bool hangs = cell && fine && RookBlocks.FloorAt(aim.x, aim.z, aim.y + 0.1f, 12f, true, out floor) && aim.y - floor > 0.3f;
            rbSpot.Show(hangs);
            if (hangs)
            {
                rbSpot.Put(new Vector3(c.x, floor + 0.02f, c.z), S);
                rbSpot.Paint(new Color(1f, 1f, 1f, 0.2f));
            }
            if (me.RookDeniedAt > rbDenied)
            {
                rbDenied = me.RookDeniedAt;
                RbSound(RbSnd.Deny, me.Hips.position, 0.5f, 1f, 20f);
            }
        }

        // ---------------------------------------------------------------- the shape in the floor

        const int RbGrid = 208;
        const float RbWide = 2.1f;   // (m across)

        sealed class RbStamp
        {
            public RookPrint p;
            public RagdollPawn who;
            public Vector3 at;
            public bool late, hit, asked, cut, popped;
            public float age, lieFor, waited, cutAge, outAge;
            /// <summary>The body in it, pressed out of shape (PawnRushSkillFx.RookPress.cs), and how it lay a frame ago.</summary>
            public RbPressed press;
            public Quaternion lay = Quaternion.identity;
            public GameObject go;
            public MeshRenderer r;
            public Texture2D tex;
            public Mesh mesh;
            public Transform on;
            public Vector3 onAt;
            public Quaternion onTurn;

            public void End()
            {
                if (go != null) UnityEngine.Object.Destroy(go);
                if (tex != null) UnityEngine.Object.Destroy(tex);
                if (mesh != null) UnityEngine.Object.Destroy(mesh);
            }
        }

        /// <summary>One print: once the body lies there it is cut out of the floor, once the body is gone it says so, and the hole stays
        /// a while. Judged by the body as it is drawn on this screen.</summary>
        bool RbStampStep(RbStamp s, float dt)
        {
            s.age += dt;
            bool there = s.who != null && s.who.bodies != null && s.who.bodies.Length > 0;
            Vector3 hips = there ? s.who.bodies[0].transform.position : s.at;
            float high = hips.y - s.at.y, away = new Vector2(hips.x - s.at.x, hips.z - s.at.z).magnitude;
            if (!s.cut)
            {
                if (!s.hit)
                {
                    bool lies = high < 0.06f && away < 0.45f;
                    if (!lies) return s.age < 1.2f;
                    s.hit = true;
                    if (!s.late)
                    {
                        RbSound(RbSnd.Press, s.at, 1f, 1f, 36f);
                        RealThud(s.at, 1f, 3, 0.34f, 10);
                        JyShake(s.at, 0.22f);
                        JyWord("쾅!", s.at + Vector3.up * 0.9f, JyWordWhite);
                    }
                }
                // As soon as it lies still it is pressed out of shape; the hole is then as wide as that has made it.
                if (!s.asked)
                {
                    var lay = there ? s.who.RookLies : s.lay;
                    bool still = Quaternion.Angle(lay, s.lay) < 0.4f;
                    s.lay = lay;
                    if (there && !still && (s.lieFor += dt) < 0.25f) return true;
                    s.asked = true;
                    if (there && !s.late) s.press = RbPressBegin(s.who, s.at);
                }
                if (s.press != null && !s.press.Worked && (s.waited += dt) < 0.5f) return true;
                s.cut = true;
                RbCut(s);
                return true;
            }
            s.cutAge += dt;
            if (!s.popped)
            {
                if (!there || high > 0.2f || away > 0.6f || s.cutAge > RookBuildFeel.PrintSeconds + 1.5f)
                {
                    s.popped = true;
                    if (there && high > 0.1f)
                    {
                        RealPuff(s.at + Vector3.up * 0.1f, ToneDust, 4, 0.4f, 0.4f, 0.35f, 0.5f);
                        RealChips(s.at + Vector3.up * 0.1f, Vector3.up, FloorColor(s.at), 5, 2.4f);
                        if (s.press == null) RbPopped(s.who);
                        else RbSound(RbSnd.Pop, s.at, 0.45f, 0.62f, 28f);   // (out of the floor, flat yet)
                    }
                }
            }
            else s.outAge += dt;
            if (s.press != null)
            {
                bool sprung = s.press.sprung;
                if (!RbPressStep(s.press, dt, s.cutAge > 0.2f && !RbCovered(s.at), s.popped)) RbPressEnd(ref s.press);
                else if (s.press.sprung && !sprung) RbPopped(s.who);
            }
            if (s.go != null)
            {
                if (s.on != null) s.go.transform.SetPositionAndRotation(s.on.TransformPoint(s.onAt), s.on.rotation * s.onTurn);
                RbStampPaint(s);
            }
            return s.outAge < 8f;
        }

        void RbStampPaint(RbStamp s)
        {
            if (rbBlock == null) rbBlock = new MaterialPropertyBlock();
            rbBlock.Clear();
            rbBlock.SetTexture("_MainTex", s.tex);
            rbBlock.SetColor(RbColour, new Color(1f, 1f, 1f, 1f - Mathf.Clamp01((s.outAge - 6f) / 2f)));
            s.r.SetPropertyBlock(rbBlock);
        }

        /// <summary>"뽁": in its own shape again.</summary>
        void RbPopped(RagdollPawn who)
        {
            RbSound(RbSnd.Pop, who.Hips.position, 1f, Random.Range(0.96f, 1.05f), 32f);
            JyWord("뽁!", who.BuildHead + Vector3.up * 0.2f, JyWordWhite);
        }

        static bool RbCovered(Vector3 at)
        {
            foreach (var b in RookBlocks.All) if (RbOver(b, at, RookBlocks.S * 0.5f)) return true;
            return false;
        }

        static readonly List<Vector3> rbVerts = new List<Vector3>();
        static readonly List<int> rbTris = new List<int>();

        /// <summary>The body as it lies there, seen from above, cut into the floor: the drawn skin is laid flat onto a small picture, and
        /// that onto the floor under it, whatever its shape.</summary>
        void RbCut(RbStamp s)
        {
            var skin = s.who != null ? s.who.skin != null ? s.who.skin : s.who.GetComponentInChildren<SkinnedMeshRenderer>() : null;
            if (skin == null || skin.sharedMesh == null) return;
            const int N = RbGrid;
            var body = new bool[N * N];
            if (s.press != null && s.press.Worked && !s.press.task.IsFaulted)
            {
                // (Pressed out of shape: where its points lie is known.)
                rbVerts.Clear();
                foreach (var q in s.press.work.at)
                {
                    Vector3 w = s.press.origin + s.press.frame * q - s.at;
                    rbVerts.Add(new Vector3((w.x / RbWide + 0.5f) * N, w.y, (w.z / RbWide + 0.5f) * N));
                }
                for (int sub = 0; sub < s.press.was.subMeshCount; sub++)
                {
                    s.press.was.GetTriangles(rbTris, sub);
                    for (int i = 0; i + 2 < rbTris.Count; i += 3) RbFill(body, N, rbVerts[rbTris[i]], rbVerts[rbTris[i + 1]], rbVerts[rbTris[i + 2]]);
                }
            }
            else if (skin.sharedMesh.isReadable)
            {
                var baked = new Mesh();
                skin.BakeMesh(baked, true);
                baked.GetVertices(rbVerts);
                var m = skin.transform.localToWorldMatrix;
                for (int i = 0; i < rbVerts.Count; i++)
                {
                    Vector3 w = m.MultiplyPoint3x4(rbVerts[i]) - s.at;
                    // (y: how high over the floor; what sticks far out of it leaves no mark.)
                    rbVerts[i] = new Vector3((w.x / RbWide + 0.5f) * N, w.y, (w.z / RbWide + 0.5f) * N);
                }
                for (int sub = 0; sub < baked.subMeshCount; sub++)
                {
                    baked.GetTriangles(rbTris, sub);
                    for (int i = 0; i + 2 < rbTris.Count; i += 3) RbFill(body, N, rbVerts[rbTris[i]], rbVerts[rbTris[i + 1]], rbVerts[rbTris[i + 2]]);
                }
                Destroy(baked);
            }
            else
                foreach (var rb in s.who.bodies)
                {
                    Vector3 w = rb.transform.position - s.at;
                    RbDisc(body, N, (w.x / RbWide + 0.5f) * N, (w.z / RbWide + 0.5f) * N, 17f);
                }
            // A little wider than the body: the mould's play.
            body = RbWider(RbWider(body, N), N);
            var line = RbWider(body, N);
            var cracks = new float[N * N];
            RbCrackLines(body, cracks, N);
            // The light comes over the left shoulder of whoever looks along +z: that wall of the hole is in shade, the other lit.
            var shade = new float[N * N];
            var shine = new float[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    int i = y * N + x;
                    if (body[i])
                    {
                        shade[i] = 0.68f;
                        for (int k = 1; k <= 8; k++)
                            if (!RbIn(body, N, x - k, y + k)) { shade[i] = 0.96f - 0.03f * k; break; }
                        if (!RbIn(body, N, x + 2, y - 2)) { shine[i] = 0.42f; shade[i] = 0f; }
                    }
                    else if (line[i]) shade[i] = 0.6f;
                }
            // (Its edge without steps.)
            shade = RbSofter(shade, N);
            shine = RbSofter(shine, N);
            var px = new Color32[N * N];
            for (int i = 0; i < px.Length; i++)
            {
                float dark = body[i] ? shade[i] : Mathf.Max(shade[i], cracks[i]), all = Mathf.Max(dark, shine[i]);
                px[i] = Color.Lerp(new Color(0.055f, 0.045f, 0.04f, all), new Color(0.96f, 0.9f, 0.8f, all), shine[i] / Mathf.Max(0.001f, dark + shine[i]));
            }
            s.tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { name = "Rook print", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            s.tex.SetPixels32(px);
            s.tex.Apply(false, false);
            s.mesh = RbDrape(s.at, RbWide, 14);
            s.go = new GameObject("Rook print");
            s.go.transform.SetParent(rbRoot, false);
            s.go.transform.position = s.at;
            s.go.AddComponent<MeshFilter>().sharedMesh = s.mesh;
            s.r = s.go.AddComponent<MeshRenderer>();
            s.r.sharedMaterial = RbPaint();
            s.r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            s.r.receiveShadows = false;
            RbStampPaint(s);   // (at once: without its picture it is a white sheet for a frame)
            // On a floor that moves it goes along.
            if (Physics.Raycast(s.at + Vector3.up * 0.1f, Vector3.down, out var hit, 0.4f, ~0, QueryTriggerInteraction.Ignore) && RookBlocks.World(hit.collider) && hit.collider.attachedRigidbody != null)
            {
                s.on = hit.collider.transform;
                s.onAt = s.on.InverseTransformPoint(s.at);
                s.onTurn = Quaternion.Inverse(s.on.rotation);
            }
        }

        static bool RbIn(bool[] g, int n, int x, int y) => x >= 0 && y >= 0 && x < n && y < n && g[y * n + x];

        static bool[] RbWider(bool[] g, int n)
        {
            var o = new bool[n * n];
            for (int y = 1; y < n - 1; y++)
                for (int x = 1; x < n - 1; x++)
                {
                    int i = y * n + x;
                    o[i] = g[i] || g[i - 1] || g[i + 1] || g[i - n] || g[i + n];
                }
            return o;
        }

        static float[] RbSofter(float[] g, int n)
        {
            var o = new float[n * n];
            for (int y = 1; y < n - 1; y++)
                for (int x = 1; x < n - 1; x++)
                {
                    int i = y * n + x;
                    o[i] = 0.25f * g[i] + 0.125f * (g[i - 1] + g[i + 1] + g[i - n] + g[i + n]) + 0.0625f * (g[i - n - 1] + g[i - n + 1] + g[i + n - 1] + g[i + n + 1]);
                }
            return o;
        }

        static void RbDisc(bool[] g, int n, float cx, float cy, float r)
        {
            for (int y = Mathf.Max(0, (int)(cy - r)); y <= Mathf.Min(n - 1, (int)(cy + r)); y++)
                for (int x = Mathf.Max(0, (int)(cx - r)); x <= Mathf.Min(n - 1, (int)(cx + r)); x++)
                    if ((x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r) g[y * n + x] = true;
        }

        static void RbFill(bool[] g, int n, Vector3 a, Vector3 b, Vector3 c)
        {
            if (Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > 0.24f) return;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, Mathf.Min(b.x, c.x)))), x1 = Mathf.Min(n - 1, Mathf.CeilToInt(Mathf.Max(a.x, Mathf.Max(b.x, c.x))));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.z, Mathf.Min(b.z, c.z)))), y1 = Mathf.Min(n - 1, Mathf.CeilToInt(Mathf.Max(a.z, Mathf.Max(b.z, c.z))));
            float area = (b.x - a.x) * (c.z - a.z) - (b.z - a.z) * (c.x - a.x);
            // (On its edge as it is seen from above, or hardly a pixel: its sides alone.)
            if (Mathf.Abs(area) < 1f || x1 - x0 <= 1 && y1 - y0 <= 1)
            {
                RbStroke(g, n, a, b);
                RbStroke(g, n, b, c);
                RbStroke(g, n, c, a);
                return;
            }
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    if (g[y * n + x]) continue;
                    float px = x + 0.5f, py = y + 0.5f;
                    float u = ((b.x - px) * (c.z - py) - (b.z - py) * (c.x - px)) / area, v = ((c.x - px) * (a.z - py) - (c.z - py) * (a.x - px)) / area;
                    if (u >= -0.05f && v >= -0.05f && u + v <= 1.05f) g[y * n + x] = true;
                }
        }

        static void RbStroke(bool[] g, int n, Vector3 a, Vector3 b)
        {
            int steps = 1 + (int)Mathf.Max(Mathf.Abs(b.x - a.x), Mathf.Abs(b.z - a.z));
            for (int i = 0; i <= steps; i++)
            {
                int x = (int)Mathf.Lerp(a.x, b.x, i / (float)steps), y = (int)Mathf.Lerp(a.z, b.z, i / (float)steps);
                if (x >= 0 && y >= 0 && x < n && y < n) g[y * n + x] = true;
            }
        }

        /// <summary>A few cracks running out of the hole's edge.</summary>
        static void RbCrackLines(bool[] body, float[] to, int n)
        {
            float mid = n * 0.5f;
            int many = 9;
            float turn = Random.value * Mathf.PI * 2f;
            for (int k = 0; k < many; k++)
            {
                float a = turn + (k + Random.Range(-0.3f, 0.3f)) * Mathf.PI * 2f / many;
                float x = mid, y = mid;
                // Out to the edge first.
                int guard = 0;
                while (guard++ < n && RbNear(body, n, x, y)) { x += Mathf.Cos(a); y += Mathf.Sin(a); }
                float length = Random.Range(11f, 28f), way = a;
                for (float d = 0f; d < length; d += 0.7f)
                {
                    way += Random.Range(-0.2f, 0.2f);
                    x += Mathf.Cos(way) * 0.7f;
                    y += Mathf.Sin(way) * 0.7f;
                    int ix = (int)x, iy = (int)y;
                    if (ix < 1 || iy < 1 || ix >= n - 1 || iy >= n - 1) break;
                    float deep = 0.6f * (1f - 0.6f * d / length);
                    to[iy * n + ix] = Mathf.Max(to[iy * n + ix], deep);
                    if (d < length * 0.4f) to[iy * n + ix + 1] = Mathf.Max(to[iy * n + ix + 1], deep * 0.7f);
                }
            }
        }

        static bool RbNear(bool[] g, int n, float x, float y)
        {
            // (Between a limb and the body it is still inside.)
            for (int k = 0; k < 3; k++) if (RbIn(g, n, (int)x, (int)y)) return true;
            float dx = x - n * 0.5f, dy = y - n * 0.5f, d = Mathf.Sqrt(dx * dx + dy * dy);
            if (d < 1f) return true;
            for (float far = 3f; far < 19f; far += 3f) if (RbIn(g, n, (int)(x + dx / d * far), (int)(y + dy / d * far))) return true;
            return false;
        }

        /// <summary>A sheet lying on the floor round a spot, a hand's breadth fine; nothing where the floor ends.</summary>
        static Mesh RbDrape(Vector3 at, float wide, int cells)
        {
            int side = cells + 1;
            var v = new Vector3[side * side];
            var uv = new Vector2[side * side];
            var white = new Color[side * side];
            var ok = new bool[side * side];
            for (int y = 0; y < side; y++)
                for (int x = 0; x < side; x++)
                {
                    int i = y * side + x;
                    uv[i] = new Vector2(x / (float)cells, y / (float)cells);
                    white[i] = Color.white;
                    Vector3 p = new Vector3((uv[i].x - 0.5f) * wide, 0f, (uv[i].y - 0.5f) * wide);
                    ok[i] = Kit.FloorUnder(at + p, 0.45f, out Vector3 floor) && Mathf.Abs(floor.y - at.y) < 0.4f;
                    v[i] = new Vector3(p.x, (ok[i] ? floor.y - at.y : 0f) + 0.015f, p.z);
                }
            var t = new List<int>();
            for (int y = 0; y < cells; y++)
                for (int x = 0; x < cells; x++)
                {
                    int i = y * side + x;
                    if (!ok[i] || !ok[i + 1] || !ok[i + side] || !ok[i + side + 1]) continue;
                    t.AddRange(new[] { i, i + side, i + side + 1, i, i + side + 1, i + 1 });
                }
            var mesh = new Mesh { name = "Rook print sheet", hideFlags = HideFlags.HideAndDontSave };
            mesh.vertices = v;
            mesh.uv = uv;
            mesh.colors = white;
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        // ---------------------------------------------------------------- the sounds

        enum RbSnd { Place, Loose, Thud, Break, Press, Pop, Deny, On, Off }

        static readonly AudioClip[] rbClips = new AudioClip[Enum.GetValues(typeof(RbSnd)).Length];
        static readonly Task<float[]>[] rbMaking = new Task<float[]>[rbClips.Length];

        static void RbSoundsWarm()
        {
            for (int i = 0; i < rbMaking.Length; i++)
            {
                if (rbMaking[i] != null) continue;
                var id = (RbSnd)i;
                rbMaking[i] = Task.Run(() => RbMake(id));
            }
        }

        void RbSound(RbSnd id, Vector3 at, float level, float pitch, float reach)
        {
            if (hush) return;
            float near = PrNear(at, reach);
            if (near <= 0.01f) return;
            int i = (int)id;
            if (rbClips[i] == null)
            {
                RbSoundsWarm();
                if (!rbMaking[i].IsCompleted || rbMaking[i].IsFaulted) return;
                var data = rbMaking[i].Result;
                var clip = AudioClip.Create("Rook build " + id, data.Length, 1, PrRate, false);
                clip.SetData(data, 0);
                clip.hideFlags = HideFlags.HideAndDontSave;
                rbClips[i] = clip;
            }
            UltAudioBuild();
            UltPlay(rbClips[i], level * Mathf.Pow(near, 0.8f), 0f, pitch);
        }

        static float[] RbMake(RbSnd id)
        {
            float At(float[] n, float t) => n[Math.Min(n.Length - 1, Math.Max(0, (int)(t * PrRate)))];
            switch (id)
            {
                case RbSnd.Place:
                {
                    // "챱": a flat wet slap of stone on stone, twice in one, a short knock under it.
                    var slap = PrBand(0.13f, 31, t => 3100f - 17000f * t, 0.85f, t => P01(t / 0.0012f) * PExp(-t * 52f) + (t > 0.017f ? 0.6f * PExp(-(t - 0.017f) * 75f) : 0f));
                    return PrLevel(PrFill(0.13f, t => 1.5f * At(slap, t) + 0.75f * PSin(PrTau * (245f * t - 620f * t * t)) * PExp(-t * 48f)), 0.92f);
                }
                case RbSnd.Loose:
                {
                    var grind = PrBand(0.16f, 5, t => 620f + 260f * PSin(PrTau * 38f * t), 1.4f, t => PSin(Mathf.PI * P01(t / 0.16f)));
                    return PrLevel(grind, 0.7f);
                }
                case RbSnd.Thud:
                {
                    var rough = PrBand(0.55f, 9, t => 420f - 400f * t, 0.8f, t => PExp(-t * 13f));
                    var click = PrBand(0.05f, 11, t => 2400f, 0.8f, t => PExp(-t * 90f));
                    return PrLevel(PrFill(0.55f, t => PSin(PrTau * (84f * t - 38f * t * t)) * PExp(-t * 7.5f) + 0.7f * At(rough, t) + (t < 0.05f ? 0.5f * At(click, t) : 0f)), 0.95f);
                }
                case RbSnd.Press:
                {
                    var rough = PrBand(0.7f, 19, t => 520f - 500f * t, 0.7f, t => PExp(-t * 9f));
                    var crunch = PrBand(0.2f, 23, t => 1900f - 4000f * t, 0.7f, t => PExp(-t * 24f) * (0.6f + 0.4f * PSin(PrTau * 60f * t)));
                    return PrLevel(PrFill(0.7f, t => 1.1f * PSin(PrTau * (118f * t - 78f * t * t)) * PExp(-t * 6f) + 0.75f * At(rough, t) + (t < 0.2f ? 0.8f * At(crunch, t) : 0f)), 0.97f);
                }
                case RbSnd.Break:
                {
                    var dice = new System.Random(4);
                    var d = new float[(int)(0.55f * PrRate)];
                    for (int g = 0; g < 13; g++)
                    {
                        float from = g < 3 ? g * 0.012f : 0.03f + (float)dice.NextDouble() * 0.36f, loud = (1f - from) * (0.5f + 0.5f * (float)dice.NextDouble());
                        float tone = 600f + 2200f * (float)dice.NextDouble();
                        var grain = PrBand(0.09f, 40 + g, t => tone, 1.1f, t => P01(t / 0.001f) * PExp(-t * 48f));
                        int at = (int)(from * PrRate);
                        for (int i = 0; i < grain.Length && at + i < d.Length; i++) d[at + i] += grain[i] * loud;
                    }
                    var low = PrFill(0.55f, t => PSin(PrTau * (130f * t - 60f * t * t)) * PExp(-t * 14f));
                    for (int i = 0; i < d.Length; i++) d[i] += 0.5f * low[i];
                    return PrLevel(d, 0.9f);
                }
                case RbSnd.Pop:
                {
                    // "뽁": a cork.
                    var lip = PrBand(0.03f, 3, t => 1500f, 1f, t => PExp(-t * 160f));
                    return PrLevel(PrFill(0.2f, t => PSin(PrTau * (300f * t + 3300f * t * t)) * PExp(-t * 24f) * P01(t / 0.002f) + (t < 0.03f ? 0.5f * At(lip, t) : 0f)), 0.95f);
                }
                case RbSnd.Deny: return PrLevel(PrFill(0.12f, t => (PSin(PrTau * 170f * t) + 0.4f * PSin(PrTau * 255f * t)) * PExp(-t * 34f)), 0.6f);
                default:
                {
                    // Two stones knocked together, up as it begins, down as it ends.
                    float first = id == RbSnd.On ? 620f : 880f, second = id == RbSnd.On ? 930f : 560f;
                    var tick = PrBand(0.3f, 17, t => 2600f, 1.2f, t => PExp(-t * 90f) + (t > 0.1f ? PExp(-(t - 0.1f) * 90f) : 0f));
                    return PrLevel(PrFill(0.3f, t => PSin(PrTau * first * t) * PExp(-t * 60f) + (t > 0.1f ? PSin(PrTau * second * (t - 0.1f)) * PExp(-(t - 0.1f) * 45f) : 0f) + 0.8f * At(tick, t)), 0.7f);
                }
            }
        }
    }
}
