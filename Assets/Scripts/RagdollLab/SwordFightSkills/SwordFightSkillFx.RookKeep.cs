using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 성채검 (개편판, the rook's third skill) as it is seen since 2026-12-31 (the user: "룩 성채검 스킬은 칼이 커지고 파츠별로
    /// 장착되는 연출과 vfx를 더 멋있게 표현 해줘"). A blade of light grows out of his sword and a castle is built round it:
    /// <list type="bullet">
    /// <item>the plan of the great sword is drawn up in lines of light, and grit rises off the board toward it;</item>
    /// <item>part by part, faster and faster, the keep flies in out of the floor - two towers, a gatehouse on either face, four
    /// courses of wall in halves with a gold band driven over each joint, the spearhead last - and each slams shut on the light:
    /// sparks, a ring out of the joint, the joint still hot;</item>
    /// <item>the light runs from the gate to the point and every window comes on; he lays it down to his right;</item>
    /// <item>the half circle is swept: the great sword itself goes round at the judged angle, pictures of it behind it, fire in
    /// the air, its point grinding a line into the board;</item>
    /// <item>it comes apart from the point down, falls and burns away. Struck before the sweep, it blows apart.</item>
    /// </list>
    /// All of it is drawn from the skill's state and its clock (every screen has them: SwordWire); no rule and no number is
    /// touched by it. The parts are plain lit models (Resources/SwordFightSkillFx/RookKeep, Tools/make-sword-keep.py), his
    /// team's stone; the light is ChessFight/Sword Keep in the rook's own colours. No sounds yet. Not seen in Unity by the user
    /// yet.
    /// </summary>
    public partial class SwordFightSkillFx
    {
        static readonly int KeepLightId = Shader.PropertyToID("_Light"), KeepHeatId = Shader.PropertyToID("_Heat"),
            KeepCutId = Shader.PropertyToID("_Cut"), KeepBurnId = Shader.PropertyToID("_Burn"), KeepSeamId = Shader.PropertyToID("_Seam"),
            KeepSeamHeatId = Shader.PropertyToID("_SeamHeat"), KeepRunId = Shader.PropertyToID("_Run"),
            KeepRunHeatId = Shader.PropertyToID("_RunHeat"), KeepFrontId = Shader.PropertyToID("_Front"),
            KeepBackId = Shader.PropertyToID("_Back"), KeepScanId = Shader.PropertyToID("_Scan"),
            KeepRoomId = Shader.PropertyToID("_Room"), KeepDriftId = Shader.PropertyToID("_Drift"), KeepCutoffId = Shader.PropertyToID("_Cutoff");

        /// <summary>How long the great sword is from the hand (m).</summary>
        const float KeepLong = 4.45f;
        /// <summary>How long a part is on its way (s), and the last of it, the slam.</summary>
        const float KeepFlight = 0.46f, KeepSlam = 0.065f;

        /// <summary>A part of the keep where it belongs, in the sword's own space (x across, y out of its flat, z up the blade).</summary>
        sealed class KeepSeat
        {
            public Mesh mesh;
            public Vector3 at, scale, mount;   // mount: the way it is driven in from
            public Quaternion turn;
            public float shut, seam, hover;    // when (s into the windup), the joint it closes (m up the blade), from how far
            public int beat;
            public bool leads;                 // the one of its beat that the sparks and the ring are thrown for
        }

        Material matKeepGlow, matKeepGhost, matKeepCore, matKeepArc, matKeepGroove, matKeepRing, matKeepStreak, keepWhite, keepBlack;
        Mesh meshKeepWhole, meshKeepCore, meshKeepFan;
        List<KeepSeat> keepSeats;
        bool keepLooked;

        /// <summary>The rook's materials and meshes, made once; false if the shader or the model is missing.</summary>
        bool KeepReady()
        {
            if (keepLooked) return keepSeats != null;
            keepLooked = true;
            var shader = Shader.Find("ChessFight/Sword Keep");
            if (shader == null) shader = Resources.Load<Shader>("SwordFightSkillFx/SwordKeep");
            var model = Resources.Load<GameObject>("SwordFightSkillFx/RookKeep/RookKeep");
            keepWhite = Resources.Load<Material>("SwordFightSkillFx/RookKeep/RookKeep_White");
            keepBlack = Resources.Load<Material>("SwordFightSkillFx/RookKeep/RookKeep_Black");
            if (shader == null || !shader.isSupported || model == null || keepWhite == null || keepBlack == null) return false;
            Material Made(string look)
            {
                var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "Sword keep " + look };
                m.EnableKeyword(look);
                m.mainTexture = keepWhite.mainTexture;   // its alpha: both teams' are the same
                return m;
            }
            matKeepGlow = Made("KEEP_GLOW");
            matKeepGhost = Made("KEEP_GHOST");
            matKeepCore = Made("KEEP_CORE");
            matKeepArc = Made("KEEP_ARC");
            matKeepGroove = Made("KEEP_GROOVE");
            matKeepRing = Made("KEEP_RING");
            matKeepStreak = Made("KEEP_STREAK");
            var seats = new List<KeepSeat>();
            var whole = new List<CombineInstance>();
            // The model stands along +Y (as the swords' do): turned so the blade runs along +Z.
            var stand = Matrix4x4.Rotate(Quaternion.Euler(90f, 0f, 0f)) * model.transform.worldToLocalMatrix;
            foreach (var shape in model.GetComponentsInChildren<MeshFilter>(true))
            {
                if (shape.sharedMesh == null) continue;
                var m = stand * shape.transform.localToWorldMatrix;
                var seat = new KeepSeat { mesh = shape.sharedMesh, at = m.MultiplyPoint3x4(Vector3.zero), turn = m.rotation, scale = m.lossyScale };
                SeatOf(shape.name, seat);
                seats.Add(seat);
                if (shape.sharedMesh.isReadable) whole.Add(new CombineInstance { mesh = shape.sharedMesh, transform = m });
            }
            if (seats.Count == 0) return false;
            seats.Sort((a, b) => a.shut.CompareTo(b.shut));
            meshKeepWhole = new Mesh { name = "Rook's keep (whole)", hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 };
            if (whole.Count > 0) meshKeepWhole.CombineMeshes(whole.ToArray(), true, true);
            meshKeepCore = KeepCoreMesh();
            meshKeepFan = KeepFanMesh();
            keepSeats = seats;
            return true;
        }

        /// <summary>When and from where a part comes (its name: K, its beat, then what it is).</summary>
        static void SeatOf(string name, KeepSeat s)
        {
            s.beat = name.Length > 1 && char.IsDigit(name[1]) ? name[1] - '0' : 0;
            float at = SwordFightSkills.RookBeats[Mathf.Clamp(s.beat, 0, SwordFightSkills.RookBeats.Length - 1)].at;
            if (name.Contains("Tower"))
            {
                s.mount = new Vector3(Mathf.Sign(s.at.x), 0f, 0f); s.hover = 0.75f; s.seam = 0.32f;
                s.leads = s.at.x > 0f;
                s.shut = at - (s.at.x > 0f ? 0f : 0.04f);
            }
            else if (name.Contains("Gate"))
            {
                s.mount = new Vector3(0f, Mathf.Sign(s.at.y), 0f); s.hover = 0.65f; s.seam = 0.68f;
                s.leads = s.at.y > 0f;
                s.shut = at - (s.at.y > 0f ? 0f : 0.03f);
            }
            else if (name.Contains("Band"))
            {
                s.mount = new Vector3(0f, 0f, 1f); s.hover = 0.60f; s.seam = s.at.z;
                s.shut = at + 0.05f;
            }
            else if (name.Contains("Half"))
            {
                s.mount = new Vector3(Mathf.Sign(s.at.x), 0f, 0f); s.hover = 0.60f; s.seam = s.at.z - 0.34f;
                s.leads = s.at.x > 0f;
                s.shut = at;
            }
            else
            {
                s.mount = new Vector3(0f, 0f, 1f); s.hover = 1.0f; s.seam = 3.50f;
                s.leads = true;
                s.shut = at;
            }
        }

        void WarmKeep(System.Action<Material, Mesh> pair)
        {
            if (!KeepReady()) return;
            foreach (var m in new[] { keepWhite, keepBlack, matKeepGlow, matKeepGhost }) pair(m, keepSeats[0].mesh);
            pair(matKeepGhost, meshKeepWhole);
            pair(matKeepCore, meshKeepCore);
            pair(matKeepArc, meshKeepFan);
            pair(matKeepGroove, meshKeepFan);
            pair(matKeepRing, kit.meshQuad);
            pair(matKeepStreak, kit.meshQuad);
        }

        void DestroyKeepParts()
        {
            foreach (var m in new[] { matKeepGlow, matKeepGhost, matKeepCore, matKeepArc, matKeepGroove, matKeepRing, matKeepStreak }) if (m != null) Destroy(m);
            foreach (var m in new[] { meshKeepWhole, meshKeepCore, meshKeepFan }) if (m != null) Destroy(m);
        }

        /// <summary>The blade of light, one metre of it along +Z, coming to a point: it fills the slot down the middle of the walls.</summary>
        static Mesh KeepCoreMesh()
        {
            const int Round = 12;
            var rows = new[] { (0f, 0.8f), (0.02f, 1f), (0.90f, 0.92f), (0.965f, 0.5f), (1f, 0f) };
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int j = 0; j < rows.Length; j++)
                for (int i = 0; i <= Round; i++)
                {
                    float a = i * Mathf.PI * 2f / Round, c = Mathf.Cos(a), s = Mathf.Sin(a);
                    v.Add(new Vector3(c * 0.047f * rows[j].Item2, s * 0.084f * rows[j].Item2, rows[j].Item1));
                    n.Add(new Vector3(c, s, 0f));
                    uv.Add(new Vector2(i / (float)Round, rows[j].Item1));
                    if (i == Round || j == rows.Length - 1) continue;
                    int k = j * (Round + 1) + i;
                    t.AddRange(new[] { k, k + 1, k + Round + 1, k + Round + 1, k + 1, k + Round + 2 });
                }
            var m = new Mesh { name = "Rook's keep (light)", hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>The half circle ahead (+Z) with him at its middle, out to 1: x from his right (uv.x 0) round to his left (1),
        /// a metre up at the middle and none at the rim (the great sword's own slope, once it is scaled).</summary>
        static Mesh KeepFanMesh()
        {
            const int Round = 72, Out = 6;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= Round; i++)
            {
                float u = i / (float)Round, a = Mathf.PI * u;
                for (int j = 0; j <= Out; j++)
                {
                    float r = Mathf.Lerp(0.06f, 1f, j / (float)Out);
                    v.Add(new Vector3(Mathf.Cos(a) * r, 1f - r, Mathf.Sin(a) * r));
                    n.Add(Vector3.up);
                    uv.Add(new Vector2(u, r));
                    if (i == Round || j == Out) continue;
                    int k = i * (Out + 1) + j;
                    t.AddRange(new[] { k, k + 1, k + Out + 1, k + Out + 1, k + 1, k + Out + 2 });
                }
            }
            var m = new Mesh { name = "Rook's keep (sweep)", hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>One thing drawn with the rook's shader: its own object, its numbers set each frame.</summary>
        sealed class KeepLight
        {
            public readonly Transform t;
            readonly MeshRenderer r;
            public readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

            public KeepLight(Kit kit, Material material, Mesh mesh, string name)
            {
                var go = new GameObject(name);
                go.transform.SetParent(kit.root, false);
                t = go.transform;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.enabled = false;   // nothing until it is laid and painted
                block.SetFloat(ThirdSeedId, Random.Range(0f, 40f));
            }

            /// <summary>Its look this frame (the colours too: SkillTeamTint reddens what was set this frame).</summary>
            public void Show(float alpha, Kit.Palette pal, float clock) =>
                Show(alpha, KeepEdge(pal), KeepTimes(Color.Lerp(pal.light, Color.white, 0.25f), 1.5f), KeepTimes(pal.deep, 0.5f), clock);

            public void Show(float alpha, Color edge, Color lip, Color deep, float clock)
            {
                if (r == null) return;
                bool on = alpha > 0.004f;
                if (r.enabled != on) r.enabled = on;
                if (!on) return;
                block.SetColor(ThirdEdgeId, edge);
                block.SetColor(ThirdLipId, lip);
                block.SetColor(ThirdDeepId, deep);
                block.SetFloat(ThirdAlphaId, Mathf.Clamp01(alpha));
                block.SetFloat(ThirdClockId, clock);
                r.SetPropertyBlock(block);
            }

            public void Destroy()
            {
                if (t != null) Object.Destroy(t.gameObject);
            }
        }

        /// <summary>His own colour lit from inside: a hearth behind his stones, not a white lamp.</summary>
        static Color KeepEdge(Kit.Palette pal) => KeepTimes(Color.Lerp(pal.main, new Color(1f, 0.60f, 0.27f), 0.62f), 1.45f);
        static Color KeepTimes(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

        /// <summary>One part of the keep on its way, in its place, or coming off.</summary>
        sealed class KeepPart
        {
            public KeepSeat seat;
            public Transform stone;
            public MeshRenderer stoneDrawn;
            public readonly MaterialPropertyBlock stoneBlock = new MaterialPropertyBlock();
            public KeepLight glow;
            public KeepStreak streak;
            public Vector3 from, bend, at, speed, axis;
            public Quaternion tumble, turn;
            public float spin, looseAt = -1f, shutAt, off = float.MaxValue;
            public bool flying, shut, loose, landed, shown;
        }

        /// <summary>The light a part draws behind it: where it has been in the last moments, a ribbon turned to the eye.</summary>
        sealed class KeepStreak
        {
            const int Most = 14;
            const float Lasts = 0.17f;
            readonly List<(Vector3 at, float when)> been = new List<(Vector3, float)>();
            readonly Mesh mesh;
            readonly KeepLight light;
            readonly Vector3[] v = new Vector3[Most * 2], n = new Vector3[Most * 2];
            readonly Vector2[] uv = new Vector2[Most * 2];

            public KeepStreak(Kit kit, Material material)
            {
                mesh = new Mesh { name = "Rook keep (streak)", hideFlags = HideFlags.HideAndDontSave };
                mesh.MarkDynamic();
                var t = new int[(Most - 1) * 6];
                for (int i = 0; i < Most - 1; i++)
                {
                    int k = i * 6, a = i * 2;
                    t[k] = a; t[k + 1] = a + 1; t[k + 2] = a + 2; t[k + 3] = a + 2; t[k + 4] = a + 1; t[k + 5] = a + 3;
                }
                mesh.vertices = v; mesh.normals = n; mesh.uv = uv; mesh.triangles = t;
                light = new KeepLight(kit, material, mesh, "Rook keep (streak)");
            }

            /// <summary>One frame: on to <paramref name="head"/> (null: it draws no further and what is there fades).</summary>
            public void Step(Vector3? head, float now, Vector3 eye, float wide, Kit.Palette pal, float alpha)
            {
                if (head is Vector3 h && (been.Count == 0 || (been[been.Count - 1].at - h).sqrMagnitude > 1e-4f)) been.Add((h, now));
                while (been.Count > 0 && (now - been[0].when > Lasts || been.Count > Most)) been.RemoveAt(0);
                if (been.Count < 2 || light.t == null) { light.Show(0f, pal, now); return; }
                light.t.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                for (int i = 0; i < Most; i++)
                {
                    int k = Mathf.Min(i, been.Count - 1);
                    Vector3 p = been[k].at, way = been[Mathf.Min(k + 1, been.Count - 1)].at - been[Mathf.Max(k - 1, 0)].at;
                    Vector3 across = Vector3.Cross(way, eye - p);
                    across = across.sqrMagnitude > 1e-8f ? across.normalized : Vector3.up;
                    float fresh = 1f - Mathf.Clamp01((now - been[k].when) / Lasts);
                    v[i * 2] = p - across * (wide * (0.35f + 0.65f * fresh));
                    v[i * 2 + 1] = p + across * (wide * (0.35f + 0.65f * fresh));
                    uv[i * 2] = new Vector2(fresh, -1f);
                    uv[i * 2 + 1] = new Vector2(fresh, 1f);
                }
                mesh.vertices = v;
                mesh.uv = uv;
                mesh.RecalculateBounds();
                light.Show(alpha, pal, now);
            }

            public void Destroy()
            {
                light.Destroy();
                if (mesh != null) Object.Destroy(mesh);
            }
        }

        /// <summary>A bit of grit off the board on its way up to the sword.</summary>
        sealed class KeepGrit
        {
            public Kit.Prop prop;
            public Vector3 from, axis;
            public float leaves, takes, size, up, turns;
        }

        static readonly string[] KeepKeys = { "rook keep 0", "rook keep 1", "rook keep 2", "rook keep 3" };

        static Color KeepStone(SwordFightSkills s) => s.Pawn != null && s.Pawn.Team == ChessFight.Gameplay.Teams.Black ? new Color(0.11f, 0.11f, 0.125f) : new Color(0.80f, 0.74f, 0.62f);

        Kit.Fx MakeRookKeep(SwordFightSkills s)
        {
            var T = SwordFightSkills.Third;
            float pace = T.rookWindup / 1.5f, sweepAt = T.rookWindup, sweptAt = T.rookWindup + T.rookSweep;
            bool black = s.Pawn.Team == ChessFight.Gameplay.Teams.Black;
            Color stone = KeepStone(s);
            var fanMaterial = ThirdMoreMaterial();
            var fan = fanMaterial != null ? new MoreQuad(kit, fanMaterial, "Rook keep (fan)") : null;
            var parts = new List<KeepPart>();
            foreach (var seat in keepSeats)
            {
                var go = new GameObject("Rook keep (" + seat.mesh.name + ")");
                go.transform.SetParent(kit.root, false);
                go.AddComponent<MeshFilter>().sharedMesh = seat.mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = black ? keepBlack : keepWhite;
                r.enabled = false;
                parts.Add(new KeepPart { seat = seat, stone = go.transform, stoneDrawn = r, glow = new KeepLight(kit, matKeepGlow, seat.mesh, "Rook keep (glow)"),
                    streak = new KeepStreak(kit, matKeepStreak) });
            }
            var plan = new KeepLight(kit, matKeepGhost, meshKeepWhole, "Rook keep (plan)");
            var core = new KeepLight(kit, matKeepCore, meshKeepCore, "Rook keep (light)");
            var air = new KeepLight(kit, matKeepCore, meshKeepCore, "Rook keep (light's air)");
            var arc = new KeepLight(kit, matKeepArc, meshKeepFan, "Rook keep (sweep)");
            var groove = new KeepLight(kit, matKeepGroove, meshKeepFan, "Rook keep (groove)");
            var behind = new KeepLight[5];
            for (int i = 0; i < behind.Length; i++) behind[i] = new KeepLight(kit, matKeepGhost, meshKeepWhole, "Rook keep (behind)");
            var lampGo = new GameObject("Rook keep (lamp)");
            lampGo.transform.SetParent(kit.root, false);
            var lamp = lampGo.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.shadows = LightShadows.None;
            lamp.range = 5.5f;
            lamp.intensity = 0f;
            var grit = new List<KeepGrit>();

            // Seconds since the windup began (the sweep is at sweepAt); how long it has been let go of (called off or over).
            float t = 0f, last = -1f, gone = -1f, goneAt = 0f, flash = 0f;
            Vector3 ahead = Kit.FlatDir(s.ThirdDir, Vector3.forward), feet = Kit.FloorUnder(s.Pawn.Hips.position, 1.5f), grip = s.Pawn.Hips.position;
            Quaternion turn = Quaternion.LookRotation(ahead);
            Vector4 room = new Vector4(-1e4f, -1e4f, 1e4f, 1e4f);
            var board = SwordFightEdgeFloor.Current;
            if (board != null && board.Found) room = new Vector4(board.Area.xMin, board.Area.yMin, board.Area.xMax, board.Area.yMax);
            int sprayed = -1;
            // He walks as he sweeps: where his feet were as it began, and at each picture left behind.
            Vector3 sweptFrom = feet;
            var stood = new Vector3[behind.Length];
            var stands = new bool[behind.Length];

            bool Passed(float when) => last < when && t >= when;

            var fx = new Kit.Fx();
            fx.step = (x, d) =>
            {
                bool held = kit.Held(x) && s != null && s.Pawn != null && s.ThirdStage != SfThird.None && gone < 0f;
                last = t;
                t += d;
                if (held)
                {
                    float now = s.ThirdStage == SfThird.Windup ? Mathf.Min(s.ThirdTime, T.rookWindup - 1e-3f)
                        : s.ThirdStage == SfThird.Active ? sweepAt + Mathf.Min(s.ThirdTime, T.rookSweep) : sweptAt + s.ThirdTime;
                    // The physics clock steps, a picture runs: on by the frame, never far from it, never back.
                    t = Mathf.Max(last, Mathf.Clamp(t, now, now + 0.025f));
                    if (s.ThirdStage == SfThird.Windup) t = Mathf.Min(t, sweepAt - 1e-3f);
                    ahead = Kit.FlatDir(s.ThirdDir, ahead);
                    if (s.ThirdStage != SfThird.Recovery) feet = Kit.FloorUnder(s.Pawn.Hips.position, 1.5f);   // (under the body as it is drawn)
                    var sword = s.Fighter != null ? s.Fighter.SwordTransform : null;
                    if (sword != null)
                    {
                        grip = sword.position;
                        Vector3 own = t < sweepAt ? SwordFightSkills.RookKeepBlade(t, ahead, sword.forward) : SwordFightSkills.RookSweepBlade((t - sweepAt) / Mathf.Max(0.02f, T.rookSweep), ahead);
                        // (Its last way home is the hand's: what still hangs on it goes with it.)
                        Vector3 way = Vector3.Slerp(own, sword.forward, t < sweepAt ? 1f - Mathf.Clamp01((t - 0.3f) / 0.2f) : Mathf.Clamp01((t - sweptAt) / 0.12f));
                        turn = Quaternion.LookRotation(way, Vector3.up);
                    }
                }
                else
                {
                    if (gone < 0f) { gone = 0f; goneAt = t; }
                    gone += d;
                }
                bool off = gone >= 0f && goneAt < sweepAt;          // struck out of it (or called off) before the sweep
                float left = off ? 1f - Mathf.Clamp01(gone / 0.25f) : 1f;
                if (off ? gone > 1.25f : t > sweptAt + 1.6f) return false;

                var pal = PieceColors(PieceKind.Rook);
                var cam = ViewCamera;
                Vector3 eye = cam != null ? cam.transform.position : feet + Vector3.up * 4f - ahead * 4f;
                Vector3 blade = turn * Vector3.forward, side = Vector3.Cross(Vector3.up, ahead);
                float sweep = Mathf.Clamp01((t - sweepAt) / Mathf.Max(0.02f, T.rookSweep));
                bool sweeping = !off && t >= sweepAt;
                if (!sweeping) sweptFrom = feet;
                Vector4 drift = feet - sweptFrom;
                drift.w = Mathf.Max(sweep, 1e-3f);
                float clock = t + 10f;
                flash = Mathf.MoveTowards(flash, 0f, d * 6f);

                // The warning on the floor: the half circle he is about to sweep.
                if (fan != null)
                {
                    float over = sweeping ? 1f - Mathf.Clamp01((t - sweptAt) / 0.25f) : 1f;
                    fan.Lay(feet + Vector3.up * ThirdLift, ahead, T.rookRadius);
                    fan.Paint(MoreFan, Mathf.Clamp01(t / sweepAt), Mathf.Clamp01(t / 0.12f) * over * left, pal, ThirdReach, 0f, x.age);
                }

                // The blade of light, out of his sword; it goes back into the hand at the end.
                float grown = Kit.EaseOutBack((t - 0.10f * pace) / (0.34f * pace));
                float back = Mathf.Clamp01((t - sweptAt - 0.12f) / 0.32f);
                float length = Mathf.Lerp(0.6f, KeepLong - 0.32f, grown) * (1f - 0.85f * back * back);
                float lit = Mathf.Clamp01((t - 0.06f) / 0.1f) * (1f - back) * left;
                float full = Mathf.Clamp01((t - 1.17f * pace) / 0.12f);
                core.t.SetPositionAndRotation(grip + blade * 0.12f, turn);
                core.t.localScale = new Vector3(1f, 1f, length);
                core.block.SetFloat(KeepHeatId, 0.25f + 0.6f * full + flash * 0.6f);
                core.block.SetFloat(KeepScanId, 0f);
                core.Show(lit, pal, clock);
                float swell = 1f + 0.25f * flash + 0.5f * (1f - Mathf.Clamp01((t - 0.1f) / 0.3f));
                air.t.SetPositionAndRotation(grip + blade * 0.05f, turn);
                air.t.localScale = new Vector3(4.6f * swell, 2.6f * swell, length + 0.12f);
                air.block.SetFloat(KeepHeatId, 0.1f);
                air.block.SetFloat(KeepScanId, 1f);
                air.Show(lit * Mathf.Lerp(0.85f, 0.35f, Mathf.Clamp01((t - 0.4f) / 0.7f)), pal, clock);

                // The plan, drawn up ahead of the parts.
                float drawn = Mathf.Lerp(-0.2f, KeepLong + 0.3f, Mathf.Clamp01((t - 0.16f * pace) / (0.42f * pace)));
                float built = -0.3f;
                foreach (var p in parts) if (p.shut) built = Mathf.Max(built, p.seat.at.z + 0.1f);
                plan.t.SetPositionAndRotation(grip, turn);
                plan.block.SetFloat(KeepFrontId, drawn);
                plan.block.SetFloat(KeepBackId, built);
                plan.block.SetFloat(KeepScanId, 1f);
                plan.block.SetFloat(KeepRunId, -9f);
                plan.Show(t < 1.2f * pace ? 0.75f * left : 0f, pal, clock);

                StepGrit(grit, s, x, t, pace, feet, ahead, grip, turn, off, stone);

                // The parts.
                float runs = Mathf.Clamp01((t - 1.18f * pace) / (0.17f * pace));
                foreach (var p in parts)
                {
                    float shutAt = p.seat.shut * pace;
                    if (!p.loose)
                    {
                        if (off) KeepLoose(p, t, (p.at - feet) * 1.6f + Vector3.up * Random.Range(2.2f, 4.2f) + Random.insideUnitSphere * 1.6f, d);
                        else
                        {
                            KeepFly(p, t, shutAt, pace, feet, ahead, side, grip, turn);
                            if (p.flying && !p.shut && t >= shutAt)
                            {
                                p.shut = true;
                                p.shutAt = t;
                                KeepShut(s, p, grip, turn, pal, stone, t < shutAt + 0.2f);
                                if (p.seat.leads) flash = Mathf.Max(flash, p.seat.beat >= 6 ? 1f : 0.45f + 0.05f * p.seat.beat);
                            }
                            // From the point down, once the sweep is through.
                            float comes = sweptAt + 0.05f + 0.30f * (1f - Mathf.Clamp01(p.seat.at.z / 4f)) + (p.seat.at.x > 0.05f ? 0.02f : 0f);
                            if (p.shut && t >= comes)
                                KeepLoose(p, t, -ahead * (0.9f + 0.85f * p.seat.at.z) - side * 0.6f + Vector3.up * Random.Range(1.1f, 2.2f) + Random.insideUnitSphere * 0.7f, d);
                        }
                    }
                    if (p.loose) KeepFall(p, d, stone);
                    KeepDraw(p, t, off, pal, clock, runs, full, sweeping ? 1f - Mathf.Clamp01((t - sweptAt) / 0.2f) : 0f, eye);
                }

                // The sweep: the picture of it left standing at each fifth, fire in the air, a line ground into the board.
                for (int i = 0; i < behind.Length; i++)
                {
                    float share = 0.08f + 0.2f * i, since = (sweep - share) * T.rookSweep + Mathf.Max(0f, t - sweptAt);
                    bool on = sweeping && sweep >= share;
                    if (on && !stands[i]) { stands[i] = true; stood[i] = feet; }
                    behind[i].t.SetPositionAndRotation(on ? grip + stood[i] - feet : grip, Quaternion.LookRotation(SwordFightSkills.RookSweepBlade(share, ahead), Vector3.up));
                    behind[i].block.SetFloat(KeepScanId, 0f);
                    float dies = 1f - Mathf.Clamp01(since / 0.24f);
                    behind[i].Show(on ? 0.55f * dies * dies : 0f, pal, clock);
                }
                float reach = T.rookRadius * 1.01f, high = Mathf.Max(0.3f, grip.y - feet.y);
                arc.t.SetPositionAndRotation(feet + Vector3.up * 0.20f, Quaternion.LookRotation(ahead));
                arc.t.localScale = new Vector3(reach, high - 0.20f, reach);
                arc.block.SetVector(KeepDriftId, drift);
                arc.block.SetFloat(KeepFrontId, sweep * 1.001f + Mathf.Max(0f, t - sweptAt) * 1.1f);
                arc.block.SetFloat(KeepBackId, Mathf.Clamp01((t - sweptAt) / 0.42f) * 1.05f);
                arc.Show(sweeping && t < sweptAt + 0.45f ? GameSettings.FlashScale : 0f, pal, clock);
                float heals = Mathf.Clamp01((t - sweptAt - 0.75f) / 0.75f);
                groove.t.SetPositionAndRotation(feet + Vector3.up * 0.022f, Quaternion.LookRotation(ahead));
                groove.t.localScale = new Vector3(T.rookRadius, 0f, T.rookRadius);
                groove.block.SetFloat(KeepFrontId, sweep);
                groove.block.SetFloat(KeepHeatId, 1.1f * (1f - Mathf.Clamp01((t - sweptAt) / 0.7f)));
                groove.block.SetVector(KeepRoomId, room);
                groove.block.SetVector(KeepDriftId, drift);
                groove.Show(sweeping ? 1f - heals : 0f, pal, clock);
                if (sweeping && sweep < 1f || Passed(sweptAt)) KeepSpray(s, ref sprayed, sweep, feet, ahead, side, stone);

                // The light it throws: off its flat, never close to a stone (PITFALLS 247).
                float glows = t < sweepAt ? 0.35f * Mathf.Clamp01(t / 0.4f) + 0.45f * full : 0.9f * (1f - Mathf.Clamp01((t - sweptAt) / 0.35f));
                lamp.color = Color.Lerp(pal.main, new Color(1f, 0.62f, 0.32f), 0.6f);
                lamp.transform.position = grip + blade * (sweeping ? 2.9f : 1.7f) + turn * Vector3.up * 1.15f;
                lamp.intensity = (glows + 1.3f * flash * GameSettings.FlashScale) * left;
                return true;
            };
            fx.end = () =>
            {
                fan?.Destroy();
                foreach (var p in parts)
                {
                    if (p.stone != null) Destroy(p.stone.gameObject);
                    p.glow.Destroy();
                    p.streak.Destroy();
                }
                plan.Destroy(); core.Destroy(); air.Destroy(); arc.Destroy(); groove.Destroy();
                foreach (var b in behind) b.Destroy();
                if (lampGo != null) Destroy(lampGo);
            };
            return fx;
        }

        /// <summary>Where a part is on its way at <paramref name="t"/>: up out of the board in a bow, round to its place, held a
        /// hand's breadth open, slammed.</summary>
        void KeepFly(KeepPart p, float t, float shutAt, float pace, Vector3 feet, Vector3 ahead, Vector3 side, Vector3 grip, Quaternion turn)
        {
            var seat = p.seat;
            float flight = KeepFlight * pace, slam = KeepSlam * pace, u = Mathf.Clamp01((t - (shutAt - flight)) / (flight - slam));
            if (t < shutAt - flight) return;
            if (!p.flying)
            {
                p.flying = p.shown = true;
                // Which side of him it comes up on: its own, further out the later it comes.
                float across = Mathf.Abs(seat.at.x) > 0.05f ? Mathf.Sign(seat.at.x) : seat.beat % 2 == 0 ? 1f : -1f;
                p.from = feet + side * (across * (1.25f + 0.12f * seat.beat)) + ahead * (0.25f + 0.42f * seat.beat) + Vector3.up * 0.08f;
                if (seat.beat >= 6) p.from = feet + ahead * 3.6f + Vector3.up * 0.1f;
                p.bend = p.from + Vector3.up * (1.5f + 0.28f * seat.beat) + side * (across * 0.7f);
                p.tumble = Random.rotation;
            }
            Vector3 home = grip + turn * seat.at, mount = turn * seat.mount;
            float shut = Mathf.Clamp01((t - (shutAt - slam)) / slam);
            float open = seat.hover * Mathf.Lerp(1f, 0.42f, Kit.EaseOut(u)) * (1f - shut * shut * shut);
            float w = u * u * (3f - 2f * u);
            Vector3 to = home + mount * open;
            p.at = t >= shutAt ? home : Vector3.Lerp(Vector3.Lerp(p.from, p.bend, w), Vector3.Lerp(p.bend, to, w), w);
            p.turn = t >= shutAt ? turn : Quaternion.Slerp(p.tumble, turn, Kit.EaseOut(u * 1.05f)) * Quaternion.AngleAxis(150f * (1f - w) * (1f - w), Vector3.forward);
            p.off = t >= shutAt ? 0f : 1f - Mathf.Clamp01(u / 0.5f);
        }

        /// <summary>A part comes off: from here it falls by itself.</summary>
        void KeepLoose(KeepPart p, float t, Vector3 speed, float d)
        {
            p.loose = true;
            p.looseAt = 0f;
            p.speed = speed;
            p.axis = Random.onUnitSphere;
            p.spin = Random.Range(140f, 420f);
        }

        void KeepFall(KeepPart p, float d, Color stone)
        {
            p.looseAt += d;
            if (!p.shown) return;
            p.speed += Physics.gravity * d;
            p.at += p.speed * d;
            p.turn = Quaternion.AngleAxis(p.spin * d, p.axis) * p.turn;
            var floor = SwordFightEdgeFloor.Current;
            float top = floor != null && floor.Found ? floor.Top : p.at.y - 1f;
            if (p.speed.y < 0f && p.at.y < top + 0.14f && p.at.y > top - 0.5f && OnBoard(p.at))
            {
                p.at.y = top + 0.14f;
                p.speed = new Vector3(p.speed.x * 0.45f, -p.speed.y * 0.24f, p.speed.z * 0.45f);
                p.spin *= 0.35f;
                if (!p.landed)
                {
                    p.landed = true;
                    Vector3 at = new Vector3(p.at.x, top, p.at.z);
                    DustSpread(at, 3, 0.45f, 0.2f, FloorWood(at));
                    StoneGrit(at + Vector3.up * 0.06f, Vector3.up, 3, 1.8f, stone);
                }
            }
        }

        void KeepDraw(KeepPart p, float t, bool off, Kit.Palette pal, float clock, float runs, float full, float swept, Vector3 eye)
        {
            bool stands = p.shown && (!p.loose || p.looseAt < 0.8f) && !(p.loose && !p.shut && off && p.looseAt > 0.5f);
            // It comes out of the light as it leaves the board, and burns away once it has come off.
            float cut = p.loose ? Mathf.Max(p.off < 1f ? p.off : 0f, Mathf.Clamp01((p.looseAt - 0.18f) / 0.6f)) : p.off;
            cut = stands ? Mathf.Clamp(cut * 1.01f, 0f, 1.01f) : 1.01f;
            bool on = stands && cut < 1f;
            if (p.stoneDrawn != null && p.stoneDrawn.enabled != on) p.stoneDrawn.enabled = on;
            float hot = p.shut && !p.loose ? Mathf.Exp(-Mathf.Max(0f, t - p.shutAt) / 0.16f) : 0f;
            if (on)
            {
                float size = p.shut || p.loose ? 1f : Mathf.Lerp(0.35f, 1f, Kit.EaseOut((1f - p.off) * 1.2f));
                Quaternion rot = p.turn * p.seat.turn;
                p.stone.SetPositionAndRotation(p.at, rot);
                p.stone.localScale = p.seat.scale * size;
                p.stoneBlock.SetFloat(KeepCutoffId, cut);
                p.stoneDrawn.SetPropertyBlock(p.stoneBlock);
                p.glow.t.SetPositionAndRotation(p.at, rot);
                p.glow.t.localScale = p.seat.scale * size;
                var b = p.glow.block;
                b.SetFloat(KeepCutId, cut);
                b.SetFloat(KeepBurnId, p.loose ? 0.10f : 1f);   // falling apart it goes to dust, not to light
                b.SetFloat(KeepLightId, p.loose ? 0.5f * (1f - Mathf.Clamp01(p.looseAt / 0.35f)) : p.shut ? 0.30f + 0.45f * full + 0.25f * swept : 0.5f);
                b.SetFloat(KeepHeatId, (p.shut ? 0.8f * hot : 0.35f) + 0.35f * swept);
                b.SetFloat(KeepSeamId, p.seat.seam);
                b.SetFloat(KeepSeamHeatId, 1.3f * hot);
                b.SetFloat(KeepRunId, Mathf.Lerp(-0.4f, KeepLong + 0.5f, runs));
                b.SetFloat(KeepRunHeatId, runs > 0f && runs < 1f ? 1.2f : 0f);
            }
            p.glow.Show(on ? 1f : 0f, pal, clock);
            bool trails = p.flying && !p.shut && !p.loose || p.loose && off && p.looseAt < 0.3f && p.shown;
            p.streak.Step(trails ? p.at : (Vector3?)null, clock, eye, 0.13f + 0.016f * p.seat.beat, pal, 0.85f);
        }

        /// <summary>A part slams shut: sparks out of the joint, grit off it, a ring thrown out of it, a jolt that grows from
        /// part to part.</summary>
        void KeepShut(SwordFightSkills s, KeepPart p, Vector3 grip, Quaternion turn, Kit.Palette pal, Color stone, bool fresh)
        {
            if (!fresh) return;   // joined late: it stands already
            var seat = p.seat;
            Vector3 blade = turn * Vector3.forward, joint = grip + blade * seat.seam, mount = turn * seat.mount, flat = turn * Vector3.up;
            bool tip = seat.beat >= 6;
            if (Mathf.Abs(seat.mount.z) > 0.5f)
            {
                Vector3 across = turn * Vector3.right * (tip ? 0.24f : 0.22f);
                HotSparks(joint + across + flat * 0.1f, across.normalized + flat * 0.3f, tip ? 9 : 3, tip ? 5.5f : 3.6f);
                HotSparks(joint - across + flat * 0.1f, -across.normalized + flat * 0.3f, tip ? 9 : 3, tip ? 5.5f : 3.6f);
            }
            else HotSparks(joint + mount * 0.16f + flat * 0.08f, mount + flat * 0.4f, 5, 3.8f);
            StoneGrit(grip + turn * seat.at, mount * 0.4f + Vector3.down * 0.4f, tip ? 7 : 2, 1.6f, stone);
            if (!seat.leads) return;
            KeepRing(joint, blade, tip ? 2.5f : 1.25f + 0.06f * seat.beat, tip ? 0.34f : 0.24f, pal);
            Shake(s.Pawn, null, tip ? 0.13f : 0.025f + 0.009f * seat.beat, tip ? 10 : 5);
            if (tip)
            {
                Punch(s.Pawn, null, 3f, 12);
                LensShock(s.Pawn, null, 0.3f, 0.2f);
                Air.Kick(joint, blade, 1.3f, null, 0.04f, 1.8f, 1.2f);
                DustSpread(Kit.FloorUnder(s.Pawn.Hips.position, 1.5f), 9, 1.3f, 0.24f, FloorWood(s.Pawn.Hips.position));
            }
        }

        void KeepRing(Vector3 at, Vector3 axis, float wide, float life, Kit.Palette pal)
        {
            var ring = new KeepLight(kit, matKeepRing, kit.meshQuad, "Rook keep (ring)");
            var f = kit.Run(life, (x, d) =>
            {
                ring.t.SetPositionAndRotation(at, Quaternion.LookRotation(axis));
                ring.t.localScale = Vector3.one * wide;
                ring.block.SetFloat(KeepFrontId, Mathf.Clamp01(x.age / life));
                ring.Show(GameSettings.FlashScale, pal, x.age);
                return true;
            });
            f.end = ring.Destroy;
        }

        /// <summary>Bits of his own stone knocked off.</summary>
        void StoneGrit(Vector3 at, Vector3 dir, int n, float speed, Color stone)
        {
            var keepA = chipA; var keepB = chipB; float keepShare = chipShare;
            chipA = ChipsOf(stone); chipB = ChipsOf(stone, 0.7f); chipShare = 0.6f;
            WallChips(at, dir, n, speed, 0.8f, 0.018f, 0.06f);
            chipA = keepA; chipB = keepB; chipShare = keepShare;
        }

        /// <summary>The grit that rises off the board round him and is drawn into the sword.</summary>
        void StepGrit(List<KeepGrit> grit, SwordFightSkills s, Kit.Fx x, float t, float pace, Vector3 feet, Vector3 ahead, Vector3 grip, Quaternion turn, bool off, Color stone)
        {
            if (grit.Count == 0 && !off)
                for (int i = 0; i < 26; i++)
                {
                    Vector3 from = feet + Quaternion.AngleAxis(i * 137.5f, Vector3.up) * ahead * Mathf.Lerp(0.7f, 2.9f, Mathf.Sqrt((i + 0.5f) / 26f));
                    var g = new KeepGrit { from = from, axis = Random.onUnitSphere, leaves = (0.04f + 0.92f * i / 26f * Random.Range(0.85f, 1.1f)) * pace, takes = Random.Range(0.42f, 0.6f) * pace,
                        size = Random.Range(0.035f, 0.085f), up = Random.Range(0.5f, 1.2f), turns = Random.Range(200f, 700f) };
                    g.prop = new Kit.Prop(kit, kit.RoundBox(new Vector3(1f, 0.7f, 0.85f), 0.12f), ChipsOf(i % 3 == 0 && OnBoard(from) ? FloorWood(from) : stone, Random.Range(0.75f, 1.05f)), "Keep grit", null, ChipMaterial()) { inkWidth = 0f };
                    g.prop.Show(false);
                    grit.Add(g);
                    x.props.Add(g.prop);
                }
            foreach (var g in grit)
            {
                float u = (t - g.leaves) / g.takes;
                bool on = u > 0f && u < 1f && !off;
                g.prop.Show(on);
                if (!on) continue;
                // Lifted first, slowly; then taken, faster and faster.
                float taken = Kit.EaseIn(Mathf.Clamp01((u - 0.25f) / 0.75f));
                Vector3 up = g.from + Vector3.up * (g.up * Kit.EaseOut(u * 1.4f)) + Quaternion.AngleAxis(60f * u, Vector3.up) * (g.from - feet) * 0.12f;
                Vector3 into = grip + turn * new Vector3(0f, 0f, Mathf.Lerp(0.4f, 3.2f, Mathf.Clamp01(g.leaves / pace)));
                g.prop.t.SetPositionAndRotation(Vector3.Lerp(up, into, taken), Quaternion.AngleAxis(g.turns * u, g.axis));
                g.prop.t.localScale = Vector3.one * (g.size * Mathf.Clamp01(u * 6f) * (1f - 0.7f * taken));
                g.prop.Apply();
            }
        }

        /// <summary>The sweep starts: his whole weight goes into it.</summary>
        void RookKeepSweepFx(SfFxEvent e)
        {
            if (e.by.Pawn == null) return;
            Shake(e.by.Pawn, null, 0.17f, 10);
            Punch(e.by.Pawn, null, 6f, 14);
            LensShock(e.by.Pawn, null, 0.4f, 0.22f);
        }

        /// <summary>Struck by it: stone knocked off the great sword, its light where it met them.</summary>
        void RookKeepHitFx(SfFxEvent e)
        {
            Vector3 way = Kit.FlatDir(e.dir, Vector3.forward);
            var pal = PieceColors(PieceKind.Rook);
            // 2027-01-01: a slab of stone, not an edge - a broad flash on the body, the air driven through them, rubble, dust off the floor.
            Vector3 on = e.target != null ? e.target.bodies[(int)BodyId.Chest].transform.position - way * 0.2f : e.at + Vector3.up * 0.7f;
            CrownFlash(on, way, 0.78f, 0.16f, pal);
            Air.Kick(on, way, 1.3f, null, 0f, 2f, 1.1f);
            StoneGrit(on, way + Vector3.up * 0.45f, 16, 5.6f, KeepStone(e.by));
            HotSparks(on, way + Vector3.up * 0.4f, 10, 6.5f);
            if (OnBoard(e.at)) DustSpread(e.at, 5, 0.9f, 0.3f, FloorWood(e.at));
            SparkLight(on, 2.6f, 0.15f, 3.5f, pal.main);
            if (e.by.Pawn != null) LensShock(e.by.Pawn, e.target, 0.45f, 0.2f);
        }

        /// <summary>What the point throws up as it goes round: hot sparks along its way, dust and splinters off the board.</summary>
        void KeepSpray(SwordFightSkills s, ref int sprayed, float sweep, Vector3 feet, Vector3 ahead, Vector3 side, Color stone)
        {
            const int Steps = 9;
            var T = SwordFightSkills.Third;
            int now = Mathf.Min(Steps - 1, Mathf.FloorToInt(sweep * Steps));
            while (sprayed < now)
            {
                sprayed++;
                float a = Mathf.Lerp(-80f, 85f, sprayed / (Steps - 1f)) * Mathf.Deg2Rad;
                Vector3 outward = ahead * Mathf.Cos(a) - side * Mathf.Sin(a), along = -ahead * Mathf.Sin(a) - side * Mathf.Cos(a);
                Vector3 at = feet + outward * (T.rookRadius * 0.93f) + Vector3.up * 0.06f;
                if (OnBoard(at))
                {
                    HotSparks(at, along + outward * 0.3f + Vector3.up * 0.35f, 5, 6f);
                    DustSpread(at, 3, 0.8f, 0.26f, FloorWood(at));
                    if (sprayed % 2 == 0) Splinters(at, along + Vector3.up * 0.7f, 3, FloorWood(at), 3.6f);
                }
                if (sprayed % 3 == 1)
                {
                    Vector3 mid = feet + outward * (T.rookRadius * 0.6f) + Vector3.up * 0.55f;
                    Air.Kick(mid, along, 1.5f, null, 0.04f, 2f, 1.1f);
                }
            }
        }
    }
}
