using System.Collections;
using System.Collections.Generic;
using ChessFight.Game;
using UnityEngine;
using UnityEngine.Rendering;
using R = ChessFight.Network.RoyalVaultRules;

namespace ChessFight.PawnRush
{
    // The royal vault's pit floor as a sea of gold (the user 12-02, with three treasure-room pictures: "금고실 바닥을 이런식으로
    // 컨셉을 정해서 바닥에서 은은한 골드 향이 나는 분위기로 ... 윗 공기는 약간의 어두움 아래는 골드 향이 쫙 깔려서"). Added by
    // RoyalVaultDressing's V10 step (.Lighting.cs) next to RoyalVaultLighting, a frame after the models hang and CutBelow ran:
    //   chessboard  RvHall's chessboard marble at CutY (cream and green squares, gold seams - smoothness 1, so it mirrored the
    //               grey-blue sky) is taken out of the drawn mesh: every flat triangle at CutY
    //   coin floor  in its place, wall to wall over the hall, the mint hall and the board's shaft (Rooms), low mounds of gold coins: RV_CoinFloor
    //               (rv_coin_floor_textures.py, a tile every TileMetres) with a faint gold emission of its own, so the floor
    //               glows a little even where no light reaches; the mounds stay under DressingTop (columns stand in them)
    //   gold haze   large, very faint additive gold billboards lying low over the floor (a warm mist the pit fills with)
    //   motes       small gold sparks rising slowly from the coins and fading on the way up (they stay under the way)
    //   twinkles    star glints popping on the coins' surface, mostly gold-white, a few ruby, emerald and sapphire
    // The light from below and the darker air above are RoyalVaultLighting's (pit lights, ambient ground gold and sky dim).
    // Pictures only: no collider, kill volume or rule changes; every PC makes its own the same way.
    public sealed class RoyalVaultGoldFloor : MonoBehaviour
    {
        public static bool Enabled = true;

        // One coin tile a this many metres (rv_coin_floor_textures.py TILE_M).
        public const float TileMetres = 4f;
        const string FloorMaterial = "RoyalVault/Materials/RV_CoinFloor";
        const float Cell = 1f, ChunkMetres = 24f, FlatWithin = .06f, Lift = .03f;

        [Header("Coin floor")]
        [Tooltip("The mounds' highest point over CutY (m); the floor stays under DressingTop, 1 m over CutY")]
        [Range(0f, .95f)] public float moundHeight = .8f;
        [Tooltip("About how far apart the mounds are (m)")]
        public float moundSize = 7f;
        [Tooltip("The coins' own glow (x RV_CoinFloor's emission); over about 1.6 the brightest coins bloom")]
        [Range(0f, 4f)] public float floorGlow = 1.85f;   // 12-02 (2): "바닥 좀 강하게 골드 빛이 나오게", was 1; R990 (3) "바닥 금빛을 약간만 낮춰" 2.2 -> 1.85

        [Header("Gold haze over the floor")]
        public bool haze = true;
        public Color hazeColor = new Color(1f, .64f, .26f);
        [Range(0f, .3f)] public float hazeStrength = .095f;   // 12-02 (2), was .08; R990 (3) .11 -> .095
        [Tooltip("How high over CutY the haze reaches (m)")]
        public float hazeTop = 5.5f;

        [Header("Rising motes and twinkles")]
        public bool motes = true;
        public bool twinkles = true;
        [Tooltip("Twinkles a second over the whole floor")]
        public float twinkleRate = 90f;

        readonly List<Object> made = new List<Object>();
        readonly List<Vector2> cells = new List<Vector2>();   // the floor's cell centres (content frame x, z)
        ParticleSystem twinkleSystem;
        float twinkleDue, cut;

        public static void AddTo(GameObject content)
        {
            if (Enabled && content.GetComponent<RoyalVaultGoldFloor>() == null) content.AddComponent<RoyalVaultGoldFloor>();
        }

        IEnumerator Start()
        {
            yield return null;   // CutBelow and the hall's pieces have run
            var dressing = GetComponent<RoyalVaultDressing>();
            if (dressing == null) yield break;
            cut = RoyalVaultDressing.CutY;
            int taken = TakeChessboard(out string where);
            var rects = Rooms();
            int chunks = BuildFloor(rects);
            var box = rects[0];
            foreach (var r in rects) box = Rect.MinMaxRect(Mathf.Min(box.xMin, r.xMin), Mathf.Min(box.yMin, r.yMin), Mathf.Max(box.xMax, r.xMax), Mathf.Max(box.yMax, r.yMax));
            if (haze) Haze(box);
            if (motes) Motes(box);
            if (twinkles) Twinkles();
            Debug.Log("[금고실 금빛 바닥] 체스판 삼각형 " + taken + "개(" + where + ")를 빼고 금화 바닥 " + cells.Count + "칸(" + chunks + "조각)"
                      + (haze ? " · 금빛 안개" : "") + (motes ? " · 떠오르는 금빛" : "") + (twinkles ? " · 반짝임" : ""));
        }

        void OnDestroy()
        {
            foreach (var o in made)
                if (o != null) Destroy(o);
            made.Clear();
        }

        // ------------------------------------------------------------------ the chessboard out

        // Every flat triangle at CutY in the vault's drawn meshes goes (a copy of the mesh is drawn instead): the hall
        // model's chessboard and gold seams, and any cap CutBelow left there. Moving parts and this floor's own pieces are
        // left alone (the coin floor is laid over it anyway, 3 cm up: this only spares the depth test). `where` names the meshes.
        int TakeChessboard(out string where)
        {
            int taken = 0;
            var names = new List<string>();
            var toContent = transform.worldToLocalMatrix;
            foreach (var mf in GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                if (mesh == null || !mesh.isReadable || mf.name.StartsWith("RV gold floor", System.StringComparison.Ordinal)
                    || mf.GetComponentInParent<ChessFight.Gameplay.Obstacle>(true) != null
                    || RoyalVaultDressing.InGuardArch(mf.transform)                // a guard arch's mouth floor sits at CutY too
                    || RoyalVaultDressing.InBoardHoard(mf.transform)) continue;    // and the board hoard's bed stands on it
                var m = toContent * mf.transform.localToWorldMatrix;
                var v = mesh.vertices;
                var p = new Vector3[v.Length];
                for (int i = 0; i < v.Length; i++) p[i] = m.MultiplyPoint3x4(v[i]);
                var subs = new int[mesh.subMeshCount][];
                int here = 0;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    if (mesh.GetTopology(s) != MeshTopology.Triangles) { subs[s] = null; continue; }
                    var t = mesh.GetTriangles(s);
                    var keep = new List<int>(t.Length);
                    for (int i = 0; i + 2 < t.Length; i += 3)
                    {
                        Vector3 a = p[t[i]], b = p[t[i + 1]], c = p[t[i + 2]];
                        if (Mathf.Abs(a.y - cut) < FlatWithin && Mathf.Abs(b.y - cut) < FlatWithin && Mathf.Abs(c.y - cut) < FlatWithin)
                        {
                            here++;
                            continue;
                        }
                        keep.Add(t[i]); keep.Add(t[i + 1]); keep.Add(t[i + 2]);
                    }
                    subs[s] = keep.ToArray();
                }
                if (here == 0) continue;
                var copy = Instantiate(mesh);
                copy.name = mesh.name + " (no chessboard)";
                for (int s = 0; s < subs.Length; s++)
                    if (subs[s] != null) copy.SetTriangles(subs[s], s, false);
                copy.RecalculateBounds();
                mf.sharedMesh = copy;
                made.Add(copy);
                taken += here;
                if (names.Count < 6) names.Add(mf.name + " " + here);
            }
            where = string.Join(", ", names);
            return taken;
        }

        // The pit's floor, from the vault's own measures (content frame x, z), not from the old chessboard: CutBelow had
        // already dropped whole rows of it (tiles a hair under CutY in the world count as wholly under it), and a floor laid
        // only where the chessboard was left those rows open - looking down showed the sky (the user, 12-02 (2): "여기
        // 채워주고"). The hall from the south wall to the north wall, the mint hall to the door wall, then the board's shaft
        // and the runout as far as RvHall's floor went (BoardZ1 + 8), each wall to wall.
        static List<Rect> Rooms()
        {
            float hallX = (float)R.HallX1, mintX = (float)R.MintHallHalf, boardX = (float)R.BoardX1;
            float south = (float)R.SouthWallZ1, north = (float)R.NorthWallZ0, door = (float)R.DoorWallZ1, end = (float)R.BoardZ1 + 8f;
            return new List<Rect>
            {
                Rect.MinMaxRect(-hallX, south, hallX, north),
                Rect.MinMaxRect(-mintX, north, mintX, door),
                Rect.MinMaxRect(-boardX, door, boardX, end),
            };
        }

        // ------------------------------------------------------------------ the coin floor

        // The mounds: two layers of Perlin noise, flat between them (the coins spill level), smooth to the top; flat over a
        // guard arch's spill (its heap and chests lie on the floor there, RoyalVaultDressing.GuardArchFlatten) and under the
        // board hoard (its own coin bed covers the shaft, RoyalVaultDressing.BoardHoardFlatten).
        float Mound(float x, float z)
        {
            float s = 1f / Mathf.Max(1f, moundSize);
            float n = Mathf.PerlinNoise(x * s + 13.1f, z * s + 7.7f) * .65f + Mathf.PerlinNoise(x * s * 2.3f + 3.3f, z * s * 2.3f + 41.2f) * .35f;
            n = Mathf.Clamp01((n - .32f) / .5f);
            return Mathf.Min(moundHeight, .95f) * n * n * (3f - 2f * n) * RoyalVaultDressing.GuardArchFlatten(x, z)
                   * RoyalVaultDressing.BoardHoardFlatten(x, z);
        }

        Vector3 Normal(float x, float z)
        {
            const float e = .25f;
            float dx = (Mound(x + e, z) - Mound(x - e, z)) / (2f * e), dz = (Mound(x, z + e) - Mound(x, z - e)) / (2f * e);
            return new Vector3(-dx, 1f, -dz).normalized;
        }

        // Each room a grid of at most Cell-square cells with its edges exactly on the room's (no gap at a wall's foot, nothing
        // past its outer face), cut in ChunkMetres pieces along the way; the mounds run on across the rooms' seams.
        int BuildFloor(List<Rect> rooms)
        {
            var lib = Resources.Load<Material>(FloorMaterial);
            if (lib == null)
            {
                Debug.LogWarning("[금고실 금빛 바닥] 재질이 없습니다: " + FloorMaterial);
                return 0;
            }
            var mat = new Material(lib) { name = lib.name + " (vault)" };
            if (mat.HasProperty("_EmissionColor")) mat.SetColor("_EmissionColor", lib.GetColor("_EmissionColor") * floorGlow);
            made.Add(mat);
            // the guard arches' coin heaps (slot coin_floor, the library material) glow as the floor does
            foreach (var r in GetComponentsInChildren<Renderer>(true))
            {
                var shared = r.sharedMaterials;
                bool swap = false;
                for (int i = 0; i < shared.Length; i++)
                    if (shared[i] == lib) { shared[i] = mat; swap = true; }
                if (swap) r.sharedMaterials = shared;
            }
            int chunks = 0;
            foreach (var room in rooms)
            {
                int nx = Mathf.Max(1, Mathf.CeilToInt(room.width / Cell));
                float dx = room.width / nx;
                for (float z0 = room.yMin; z0 < room.yMax - .01f; z0 += ChunkMetres)
                {
                    float z1 = Mathf.Min(room.yMax, z0 + ChunkMetres);
                    int nz = Mathf.Max(1, Mathf.CeilToInt((z1 - z0) / Cell));
                    float dz = (z1 - z0) / nz;
                    var verts = new List<Vector3>();
                    var normals = new List<Vector3>();
                    var uvs = new List<Vector2>();
                    var tris = new List<int>();
                    for (int iz = 0; iz <= nz; iz++)
                        for (int ix = 0; ix <= nx; ix++)
                        {
                            float x = room.xMin + ix * dx, z = z0 + iz * dz;
                            verts.Add(new Vector3(x, cut + Lift + Mound(x, z), z));
                            normals.Add(Normal(x, z));
                            uvs.Add(new Vector2(x / TileMetres, z / TileMetres));
                        }
                    for (int iz = 0; iz < nz; iz++)
                        for (int ix = 0; ix < nx; ix++)
                        {
                            cells.Add(new Vector2(room.xMin + (ix + .5f) * dx, z0 + (iz + .5f) * dz));
                            int a = iz * (nx + 1) + ix, b = a + nx + 1, c = b + 1, d = a + 1;
                            tris.Add(a); tris.Add(b); tris.Add(c);   // clockwise seen from above: the face looks up
                            tris.Add(a); tris.Add(c); tris.Add(d);
                        }
                    var mesh = new Mesh { name = "RV gold floor " + chunks };
                    if (verts.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
                    mesh.SetVertices(verts);
                    mesh.SetNormals(normals);
                    mesh.SetUVs(0, uvs);
                    mesh.SetTriangles(tris, 0);
                    mesh.RecalculateTangents();
                    mesh.RecalculateBounds();
                    made.Add(mesh);
                    var go = new GameObject("RV gold floor " + chunks);
                    go.transform.SetParent(transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = mesh;
                    var r = go.AddComponent<MeshRenderer>();
                    r.sharedMaterial = mat;
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = true;
                    chunks++;
                }
            }
            return chunks;
        }


        // ------------------------------------------------------------------ haze, motes, twinkles

        Texture2D Keep(Texture2D t)
        {
            made.Add(t);
            return t;
        }

        Material Additive(Texture tex, Color tint)
        {
            var m = LitMaterials.NewAdditiveParticles(tex, tint);
            if (m != null) made.Add(m);
            return m;
        }

        ParticleSystem MakeSystem(string name, Vector3 local, Material mat, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.transform.localPosition = local;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = max;
            main.startSpeed = 0f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static Gradient Fade(float inEnd, float outStart)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, inEnd), new GradientAlphaKey(1f, outStart), new GradientAlphaKey(0f, 1f) });
            return g;
        }

        // Big, faint gold billboards low over the floor: the pit fills with a warm mist that thins upward.
        void Haze(Rect box)
        {
            var mat = Additive(Keep(RoyalVaultLighting.SoftDot()), hazeColor * hazeStrength);
            if (mat == null) return;
            var ps = MakeSystem("Vault gold haze", new Vector3(box.center.x, cut + hazeTop * .45f, box.center.y), mat, 240);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(16f, 24f);
            main.startSize = new ParticleSystem.MinMaxCurve(5f, 9f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.prewarm = true;
            var em = ps.emission;
            em.rateOverTime = 12f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(Mathf.Max(1f, box.width - 3f), hazeTop * .9f, Mathf.Max(1f, box.height - 3f));
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-.08f, .08f);
            vel.y = new ParticleSystem.MinMaxCurve(.01f, .06f);
            vel.z = new ParticleSystem.MinMaxCurve(-.08f, .08f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(Fade(.25f, .7f));
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.maxParticleSize = 4f;   // a pawn falling through it: no screen-filling clamp pop
            ps.Play();
        }

        // Small gold sparks rising slowly off the coins and fading before the way (they never reach Ground).
        void Motes(Rect box)
        {
            var mat = Additive(Keep(RoyalVaultLighting.SoftDot()), new Color(1.8f, 1.25f, .5f));
            if (mat == null) return;
            var ps = MakeSystem("Vault rising gold", new Vector3(box.center.x, cut + .6f, box.center.y), mat, 900);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(7f, 11f);
            main.startSize = new ParticleSystem.MinMaxCurve(.04f, .09f);
            main.prewarm = true;
            var em = ps.emission;
            em.rateOverTime = 80f;   // 12-02 (2), was 50
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(Mathf.Max(1f, box.width - 2f), .6f, Mathf.Max(1f, box.height - 2f));
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-.05f, .05f);
            vel.y = new ParticleSystem.MinMaxCurve(.25f, .6f);
            vel.z = new ParticleSystem.MinMaxCurve(-.05f, .05f);
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = .2f;
            noise.frequency = .3f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = new ParticleSystem.MinMaxGradient(Fade(.15f, .55f));
            ps.Play();
        }

        // Star glints popping on the coins (Update emits them on the floor's own surface): mostly gold-white, some gems.
        void Twinkles()
        {
            var mat = Additive(Keep(RoyalVaultShow.Star()), new Color(3f, 2.7f, 2.2f));
            if (mat == null || cells.Count == 0) return;
            var ps = MakeSystem("Vault coin twinkles", Vector3.zero, mat, 300);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(.35f, .7f);
            main.startSize = new ParticleSystem.MinMaxCurve(.15f, .35f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * .5f);
            var colours = new Gradient { mode = GradientMode.Fixed };
            colours.SetKeys(new[]
            {
                new GradientColorKey(new Color(1f, .9f, .62f), .74f), new GradientColorKey(new Color(1f, .25f, .3f), .82f),
                new GradientColorKey(new Color(.3f, 1f, .5f), .9f), new GradientColorKey(new Color(.4f, .6f, 1f), .96f),
                new GradientColorKey(Color.white, 1f),
            }, new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            main.startColor = new ParticleSystem.MinMaxGradient(colours) { mode = ParticleSystemGradientMode.RandomColor };
            var em = ps.emission;
            em.enabled = false;   // Update places each one on the coins
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(.35f, 1f), new Keyframe(1f, 0f)));
            ps.Play();
            twinkleSystem = ps;
        }

        void Update()
        {
            if (twinkleSystem == null || cells.Count == 0) return;
            twinkleDue += Time.deltaTime * twinkleRate;
            int n = Mathf.Min(20, (int)twinkleDue);
            twinkleDue -= n;
            var p = new ParticleSystem.EmitParams { applyShapeToPosition = false };
            for (int i = 0; i < n; i++)
            {
                var c = cells[Random.Range(0, cells.Count)];
                float x = c.x + Random.Range(-.5f, .5f) * Cell, z = c.y + Random.Range(-.5f, .5f) * Cell;
                p.position = transform.TransformPoint(new Vector3(x, cut + Lift + Mound(x, z) + .04f, z));
                twinkleSystem.Emit(p, 1);
            }
        }
    }
}
