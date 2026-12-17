using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessFight.PawnRush
{
    // R1072 (12-16, the user: "벽 모양과 재질 텍스쳐를 왕의 시계탑에 있는 벽으로 교체 해줘"): the knight stables' stone walls
    // in the royal clock tower's stone - the shape and the material of its yard and tower walls
    // (ArtSource/PawnRush/RoyalClockTowerModels/ct_walls.py, R1098), in place of R1087's flat world-tiled cream ashlar.
    //
    // Every grey-box stone piece still drawn after the models are laid (material PR_CreamAshlar: the walls, the wings' and
    // the tower's and the gatehouse's masses, the parapets, the bridge's piers - axis-aligned boxes) gets, built here in
    // the section's frame:
    //  - courses of separate stones, each its own block standing a few cm proud with chamfered edges (ct_walls: "every
    //    stone is its own rounded block ... standing a few cm proud of the wall face, its front UV'd onto one whole stone
    //    drawn in CT_Stone, so the tile's joints never cross a modelled stone"), 1.8 cm joints showing the mortar behind;
    //  - a plinth course of bigger, prouder stones where a tall wall stands on its foot, a coping course of long stones
    //    and a thin gold band under it (the clock yard wall's) on walls 3.5 m or taller;
    //  - the gatehouse's round towers (standing drums) in the same courses of curved stones (12-16 2nd);
    //  - the merlons and the exit arch (12-16 2nd): their kit models (Z1_A14_merlon's rounded blocks, Z3_A11_exit_arch's
    //    cartoon stones) are left out and their grey-box pieces wear the same stone - a merlon one whole stone a face;
    //  - the courses on one grid in the section's frame (0.9 m, then 0.62 m courses; each course's joints from its own
    //    seeded run along the world axis), so pieces that meet - a wall and the piece over its door - run on as one wall;
    //  - flat stone slabs over a narrow top (a wall's or parapet's), flush; a wide top keeps its floor (Mass: its own top).
    // The piece itself takes the clock tower's mortar (CT_Mortar) and stays as it was: collider, size, NoClimb. The stones
    // stand at most 5 cm proud of a face and never rise over a top - nothing of the way changes, only the look.
    // Materials: Resources/RoyalClockTower/Materials/CT_Stone, CT_Mortar, CT_Gold. Missing: the walls as before.
    //
    // 12-16 4th (the user, a close picture of a wall in shade: "나이트 마구간 벽이 시트랑 얼마나 비슷한지 생각 해보고 점수를
    // 매겨서 계속 다듬어봐"): the sheets (KSX_1's walls, the clock tower's A01) are a light warm cream (about 240 220 200)
    // with thin soft joints and puffed, rounded stones a little longer than tall; the game showed a grey-brown wall
    // (about 170 160 155 in shade), near-black joints and long flat slabs (up to 2.4 : 1). So, here only (the clock
    // tower keeps its own): the stables' own copies of the clock tower's materials (Resources/KnightStables/Materials) -
    // KS_CastleStone, CT_Stone with its own picture as a faint emission (the sheet's painted light: a wall in shade stays
    // cream, not grey) and its picture without the little pits (KS_CastleStone_Albedo / _Normal, Rules/castle_stone_clean.py),
    // KS_CastleMortar a light sandy joint instead of the dark brown one; stones 0.62 .. 1.0 m wide on the
    // 0.62 m courses (the picture's stones are 1.37 : 1, so they are no longer drawn out); and wider chamfers whose
    // normals bend from the face's to well over the edge, so each stone reads rounded rather than cut.
    public sealed partial class KnightStablesDressing
    {
        // Off: R1087's flat ashlar (a switch for comparing pictures).
        public static bool CastleWalls = true;

        const string AshlarName = "PR_CreamAshlar";
        const string KsMaterials = "KnightStables/Materials/";

        // The material the skinned grey-box pieces wear behind the stones (the clock tower's or the stables' own).
        static bool IsWallMortar(Material m) => m != null
            && (m.name.StartsWith("CT_Mortar", System.StringComparison.Ordinal) || m.name.StartsWith("KS_CastleMortar", System.StringComparison.Ordinal));

        static Material WallMaterial(string ks, string ct)
        {
            var m = Resources.Load<Material>(KsMaterials + ks);
            return m != null ? m : Resources.Load<Material>(CtMaterials + ct);
        }

        // The kit models whose stone the clock tower's takes over (their grey box is skinned instead of covered).
        static bool Replaced(string model) => CastleWalls && model != null
            && (model.EndsWith("Z1_A14_merlon", System.StringComparison.Ordinal) || model.EndsWith("Z3_A11_exit_arch", System.StringComparison.Ordinal));

        // A grey-box stone piece that is not PR_CreamAshlar: the merlons (pictures in NoClimb slate) and the exit arch's span.
        static bool StonePiece(Host h)
        {
            string n = h.renderer.name;
            return n.StartsWith("KS", System.StringComparison.Ordinal) && (n.EndsWith("merlon", System.StringComparison.Ordinal) || n == "KS exit arch");
        }
        const string CtMaterials = "RoyalClockTower/Materials/";

        // ct_walls.STONE_RECTS: the whole stones drawn in CT_Stone_Albedo (pixels of the 1024 tile, inside their joints).
        static readonly Rect[] StoneRects = Pixels(new[]
        {
            new Vector4(30, 12, 354, 248), new Vector4(372, 12, 694, 248), new Vector4(714, 12, 1014, 248),
            new Vector4(166, 268, 506, 504), new Vector4(524, 268, 832, 504), new Vector4(26, 524, 354, 760),
            new Vector4(370, 524, 686, 760), new Vector4(704, 524, 1016, 760), new Vector4(156, 778, 476, 1014),
            new Vector4(494, 778, 826, 1014),
        });

        static Rect[] Pixels(Vector4[] px)
        {
            var r = new Rect[px.Length];
            for (int i = 0; i < px.Length; i++)
                r[i] = Rect.MinMaxRect(px[i].x / 1024f, 1f - px[i].w / 1024f, px[i].z / 1024f, 1f - px[i].y / 1024f);
            return r;
        }

        const float Joint = .018f;          // ct_walls.JOINT
        const float Proud = .03f;           // a wall stone over the face (ct_walls: at most 0.06 beside a walk)
        const float PlinthProud = .05f;
        const float Chamfer = .05f;         // the stone's rounded edge, as a chamfer (12-16 4th: 3 -> 5 cm)
        const float Round = 1.3f;           // its normals: the face's at the front's rim, bent ~52 deg out at the joint
        const float Pillow = .22f;          // the front's corners lean out this much (a puffed face, ~12 deg)
        const float PlinthTop = .9f;        // the plinth course: the foot to 0.9 m
        const float Course = .62f;          // the ashlar courses above it
        const float MinCourse = .2f;        // a course cut thinner than this joins the one beside it
        const float StoneMin = .62f, StoneMax = 1f;      // 12-16 4th: was ct_walls.UPPER_STONE's 0.9 .. 1.5 (long slabs); now 1 .. 1.6 : 1, the picture's 1.37 on average
        const float CopingH = .3f, CopingMin = 1.6f, CopingMax = 2.4f, BandH = .07f, BandProud = .04f;   // 12-16: 1 cm over the ashlar, so a model pushed 3 mm off the ashlar (z-fighting) stays clear of it
        const float TallWall = 3.5f;        // coping and gold band on walls this tall or taller
        const float NarrowTop = 1.2f;       // a top this narrow gets slabs; a wider one is a floor (its own top piece)

        public int WallStones { get; private set; }
        public int WallPieces { get; private set; }

        sealed class WallMesh
        {
            public readonly List<Vector3> v = new List<Vector3>();
            public readonly List<Vector3> n = new List<Vector3>();
            public readonly List<Vector2> uv = new List<Vector2>();
            public readonly List<int> stone = new List<int>(), gold = new List<int>();

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, bool isGold = false)
            {
                // Unity's front is clockwise seen from outside: there Cross(b - a, c - a) points at the viewer, along `normal`.
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), normal) < 0f) { var t = b; b = d; d = t; var tu = ub; ub = ud; ud = tu; }
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                n.Add(normal); n.Add(normal); n.Add(normal); n.Add(normal);
                uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
                var list = isGold ? gold : stone;
                list.Add(i); list.Add(i + 1); list.Add(i + 2);
                list.Add(i); list.Add(i + 2); list.Add(i + 3);
            }

            // A quad with a normal at each corner (a curved stone's), turned by their mean.
            public void Quad4(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd,
                              Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, bool isGold = false)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), na + nb + nc + nd) < 0f)
                {
                    var t = b; b = d; d = t;
                    var tn = nb; nb = nd; nd = tn;
                    var tu = ub; ub = ud; ud = tu;
                }
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                n.Add(na); n.Add(nb); n.Add(nc); n.Add(nd);
                uv.Add(ua); uv.Add(ub); uv.Add(uc); uv.Add(ud);
                var list = isGold ? gold : stone;
                list.Add(i); list.Add(i + 1); list.Add(i + 2);
                list.Add(i); list.Add(i + 2); list.Add(i + 3);
            }
        }

        void Walls(List<Host> hosts)
        {
            if (!CastleWalls) return;
            var stoneMat = WallMaterial("KS_CastleStone", "CT_Stone");
            var mortar = WallMaterial("KS_CastleMortar", "CT_Mortar");
            var goldMat = Resources.Load<Material>(CtMaterials + "CT_Gold");
            if (stoneMat == null || mortar == null) { Debug.LogWarning("[나이트 마구간 벽] 시계탑 재질 없음: 예전 벽 그대로"); return; }
            // CT_Stone's tiling (1/3: a 3 m tile): a stone's UVs are given in the tile's 0..1 and divided by it here.
            var tile = stoneMat.HasProperty("_BaseMap") ? stoneMat.GetTextureScale("_BaseMap") : Vector2.one;
            var toTile = new Vector2(1f / Mathf.Max(tile.x, 1e-4f), 1f / Mathf.Max(tile.y, 1e-4f));
            var toUs = transform.worldToLocalMatrix;
            int skipped = 0;
            var pieces = new List<(Host h, Bounds box)>();
            foreach (var h in hosts)
            {
                if (h.covered || h.moving || h.material == null || h.filter == null || h.filter.sharedMesh == null
                    || !h.material.name.StartsWith(AshlarName, System.StringComparison.Ordinal) && !StonePiece(h)) continue;
                var m = toUs * h.renderer.transform.localToWorldMatrix;
                if (!AxisAligned(m)) { skipped++; continue; }
                var b = h.filter.sharedMesh.bounds;
                var box = new Bounds(m.MultiplyPoint3x4(b.center), Vector3.zero);
                for (int i = 0; i < 8; i++)
                    box.Encapsulate(m.MultiplyPoint3x4(b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1))));
                pieces.Add((h, box));
            }
            // 12-16 3rd (the user: "z-fighting 있는 곳 많아서 없게 고쳐"): where two pieces meet (a wall's corner, a
            // parapet's end on the next one) a face of one lies in the plane of the other's: both were skinned there, the
            // same stones twice - they flickered. Each piece skins only what no other piece's face already does (Shared).
            var boxes = new List<Bounds>();
            foreach (var (ph, pb) in pieces) boxes.Add(ph.filter.sharedMesh.vertexCount <= 24 ? pb : new Bounds());   // drums share no plane
            for (int pi = 0; pi < pieces.Count; pi++)
            {
                var (h, box) = pieces[pi];
                var w = new WallMesh();
                if (h.filter.sharedMesh.vertexCount <= 24) Skin(w, box.min, box.max, toTile, h.renderer.name.EndsWith("merlon", System.StringComparison.Ordinal), boxes, pi);   // a box
                // 12-16 2nd (the user, a picture of the gatehouse: "아직 이런데 적용이 안됐어 벽이"): a standing drum - the
                // gatehouse's round towers (only their crowns are a model, Z3_A08) - in ring courses of curved stones.
                else if (Mathf.Abs(box.size.x - box.size.z) < .02f) Drum(w, box.center, box.size.x * .5f, box.min.y, box.max.y, toTile);
                else { skipped++; continue; }
                if (w.v.Count == 0) continue;
                var mesh = new Mesh { name = h.renderer.name + " (clock tower stone)" };
                if (w.v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(w.v);
                mesh.SetNormals(w.n);
                mesh.SetUVs(0, w.uv);
                bool gold = w.gold.Count > 0 && goldMat != null;
                mesh.subMeshCount = gold ? 2 : 1;
                mesh.SetTriangles(w.stone, 0);
                if (gold) mesh.SetTriangles(w.gold, 1);
                mesh.RecalculateTangents();
                mesh.RecalculateBounds();
                var go = new GameObject(mesh.name);
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterials = gold ? new[] { stoneMat, goldMat } : new[] { stoneMat };
                h.renderer.sharedMaterial = mortar;
                h.material = mortar;
                WallPieces++;
            }
            Debug.Log("[나이트 마구간 벽] 시계탑 돌 벽 " + WallPieces + "조각 · 돌 " + WallStones + "개" + (skipped > 0 ? " · 상자가 아니라 그대로 " + skipped : ""));
        }

        // R1072 12-17 (the user, at the top of the forge stair: "색을 돌색으로 맞춰"): the models' own stone - z1_simple_stone,
        // on the forge roof's gutter lip and cross walls, the forge stair's body, the forge door, the feed room, the mounting
        // block - read light grey beside the cream castle walls, though its picture is warm (about 216 193 175 against
        // KS_CastleStone_Albedo's 229 189 160): the walls' material is tinted (0.97 0.98 0.91) and lit from within by its own
        // picture (emission 0.27 0.27 0.22, the sheet's painted light), the models' is plain. So each such material gets one
        // copy with the walls' tint scaled by the two pictures' ratio, and the same glow from its own picture. Models only:
        // their shape, UVs and pictures stay. Missing the castle stone: as before.
        public int StoneToned { get; private set; }

        void StoneTone(List<(string key, Transform root)> placed)
        {
            if (!CastleWalls) return;
            var castle = WallMaterial("KS_CastleStone", "CT_Stone");
            if (castle == null || !castle.HasProperty("_BaseColor")) return;
            Color tint = castle.GetColor("_BaseColor");
            tint = new Color(tint.r * 229f / 216f, tint.g * 189f / 193f, tint.b * 160f / 175f, 1f);
            Color glow = castle.HasProperty("_EmissionColor") ? castle.GetColor("_EmissionColor") : Color.black;
            var made = new Dictionary<Material, Material>();
            foreach (var (_, root) in placed)
            {
                if (root == null) continue;
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    var mats = r.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < mats.Length; i++)
                    {
                        var m = mats[i];
                        if (m == null || !m.HasProperty("_BaseMap")) continue;
                        var tex = m.GetTexture("_BaseMap");
                        if (tex == null || !tex.name.StartsWith("z1_simple_stone", System.StringComparison.Ordinal)) continue;
                        if (!made.TryGetValue(m, out var t))
                        {
                            t = new Material(m) { name = m.name + " (castle tone)" };
                            t.SetColor("_BaseColor", tint);
                            if (t.HasProperty("_EmissionColor"))
                            {
                                t.SetTexture("_EmissionMap", tex);
                                t.SetColor("_EmissionColor", glow);
                                t.EnableKeyword("_EMISSION");
                                t.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                            }
                            made[m] = t;
                        }
                        mats[i] = t;
                        changed = true;
                    }
                    if (changed) { r.sharedMaterials = mats; StoneToned++; }
                }
            }
            if (StoneToned > 0) Debug.Log("[나이트 마구간 벽] 모델 돌 " + StoneToned + "조각을 성 벽 크림색으로");
        }

        static bool AxisAligned(Matrix4x4 m)
        {
            for (int c = 0; c < 3; c++)
            {
                Vector3 col = m.GetColumn(c);
                float big = Mathf.Max(Mathf.Abs(col.x), Mathf.Abs(col.y), Mathf.Abs(col.z));
                if (big < 1e-5f || Mathf.Abs(col.x) + Mathf.Abs(col.y) + Mathf.Abs(col.z) > big * 1.001f) return false;
            }
            return Mathf.Abs(m.GetColumn(1).y) > 0f;   // up stays up
        }

        // ------------------------------------------------------------------ one box's skin

        void Skin(WallMesh w, Vector3 lo, Vector3 hi, Vector2 toTile, bool single, List<Bounds> boxes, int self)
        {
            float height = hi.y - lo.y;
            if (single) { Merlon(w, lo, hi, toTile, boxes, self); return; }
            bool tall = height >= TallWall;
            bool plinth = height >= 2.5f && lo.y > -.3f && lo.y < PlinthTop - MinCourse;   // on a floor, not down a ditch
            // the four sides: +x, -x (along z), +z, -z (along x)
            for (int s = 0; s < 4; s++)
            {
                bool alongX = s >= 2;
                float sign = s % 2 == 0 ? 1f : -1f;
                float plane = alongX ? (sign > 0 ? hi.z : lo.z) : (sign > 0 ? hi.x : lo.x);
                float a0 = alongX ? lo.x : lo.z, a1 = alongX ? hi.x : hi.z;
                if (a1 - a0 < .05f) continue;
                var normal = alongX ? new Vector3(0, 0, sign) : new Vector3(sign, 0, 0);
                var axis = alongX ? Vector3.right : Vector3.forward;
                var face = new Face { plane = plane, normal = normal, axis = axis, alongX = alongX, salt = alongX ? 17 : 29 };
                var shared = Shared(boxes, self, lo, hi, alongX ? 2 : 0, sign, alongX ? 0 : 2, 1);
                foreach (var (y0, y1, kind) in Courses(lo.y, hi.y, tall, plinth))
                {
                    int k = Mathf.FloorToInt((y0 + y1) * .5f / Course * 4f);   // the course's seed (the same height, the same joints)
                    foreach (var (v0, v1) in Open(a0, a1, y0, y1, shared))
                    {
                        if (kind == CourseKind.Band)
                        {
                            Block(w, face, v0, v1, y0, y1, BandProud, 0, toTile, true);
                            continue;
                        }
                        float min = kind == CourseKind.Coping ? CopingMin : StoneMin, max = kind == CourseKind.Coping ? CopingMax : StoneMax;
                        if (kind == CourseKind.Plinth) { min *= 1.3f; max *= 1.4f; }
                        float proud = kind == CourseKind.Plinth ? PlinthProud : Proud + (kind == CourseKind.Coping ? .015f : 0f);
                        foreach (var (s0, s1, pick) in Joints(k * 7 + face.salt, v0, v1, min, max))
                            Block(w, face, s0, s1, y0, y1, proud, pick, toTile, false);
                    }
                }
            }
            // a narrow top (a wall's, a parapet's): flat slabs across it, flush with the top (never over it)
            float dx = hi.x - lo.x, dz = hi.z - lo.z;
            if (Mathf.Min(dx, dz) <= NarrowTop)
            {
                bool alongX = dx >= dz;
                float a0 = alongX ? lo.x : lo.z, a1 = alongX ? hi.x : hi.z;
                float c0 = alongX ? lo.z : lo.x, c1 = alongX ? hi.z : hi.x;
                var shared = Shared(boxes, self, lo, hi, 1, 1f, alongX ? 0 : 2, alongX ? 2 : 0);
                foreach (var (v0, v1) in Open(a0, a1, c0, c1, shared))
                foreach (var (s0, s1, pick) in Joints(9001 + Mathf.RoundToInt(hi.y * 10f), v0, v1, CopingMin * .6f, CopingMax * .6f))
                {
                    float g = Joint * .5f;
                    Vector3 P(float a, float c) => alongX ? new Vector3(a, hi.y + .003f, c) : new Vector3(c, hi.y + .003f, a);
                    var r = StoneRects[pick];
                    w.Quad(P(s0 + g, c0 + g), P(s1 - g, c0 + g), P(s1 - g, c1 - g), P(s0 + g, c1 - g), Vector3.up,
                           Scale(new Vector2(r.xMin, r.yMin), toTile), Scale(new Vector2(r.xMax, r.yMin), toTile),
                           Scale(new Vector2(r.xMax, r.yMax), toTile), Scale(new Vector2(r.xMin, r.yMax), toTile));
                    WallStones++;
                }
            }
        }

        // A merlon: one whole stone a face (a coping's proud), its top one slab.
        void Merlon(WallMesh w, Vector3 lo, Vector3 hi, Vector2 toTile, List<Bounds> boxes, int self)
        {
            int pick = Mathf.Abs(Mathf.RoundToInt(lo.x * 7f + lo.z * 13f)) % StoneRects.Length;
            for (int s = 0; s < 4; s++)
            {
                bool alongX = s >= 2;
                float sign = s % 2 == 0 ? 1f : -1f;
                var face = new Face
                {
                    plane = alongX ? (sign > 0 ? hi.z : lo.z) : (sign > 0 ? hi.x : lo.x),
                    normal = alongX ? new Vector3(0, 0, sign) : new Vector3(sign, 0, 0),
                    axis = alongX ? Vector3.right : Vector3.forward, alongX = alongX, salt = 0,
                };
                // a face another merlon's or piece's face already covers (more than half of it) is left to that one
                float m0 = alongX ? lo.x : lo.z, m1 = alongX ? hi.x : hi.z, open = 0f;
                foreach (var (v0, v1) in Open(m0, m1, lo.y, hi.y, Shared(boxes, self, lo, hi, alongX ? 2 : 0, sign, alongX ? 0 : 2, 1))) open += v1 - v0;
                if (open < (m1 - m0) * .5f) continue;
                Block(w, face, alongX ? lo.x : lo.z, alongX ? hi.x : hi.z, lo.y, hi.y, Proud + .015f, (pick + s) % StoneRects.Length, toTile, false);
            }
            float topOpen = 0f;
            var topShared = Shared(boxes, self, lo, hi, 1, 1f, 0, 2);
            foreach (var (v0, v1) in Open(lo.x, hi.x, lo.z, hi.z, topShared)) topOpen += v1 - v0;
            if (topOpen < (hi.x - lo.x) * .5f) return;
            var r = StoneRects[pick];
            // a top only partly under another merlon's slab (where two rows meet at a corner) lies 3 mm over that one
            float g = Joint * .5f, y = hi.y + (topShared.Count > 0 ? .006f : .003f);
            w.Quad(new Vector3(lo.x + g, y, lo.z + g), new Vector3(hi.x - g, y, lo.z + g), new Vector3(hi.x - g, y, hi.z - g), new Vector3(lo.x + g, y, hi.z - g),
                   Vector3.up, Scale(new Vector2(r.xMin, r.yMin), toTile), Scale(new Vector2(r.xMax, r.yMin), toTile),
                   Scale(new Vector2(r.xMax, r.yMax), toTile), Scale(new Vector2(r.xMin, r.yMax), toTile));
            WallStones++;
        }

        // ------------------------------------------------------------------ a round tower's drum

        // The parts of this piece's face (axis n, side `sign`; spanning lo..hi along axes `a` and `b`) that another piece's
        // face already skins - the other face in the same plane, facing the same way - and that this piece leaves to it:
        // the larger face keeps them (the wall runs on, the end of the one meeting it goes), an equal one the first piece.
        // Each as (a0, a1, b0, b1). A piece in front of the face or through it hides nothing here (no plane is shared;
        // its own skin is over those stones).
        static List<Vector4> Shared(List<Bounds> boxes, int self, Vector3 lo, Vector3 hi, int n, float sign, int a, int b)
        {
            const float Eps = .002f;
            var list = new List<Vector4>();
            if (boxes == null) return list;
            float plane = sign > 0f ? hi[n] : lo[n];
            float mine = (hi[a] - lo[a]) * (hi[b] - lo[b]);
            for (int i = 0; i < boxes.Count; i++)
            {
                if (i == self) continue;
                var o = boxes[i];
                Vector3 olo = o.min, ohi = o.max;
                float other = sign > 0f ? ohi[n] : olo[n];
                if (Mathf.Abs(other - plane) > Eps) continue;
                if (ohi[n] - olo[n] < Eps) continue;
                float a0 = Mathf.Max(lo[a], olo[a]), a1 = Mathf.Min(hi[a], ohi[a]);
                float b0 = Mathf.Max(lo[b], olo[b]), b1 = Mathf.Min(hi[b], ohi[b]);
                if (a1 - a0 < Eps || b1 - b0 < Eps) continue;
                float theirs = (ohi[a] - olo[a]) * (ohi[b] - olo[b]);
                bool keep = mine > theirs + 1e-4f || Mathf.Abs(mine - theirs) <= 1e-4f && self < i;
                if (!keep) list.Add(new Vector4(a0, a1, b0, b1));
            }
            return list;
        }

        // What is left of a0..a1 on the strip b0..b1 once the shared parts that cover most of the strip's height are cut
        // out (a stone is never half under another's).
        static List<(float, float)> Open(float a0, float a1, float b0, float b1, List<Vector4> shared)
        {
            var open = new List<(float, float)> { (a0, a1) };
            foreach (var s in shared)
            {
                float cover = Mathf.Min(b1, s.w) - Mathf.Max(b0, s.z);
                if (cover < (b1 - b0) * .5f) continue;
                var next = new List<(float, float)>();
                foreach (var (x0, x1) in open)
                {
                    if (s.y <= x0 || s.x >= x1) { next.Add((x0, x1)); continue; }
                    if (s.x - x0 > .02f) next.Add((x0, s.x));
                    if (x1 - s.y > .02f) next.Add((s.y, x1));
                }
                open = next;
            }
            return open;
        }

        const float DrumProud = .025f;      // under the arrow slits' faces (r + 3.5 cm)
        const float DrumStep = .3f;         // metres of arc per facet of a curved stone

        // The drum (centre c, radius r, y0..y1) in the wall's courses - the plinth and 0.62 m courses on the same grid -
        // each course's stones curved round it, staggered by their own seeded joints along the arc. No coping or band: the
        // crown (the model) sits on its top.
        void Drum(WallMesh w, Vector3 c, float r, float y0, float y1, Vector2 toTile)
        {
            bool plinth = y1 - y0 >= 2.5f && y0 > -.3f && y0 < PlinthTop - MinCourse;
            float round = 2f * Mathf.PI * r;
            foreach (var (b0, b1, kind) in Courses(y0, y1, false, plinth))
            {
                int k = Mathf.FloorToInt((b0 + b1) * .5f / Course * 4f);
                float min = StoneMin, max = StoneMax, proud = DrumProud;
                if (kind == CourseKind.Plinth) { min *= 1.3f; max *= 1.4f; proud = PlinthProud; }
                foreach (var (s0, s1, pick) in Joints(k * 7 + 41, 0f, round, min, max))
                    CurvedStone(w, c, r, s0, s1, b0, b1, proud, pick, toTile);
            }
        }

        void CurvedStone(WallMesh w, Vector3 c, float r, float s0, float s1, float y0, float y1, float proud, int pick, Vector2 toTile)
        {
            float g = Joint * .5f;
            float a0 = s0 + g, a1 = s1 - g, b0 = y0 + g, b1 = y1 - g;
            if (a1 - a0 < .02f || b1 - b0 < .02f) return;
            float e = Mathf.Min(Chamfer, (a1 - a0) * .3f, (b1 - b0) * .3f);
            const float Base = .001f;
            var rc = StoneRects[pick];
            float mu = rc.width * e / (a1 - a0), mv = rc.height * e / (b1 - b0);
            Vector2 U(float u, float v) => Scale(new Vector2(u, v), toTile);
            int n = Mathf.Max(1, Mathf.CeilToInt((a1 - a0) / DrumStep));
            Vector3 P(float arc, float y, float rad)
            {
                float t = arc / r;
                return new Vector3(c.x + Mathf.Cos(t) * rad, y, c.z + Mathf.Sin(t) * rad);
            }
            Vector3 N(float arc, float up)
            {
                float t = arc / r;
                return new Vector3(Mathf.Cos(t), up, Mathf.Sin(t)).normalized;
            }
            float ro = r + Base, ri = r + proud;
            for (int i = 0; i < n; i++)
            {
                float f0 = (float)i / n, f1 = (float)(i + 1) / n;
                // outer edge (on the drum) a0..a1, inner edge (the front's rim) a0 + e .. a1 - e
                float o0 = Mathf.Lerp(a0, a1, f0), o1 = Mathf.Lerp(a0, a1, f1);
                float i0 = Mathf.Lerp(a0 + e, a1 - e, f0), i1 = Mathf.Lerp(a0 + e, a1 - e, f1);
                float uo0 = Mathf.Lerp(rc.xMin, rc.xMax, f0), uo1 = Mathf.Lerp(rc.xMin, rc.xMax, f1);
                float ui0 = Mathf.Lerp(rc.xMin + mu, rc.xMax - mu, f0), ui1 = Mathf.Lerp(rc.xMin + mu, rc.xMax - mu, f1);
                w.Quad4(P(i0, b0 + e, ri), P(i1, b0 + e, ri), P(i1, b1 - e, ri), P(i0, b1 - e, ri),
                        N(i0, 0f), N(i1, 0f), N(i1, 0f), N(i0, 0f),
                        U(ui0, rc.yMin + mv), U(ui1, rc.yMin + mv), U(ui1, rc.yMax - mv), U(ui0, rc.yMax - mv));       // the front
                w.Quad4(P(o0, b0, ro), P(o1, b0, ro), P(i1, b0 + e, ri), P(i0, b0 + e, ri),
                        N(o0, -Round), N(o1, -Round), N(i1, 0f), N(i0, 0f),
                        U(uo0, rc.yMin), U(uo1, rc.yMin), U(ui1, rc.yMin + mv), U(ui0, rc.yMin + mv));                  // bottom chamfer
                w.Quad4(P(o0, b1, ro), P(i0, b1 - e, ri), P(i1, b1 - e, ri), P(o1, b1, ro),
                        N(o0, Round), N(i0, 0f), N(i1, 0f), N(o1, Round),
                        U(uo0, rc.yMax), U(ui0, rc.yMax - mv), U(ui1, rc.yMax - mv), U(uo1, rc.yMax));                  // top chamfer
            }
            // the ends, chamfered into the joints (normals along the arc)
            Vector3 T(float arc, float sign) { float t = arc / r; return new Vector3(-Mathf.Sin(t) * sign, 0f, Mathf.Cos(t) * sign); }
            Vector3 e0 = (T(a0, -1f) * Round + N(a0, 0f)).normalized, e1 = (T(a1, 1f) * Round + N(a1, 0f)).normalized;
            w.Quad4(P(a0, b0, ro), P(a0 + e, b0 + e, ri), P(a0 + e, b1 - e, ri), P(a0, b1, ro),
                    e0, N(a0 + e, 0f), N(a0 + e, 0f), e0,
                    U(rc.xMin, rc.yMin), U(rc.xMin + mu, rc.yMin + mv), U(rc.xMin + mu, rc.yMax - mv), U(rc.xMin, rc.yMax));
            w.Quad4(P(a1, b0, ro), P(a1, b1, ro), P(a1 - e, b1 - e, ri), P(a1 - e, b0 + e, ri),
                    e1, e1, N(a1 - e, 0f), N(a1 - e, 0f),
                    U(rc.xMax, rc.yMin), U(rc.xMax, rc.yMax), U(rc.xMax - mu, rc.yMax - mv), U(rc.xMax - mu, rc.yMin + mv));
            WallStones++;
        }

        enum CourseKind { Plinth, Ashlar, Band, Coping }

        // The courses up a face lo..hi on the section's grid: the plinth to 0.9 m, 0.62 m courses over it; a tall wall's
        // top 0.3 m its coping with the gold band under it. A course cut thinner than MinCourse joins its neighbour.
        static List<(float, float, CourseKind)> Courses(float lo, float hi, bool tall, bool plinth)
        {
            var list = new List<(float, float, CourseKind)>();
            float top = hi;
            if (tall) top = hi - CopingH - BandH;
            float y = lo;
            if (plinth)
            {
                list.Add((lo, PlinthTop, CourseKind.Plinth));
                y = PlinthTop;
            }
            while (y < top - 1e-4f)
            {
                float next = PlinthTop + Mathf.Floor((y - PlinthTop) / Course + 1.0001f) * Course;
                if (next > top - MinCourse) next = top;
                if (next - y < MinCourse && list.Count > 0 && list[list.Count - 1].Item3 == CourseKind.Ashlar)
                {
                    var last = list[list.Count - 1];
                    list[list.Count - 1] = (last.Item1, next, CourseKind.Ashlar);
                }
                else
                {
                    if (next - y < MinCourse) next = Mathf.Min(top, next + Course);   // a thin first course: to the next joint
                    list.Add((y, next, CourseKind.Ashlar));
                }
                y = next;
            }
            if (tall)
            {
                list.Add((top, top + BandH, CourseKind.Band));
                list.Add((top + BandH, hi, CourseKind.Coping));
            }
            return list;
        }

        // A course's stones over a0..a1: joints from the seeded run along the world axis (the same for every piece on the
        // course), cut at the piece's ends; an end stone cut under a third of the smallest joins its neighbour.
        static IEnumerable<(float, float, int)> Joints(int seed, float a0, float a1, float min, float max)
        {
            float start = -400f + Hash01(seed, 0) * max;
            int i = 0;
            float x = start;
            var cuts = new List<(float, float, int)>();
            while (x < a1)
            {
                float width = Mathf.Lerp(min, max, Hash01(seed, i + 1));
                float x1 = x + width;
                if (x1 > a0)
                    cuts.Add((Mathf.Max(x, a0), Mathf.Min(x1, a1), (int)(Hash01(seed * 31 + 7, i) * StoneRects.Length) % StoneRects.Length));
                x = x1;
                i++;
            }
            if (cuts.Count > 1 && cuts[0].Item2 - cuts[0].Item1 < min / 3f) { cuts[1] = (cuts[0].Item1, cuts[1].Item2, cuts[1].Item3); cuts.RemoveAt(0); }
            int n = cuts.Count;
            if (n > 1 && cuts[n - 1].Item2 - cuts[n - 1].Item1 < min / 3f) { cuts[n - 2] = (cuts[n - 2].Item1, cuts[n - 1].Item2, cuts[n - 2].Item3); cuts.RemoveAt(n - 1); }
            return cuts;
        }

        static float Hash01(int a, int b)
        {
            unchecked
            {
                uint h = (uint)a * 374761393u + (uint)b * 668265263u;
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0x1000000;
            }
        }

        static Vector2 Scale(Vector2 uv, Vector2 toTile) => new Vector2(uv.x * toTile.x, uv.y * toTile.y);

        sealed class Face
        {
            public float plane;
            public Vector3 normal, axis;
            public bool alongX;
            public int salt;

            public Vector3 At(float a, float y, float out_) =>
                alongX ? new Vector3(a, y, plane + normal.z * out_) : new Vector3(plane + normal.x * out_, y, a);
        }

        // One stone (or the gold band) on a face: s0..s1 along it, y0..y1 up, `proud` out; its front one whole stone of
        // CT_Stone (the band: plain gold), its chamfers the stone's edge, its ends closed.
        void Block(WallMesh w, Face f, float s0, float s1, float y0, float y1, float proud, int pick, Vector2 toTile, bool gold)
        {
            float g = gold ? 0f : Joint * .5f;
            float a0 = s0 + g, a1 = s1 - g, b0 = y0 + g, b1 = y1 - g;
            if (a1 - a0 < .02f || b1 - b0 < .02f) return;
            float e = Mathf.Min(Chamfer, (a1 - a0) * .3f, (b1 - b0) * .3f);
            const float Base = .001f;
            Rect r = gold ? new Rect(0f, 0f, 1f, 1f) : StoneRects[pick];
            // the rect's inner part for the front, its rim for the chamfers
            float mu = r.width * e / (a1 - a0), mv = r.height * e / (b1 - b0);
            Vector2 U(float u, float v) => gold ? new Vector2(u, v) : Scale(new Vector2(u, v), toTile);
            // the face's own "right" runs along +axis when the normal is +z or -x (seen from outside); mirror the picture else
            bool flip = f.alongX ? f.normal.z < 0f : f.normal.x > 0f;
            float L(float t) => flip ? r.xMax - (t - r.xMin) : t;
            Vector3 o0 = f.At(a0, b0, Base), o1 = f.At(a1, b0, Base), o2 = f.At(a1, b1, Base), o3 = f.At(a0, b1, Base);
            Vector3 i0 = f.At(a0 + e, b0 + e, proud), i1 = f.At(a1 - e, b0 + e, proud), i2 = f.At(a1 - e, b1 - e, proud), i3 = f.At(a0 + e, b1 - e, proud);
            Vector2 uo0 = U(L(r.xMin), r.yMin), uo1 = U(L(r.xMax), r.yMin), uo2 = U(L(r.xMax), r.yMax), uo3 = U(L(r.xMin), r.yMax);
            Vector2 ui0 = U(L(r.xMin + mu), r.yMin + mv), ui1 = U(L(r.xMax - mu), r.yMin + mv), ui2 = U(L(r.xMax - mu), r.yMax - mv), ui3 = U(L(r.xMin + mu), r.yMax - mv);
            var n = f.normal;
            // 12-16 4th: a puffed stone (the sheets' pillow ashlar) - the front's corners lean a little out (Pillow), so its
            // light runs smoothly into the chamfers, whose normals bend on from there to well over the joint (Round)
            Vector3 C(float sx, float sy, float k) => (n + (f.axis * sx + Vector3.up * sy) * k).normalized;
            float p = gold ? 0f : Pillow;
            Vector3 n0 = C(-1, -1, p), n1 = C(1, -1, p), n2 = C(1, 1, p), n3 = C(-1, 1, p);
            w.Quad4(i0, i1, i2, i3, n0, n1, n2, n3, ui0, ui1, ui2, ui3, gold);                                 // the front
            // the chamfers: the front's corner normal at the rim, bent out over the joint - a rounded edge
            Vector3 dn = (n - Vector3.up * Round).normalized, up = (n + Vector3.up * Round).normalized;
            Vector3 st = (n - f.axis * Round).normalized, fa = (n + f.axis * Round).normalized;
            w.Quad4(o0, o1, i1, i0, dn, dn, n1, n0, uo0, uo1, ui1, ui0, gold);   // bottom chamfer
            w.Quad4(o3, i3, i2, o2, up, n3, n2, up, uo3, ui3, ui2, uo2, gold);   // top chamfer
            w.Quad4(o0, i0, i3, o3, st, n0, n3, st, uo0, ui0, ui3, uo3, gold);   // start end
            w.Quad4(o1, o2, i2, i1, fa, fa, n2, n1, uo1, uo2, ui2, ui1, gold);   // far end
            if (!gold) WallStones++;
        }
    }
}
