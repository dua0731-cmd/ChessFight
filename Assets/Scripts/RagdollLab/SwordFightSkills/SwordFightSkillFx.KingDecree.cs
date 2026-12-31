using System.Collections.Generic;
using System.Globalization;
using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
using Kit = ChessFight.RagdollLab.SkillInkKit;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 왕명 (개편판, the king's third skill) as it is seen since 2026-12-31 (the user: "칼을 들지 말고 칼을 바닥에다가 내려 치고
    /// 그로 인한 잔금과 플레이어들이 땅에 엎드려 있어야 해 알아서 퀄리티를 높여봐"):
    /// <list type="bullet">
    /// <item>as he draws the sword back, a line with a crown's points on it is laid into the floor round the circle (it is
    /// what an enemy runs out of);</item>
    /// <item>the sword strikes: the board's wood splits from there out to the rim, gold under it, plates of wood heave up
    /// round the blade, and a crown of light comes down over the circle, landing as the splits reach it;</item>
    /// <item>as he tears the sword out and lifts it the light in the splits runs back along them into the blade;</item>
    /// <item>it goes in again: light stands up out of every split;</item>
    /// <item>his turn cuts the crown down (it burns away outward) and the floor closes.</item>
    /// </list>
    /// All of it is drawn from the skill's state and its clock (every screen has them: SwordWire), the moments add only what
    /// is thrown up and the shakes. The shader is ChessFight/Sword Decree; the splits are baked by
    /// Tools/make-sword-decree-cracks.py. Its colours are the king's own (PieceColors), set anew each frame, so a foe's turns
    /// red as every other skill's does (SkillTeamTint). No sounds yet. Not seen in Unity by the user yet.
    /// </summary>
    public partial class SwordFightSkillFx
    {
        /// <summary>Half the side of the baked picture (m), and how far along the splits its arrival goes (m).</summary>
        const float DecreeHalf = 4.25f, DecreeFar = 4.6f;
        /// <summary>How high the crown stands (m), and from how high it comes down.</summary>
        const float CrownHigh = 0.87f, CrownFrom = 2.3f;

        static readonly int DecreeFrontId = Shader.PropertyToID("_Front"), DecreeHeatId = Shader.PropertyToID("_Heat"),
            DecreeFlareId = Shader.PropertyToID("_Flare"), DecreeDrawId = Shader.PropertyToID("_Draw"),
            DecreeCloseId = Shader.PropertyToID("_Close"), DecreeHalfId = Shader.PropertyToID("_Half"),
            DecreeCircleId = Shader.PropertyToID("_Circle"), DecreeRiseId = Shader.PropertyToID("_Rise"),
            DecreeBurstId = Shader.PropertyToID("_Burst"), DecreeWoodId = Shader.PropertyToID("_Wood"),
            DecreeFloorId = Shader.PropertyToID("_Floor");

        Material matCracks, matCircle, matCrown, matLight;
        Mesh meshCrown, meshLight;
        // The main splits, each from the blow out: x, y in the picture's plane (m) and how far along it is (m).
        List<Vector3[]> decreeLines;
        bool decreeLooked;

        /// <summary>The king's materials and meshes, made once; false if the shader or its picture is missing.</summary>
        bool DecreeReady()
        {
            if (decreeLooked) return matCracks != null;
            decreeLooked = true;
            var shader = Shader.Find("ChessFight/Sword Decree");
            if (shader == null) shader = Resources.Load<Shader>("SwordFightSkillFx/SwordDecree");
            var picture = Resources.Load<Texture2D>("SwordFightSkillFx/SwordDecreeCracks");
            if (shader == null || !shader.isSupported || picture == null) return false;
            Material Made(string look)
            {
                var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "Sword decree " + look };
                m.EnableKeyword(look);
                m.mainTexture = picture;
                return m;
            }
            matCracks = Made("DECREE_CRACKS");
            matCircle = Made("DECREE_CIRCLE");
            matCrown = Made("DECREE_CROWN");
            matLight = Made("DECREE_LIGHT");
            decreeLines = ReadDecreeLines(Resources.Load<TextAsset>("SwordFightSkillFx/SwordDecreeLines"));
            meshCrown = CrownWall(SwordFightSkills.Third.kingCircle);
            meshLight = LightSheets(decreeLines);
            return true;
        }

        void WarmDecree(System.Action<Material, Mesh> pair)
        {
            if (!DecreeReady()) return;
            pair(matCracks, kit.meshQuad);
            pair(matCircle, kit.meshQuad);
            pair(matCrown, meshCrown);
            pair(matLight, meshLight);
        }

        void DestroyDecreeParts()
        {
            foreach (var m in new[] { matCracks, matCircle, matCrown, matLight }) if (m != null) Destroy(m);
            if (meshCrown != null) Destroy(meshCrown);
            if (meshLight != null) Destroy(meshLight);
        }

        static List<Vector3[]> ReadDecreeLines(TextAsset text)
        {
            var lines = new List<Vector3[]>();
            if (text == null) return lines;
            foreach (string row in text.text.Split('\n'))
            {
                var points = new List<Vector3>();
                foreach (string part in row.Split(new[] { ' ', '\r', '\t' }, System.StringSplitOptions.RemoveEmptyEntries))
                {
                    var n = part.Split(',');
                    if (n.Length == 3 && float.TryParse(n[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x)
                        && float.TryParse(n[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y)
                        && float.TryParse(n[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float along))
                        points.Add(new Vector3(x, y, along));
                }
                if (points.Count > 1) lines.Add(points.ToArray());
            }
            return lines;
        }

        /// <summary>The crown's wall, standing on the floor: u in its points (twelve round it), v in metres up.</summary>
        static Mesh CrownWall(float radius)
        {
            const int Round = 96, Points = 12;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int i = 0; i <= Round; i++)
            {
                float a = i * Mathf.PI * 2f / Round;
                var way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                for (int j = 0; j < 2; j++)
                {
                    v.Add(way * radius + Vector3.up * (j * CrownHigh));
                    n.Add(way);
                    uv.Add(new Vector2(i * (float)Points / Round, j * CrownHigh));
                }
                if (i == Round) break;
                int k = i * 2;
                t.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 });
            }
            var m = new Mesh { name = "King's crown", hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            // It is moved and widened by its object, never past this.
            m.bounds = new Bounds(Vector3.up * CrownHigh * 0.5f, new Vector3(radius * 2.2f, CrownHigh * 1.2f, radius * 2.2f));
            return m;
        }

        /// <summary>A sheet standing on each main split, in the picture's plane (z up): the shader lifts it.</summary>
        static Mesh LightSheets(List<Vector3[]> lines)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int l = 0; l < lines.Count; l++)
                for (int i = 0; i < lines[l].Length; i++)
                {
                    var p = lines[l][i];
                    int k = v.Count;
                    for (int j = 0; j < 2; j++)
                    {
                        v.Add(new Vector3(p.x, p.y, 0f));
                        n.Add(new Vector3((l * 0.618f) % 1f, 0f, 1f));
                        uv.Add(new Vector2(p.z / DecreeFar, j));
                    }
                    if (i < lines[l].Length - 1) t.AddRange(new[] { k, k + 1, k + 2, k + 2, k + 1, k + 3 });
                }
            var m = new Mesh { name = "Decree light", hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.bounds = new Bounds(Vector3.zero, new Vector3(2f * DecreeHalf, 2f * DecreeHalf, 3f));
            return m;
        }

        /// <summary>One part drawn with the king's shader: its own object, its numbers set each frame.</summary>
        sealed class DecreePart
        {
            public readonly Transform t;
            readonly MeshRenderer r;
            public readonly MaterialPropertyBlock block = new MaterialPropertyBlock();

            public DecreePart(Kit kit, Material material, Mesh mesh, string name)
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
            }

            /// <summary>Its look this frame (the colours too: SkillTeamTint reddens what was set this frame).</summary>
            public void Show(float alpha, Kit.Palette pal, float clock)
            {
                if (r == null) return;
                bool on = alpha > 0.004f;
                if (r.enabled != on) r.enabled = on;
                if (!on) return;
                // The king's gold, a little deeper than his cards' (past 1 red and green both clip and it turns lime).
                block.SetColor(ThirdEdgeId, Times(Color.Lerp(pal.main, new Color(1f, 0.64f, 0.20f), 0.7f), 1.4f));
                block.SetColor(ThirdLipId, Times(Color.Lerp(pal.light, Color.white, 0.2f), 1.6f));
                block.SetColor(ThirdDeepId, Times(pal.deep, 0.55f));
                block.SetFloat(ThirdAlphaId, Mathf.Clamp01(alpha));
                block.SetFloat(ThirdClockId, clock);
                r.SetPropertyBlock(block);
            }

            static Color Times(Color c, float k) => new Color(c.r * k, c.g * k, c.b * k, 1f);

            public void Destroy()
            {
                if (t != null) Object.Destroy(t.gameObject);
            }
        }

        /// <summary>A plate of the board's wood heaved up round the blade.</summary>
        sealed class DecreePlate
        {
            public Kit.Prop prop;
            public Vector3 at, way;       // on the floor; out from the blow
            public float dist, yaw, tilt, lift, spin;
            public Vector3 size;
        }

        // ---------------------------------------------------------------- what stands on the floor while it runs

        /// <summary>Called each frame while a king's 왕명 runs, on every screen (ThirdMarks).</summary>
        void KingDecreeMarks(SwordFightSkills s)
        {
            if (!DecreeReady()) return;
            kit.Keep(s, DecreeKeys[ThirdUse(s)], () => MakeKingDecree(s));
        }

        static readonly string[] DecreeKeys = { "king decree 0", "king decree 1", "king decree 2", "king decree 3" };

        readonly Dictionary<SwordFightSkills, (SfThird stage, float time, int n)> thirdUses = new Dictionary<SwordFightSkills, (SfThird, float, int)>();

        /// <summary>Which use of its third skill this is (0..3, round and round): what the last one left may still be fading
        /// when the next begins (the skill test scene has no cooldowns), and each has to be drawn by an effect of its own.</summary>
        int ThirdUse(SwordFightSkills s)
        {
            thirdUses.TryGetValue(s, out var u);
            if (s.ThirdStage == SfThird.Windup && (u.stage != SfThird.Windup || s.ThirdTime < u.time - 0.15f)) u.n = (u.n + 1) % 4;
            u.stage = s.ThirdStage;
            u.time = s.ThirdTime;
            thirdUses[s] = u;
            return u.n;
        }

        Kit.Fx MakeKingDecree(SwordFightSkills s)
        {
            var T = SwordFightSkills.Third;
            var circle = new DecreePart(kit, matCircle, kit.meshQuad, "King decree (circle)");
            var cracks = new DecreePart(kit, matCracks, kit.meshQuad, "King decree (splits)");
            var crown = new DecreePart(kit, matCrown, meshCrown, "King decree (crown)");
            var light = new DecreePart(kit, matLight, meshLight, "King decree (light)");
            var plates = new List<DecreePlate>();
            var lampGo = new GameObject("King decree (lamp)");
            lampGo.transform.SetParent(kit.root, false);
            var lamp = lampGo.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.shadows = LightShadows.None;
            lamp.range = 4.2f;
            lamp.intensity = 0f;

            // Seconds since the sword struck (below 0: still drawn back); how long it has been let go of (called off or over).
            float t = -T.kingWindup, last = float.NegativeInfinity, gone = -1f, goneAt = 0f;
            float yaw = Random.Range(0f, 360f);
            Vector3 king = Vector3.zero, blow = Vector3.zero, ahead = Vector3.forward;
            Vector4 room = new Vector4(-1e4f, -1e4f, 1e4f, 1e4f);
            Color wood = FloorWood(s.KingBlowAt);
            bool struck = false;

            bool Passed(float when) => last < when && t >= when;

            var fx = new Kit.Fx();
            fx.step = (x, d) =>
            {
                bool held = kit.Held(x) && s != null && s.Pawn != null && s.ThirdStage != SfThird.None && gone < 0f;
                last = t;
                if (held)
                {
                    float now = s.ThirdStage == SfThird.Windup ? Mathf.Min(s.ThirdTime, T.kingWindup) - T.kingWindup - 1e-4f
                        : s.ThirdStage == SfThird.Active ? s.ThirdTime : T.KingTurnedAt + s.ThirdTime;
                    // Its clock comes with the state (online a few times a second at most out of step): never back.
                    t = Mathf.Max(t, now);
                    if (!struck)
                    {
                        ahead = Kit.FlatDir(s.ThirdDir, ahead);
                        king = Kit.FloorUnder(s.ThirdAt + Vector3.up * 0.3f, 1.2f);
                        if (t < 0f) king = Kit.FloorUnder(s.Pawn.Hips.position, 1.2f);
                        blow = new Vector3(king.x, king.y, king.z) + ahead * T.kingTip;
                    }
                }
                else
                {
                    if (gone < 0f) { gone = 0f; goneAt = t; }
                    gone += d;
                    t += d;
                }
                // Called off before it was through: what stands goes at once; else it plays out by itself.
                bool off = gone >= 0f && goneAt < T.KingSpinAt;
                float left = off ? 1f - Mathf.Clamp01(gone / 0.3f) : 1f;
                if (off && (t < 0f || gone > 0.8f)) { if (t < 0f && gone < 0.25f) { } else return false; }
                if (t > T.KingSpinAt + 1.05f) return false;

                if (!struck && t >= 0f)
                {
                    struck = true;
                    wood = FloorWood(blow);
                    var floor = SwordFightEdgeFloor.Current;
                    if (floor != null && floor.Found) room = new Vector4(floor.Area.xMin, floor.Area.yMin, floor.Area.xMax, floor.Area.yMax);
                    HeavePlates(plates, x, blow, king);
                }
                if (held) DecreeBeats(s, t, Passed, king, blow, wood);

                var pal = PieceColors(PieceKind.King);
                float after = t - T.KingPlantAt;                    // since the sword went in again
                float close = Mathf.Clamp01((t - T.KingSpinAt - 0.25f) / 0.7f);
                close = off ? Mathf.Clamp01(gone / 0.7f) : close * close * (3f - 2f * close);
                float front = t < 0f ? 0f : SwordFightSkills.KingSplitFront(t) * 1.06f;
                float raise = Mathf.InverseLerp(T.KingRaiseAt + 0.02f, T.KingPlantAt - 0.09f, t);
                bool drawing = t > T.KingRaiseAt && after < 0f;
                float flare = Mathf.Exp(-Mathf.Max(0f, t) / 0.10f) * 0.45f + (after >= 0f ? 0.5f * Mathf.Exp(-after / 0.16f) : 0f);
                float heat = Mathf.Lerp(0.85f, 0.6f, Mathf.Clamp01((t - T.kingSplit) / 0.2f)) * (1f - close);
                if (drawing) heat *= Mathf.Lerp(1f, 0.55f, raise);

                // The circle: laid in as he draws back, a flare in it as the splits get to the rim and as the sword goes in.
                float laid = Kit.EaseOut((t + T.kingWindup) / 0.3f);
                float rim = Mathf.Exp(-Mathf.Abs(t - T.kingSplit) / 0.09f) * 0.45f + (after >= 0f ? 0.4f * Mathf.Exp(-after / 0.16f) : 0f);
                float ringOff = off ? left : 1f - Mathf.Clamp01((t - T.KingSpinAt) / 0.35f);
                circle.t.SetPositionAndRotation(king + Vector3.up * 0.018f, Quaternion.LookRotation(Vector3.up, ahead));
                circle.t.localScale = new Vector3(7f, 7f, 1f);
                circle.block.SetFloat(DecreeHalfId, 3.5f);
                circle.block.SetVector(DecreeCircleId, new Vector4(0f, 0f, T.kingCircle, 0f));
                circle.block.SetVector(DecreeFloorId, room);
                circle.block.SetFloat(DecreeFrontId, laid);
                circle.block.SetFloat(DecreeHeatId, t < 0f ? 0.35f + 0.25f * Mathf.InverseLerp(-T.kingWindup, 0f, t) : 0.5f);
                circle.block.SetFloat(DecreeFlareId, rim * GameSettings.FlashScale);
                circle.Show(ringOff, pal, t + 10f);

                // The splits.
                var lay = Quaternion.LookRotation(Vector3.up, Quaternion.AngleAxis(yaw, Vector3.up) * Vector3.forward);
                Vector3 toKing = king - blow;
                var mid = new Vector4(Vector3.Dot(toKing, lay * Vector3.right), Vector3.Dot(toKing, lay * Vector3.up), T.kingCircle, 0f);
                cracks.t.SetPositionAndRotation(blow + Vector3.up * 0.024f, lay);
                cracks.t.localScale = new Vector3(2f * DecreeHalf, 2f * DecreeHalf, 1f);
                cracks.block.SetFloat(DecreeHalfId, DecreeHalf);
                cracks.block.SetVector(DecreeCircleId, mid);
                cracks.block.SetVector(DecreeFloorId, room);
                cracks.block.SetVector(DecreeWoodId, new Vector4(wood.r, wood.g, wood.b, 1f));
                cracks.block.SetFloat(DecreeFrontId, front);
                cracks.block.SetFloat(DecreeHeatId, heat);
                cracks.block.SetFloat(DecreeFlareId, flare * GameSettings.FlashScale);
                cracks.block.SetFloat(DecreeDrawId, drawing ? Mathf.Lerp(DecreeFar, -0.4f, raise * raise * (3f - 2f * raise)) : -1f);
                cracks.block.SetFloat(DecreeCloseId, close);
                cracks.Show(t >= 0f ? 1f - Mathf.Clamp01((close - 0.8f) / 0.2f) : 0f, pal, t + 10f);

                // The light that stands up out of them.
                float up = after < 0f ? 0f : Kit.EaseOut(after / 0.09f);
                float stay = after < 0f ? 0f : 1f - Mathf.Clamp01((after - 0.08f) / 0.42f);
                light.t.SetPositionAndRotation(blow + Vector3.up * 0.02f, lay);
                light.t.localScale = Vector3.one;
                light.block.SetVector(DecreeCircleId, new Vector4(king.x, king.z, T.kingCircle, 0f));
                light.block.SetVector(DecreeFloorId, room);
                light.block.SetFloat(DecreeFrontId, front);
                light.block.SetFloat(DecreeHeatId, 0.6f * stay * stay * Mathf.Lerp(0.6f, 1f, GameSettings.FlashScale));
                light.block.SetFloat(DecreeRiseId, 0.85f * up);
                light.Show(after >= 0f && !off ? stay : 0f, pal, t + 10f);

                // The crown: comes down with the splits, stands while they lie, burns away outward as he turns.
                float fall = Mathf.Clamp01(t / T.kingSplit);
                float spun = Mathf.Clamp01((t - T.KingSweepAt) / 0.42f);
                float burst = off ? Mathf.Clamp01(gone / 0.35f) : spun;
                float bump = t > T.kingSplit ? 0.035f * Mathf.Exp(-(t - T.kingSplit) / 0.07f) * Mathf.Cos((t - T.kingSplit) * 55f) : 0f;
                crown.t.SetPositionAndRotation(king + Vector3.up * (CrownFrom * (1f - fall * fall) + Mathf.Max(0f, bump) + 0.35f * spun * spun),
                    Quaternion.LookRotation(ahead) * Quaternion.Euler(0f, 24f * (1f - fall) + 70f * spun, 0f));
                float wide = 1f + 0.14f * Kit.EaseOut(burst);
                crown.t.localScale = new Vector3(wide, 1f, wide);
                crown.block.SetVector(DecreeFloorId, new Vector4(-1e4f, -1e4f, 1e4f, 1e4f));
                crown.block.SetFloat(DecreeHeatId, drawing ? Mathf.Lerp(0.35f, 0.6f, raise) : 0.35f);
                crown.block.SetFloat(DecreeFlareId, rim * GameSettings.FlashScale);
                crown.block.SetFloat(DecreeBurstId, burst);
                crown.Show(t < 0f || burst >= 1f ? 0f : Mathf.Clamp01(t / 0.16f), pal, t + 10f);

                StepPlates(plates, t, after, close, off, gone);

                // The light on everything round it: out of the split at the blade, up the blade as he lifts it, and out again.
                // Never on a surface: a point light's falloff has no floor, and the lamp that went to the blade's own point
                // lit it some 60,000 times over, which the bloom spread over the whole screen as white (PITFALLS 247).
                Vector3 lampAt = blow + Vector3.up * 0.55f + ahead * 0.22f;
                float glow = t < 0f ? 0f : 0.6f * (1f - close) + 1.5f * flare;
                if (drawing && held && s.Fighter != null && s.Fighter.SwordBody != null)
                {
                    // Up beside the blade, before his face: clear of the sword and of him.
                    Vector3 beside = s.Fighter.BladeRoot + ahead * 0.62f + Vector3.up * 0.1f;
                    lampAt = Vector3.Lerp(lampAt, beside, Mathf.Clamp01(raise * 1.6f));
                    glow = Mathf.Lerp(glow, 1.1f, raise);
                }
                lamp.color = KingGold;
                lamp.transform.position = lampAt;
                lamp.intensity = glow * left * GameSettings.FlashScale;
                return true;
            };
            fx.end = () =>
            {
                circle.Destroy(); cracks.Destroy(); crown.Destroy(); light.Destroy();
                if (lampGo != null) Destroy(lampGo);
            };
            return fx;
        }

        /// <summary>What the blade and the floor do at a beat of its clock (not a moment of their own on the wire).</summary>
        void DecreeBeats(SwordFightSkills s, float t, System.Func<float, bool> passed, Vector3 king, Vector3 blow, Color wood)
        {
            var T = SwordFightSkills.Third;
            var f = s.Fighter;
            // The blade's own blur through both blows, a glint down it as it is lifted with the light in it.
            if (passed(-T.kingBlowTime)) BladeBlur(f, T.kingBlowTime + 0.05f, 1f);
            if (passed(T.KingPlantAt - 0.07f)) BladeBlur(f, 0.12f, 1f);
            if (passed(T.KingPlantAt - 0.20f)) BladeGlint(f, 0.2f, 1.6f);
            // The crown lands: the dust it presses out of the board all round it.
            if (passed(T.kingSplit))
            {
                for (int i = 0; i < 6; i++)
                {
                    Vector3 way = Quaternion.AngleAxis(i * 60f + Random.Range(-14f, 14f), Vector3.up) * Vector3.forward;
                    Vector3 at = king + way * T.kingCircle;
                    if (OnBoard(at)) DustSpread(at, 2, 0.35f, 0.16f, FloorWood(at));
                }
                Shake(s.Pawn, null, 0.06f, 6);
            }
            // His turn: the gold crescent off the edge, and the dust swept out under it.
            if (passed(T.KingSweepAt)) KingSlash(f, T.kingSpinTime);
        }

        static bool OnBoard(Vector3 at)
        {
            var floor = SwordFightEdgeFloor.Current;
            return floor == null || !floor.Found || floor.OnFloor(at);
        }

        // ---------------------------------------------------------------- the plates of wood round the blade

        void HeavePlates(List<DecreePlate> plates, Kit.Fx x, Vector3 blow, Vector3 king)
        {
            for (int i = 0; i < 15; i++)
            {
                float a = i * 137.5f + Random.Range(-18f, 18f), dist = Mathf.Lerp(0.2f, 1.25f, Mathf.Sqrt((i + 0.5f) / 15f)) * Random.Range(0.9f, 1.1f);
                Vector3 way = Quaternion.AngleAxis(a, Vector3.up) * Vector3.forward, at = blow + way * dist;
                if ((at - king).magnitude < 0.42f || !OnBoard(at)) continue;
                var p = new DecreePlate
                {
                    at = at, way = way, dist = dist, yaw = Random.Range(-35f, 35f),
                    tilt = Random.Range(13f, 30f) * Mathf.Lerp(1.15f, 0.6f, dist / 1.3f),
                    lift = Mathf.Lerp(0.055f, 0.02f, dist / 1.3f), spin = Random.Range(-120f, 120f),
                    size = new Vector3(Random.Range(0.12f, 0.24f), Random.Range(0.028f, 0.045f), Random.Range(0.16f, 0.34f)) * Mathf.Lerp(1f, 0.75f, dist / 1.3f),
                };
                var wood = FloorWood(at);
                p.prop = new Kit.Prop(kit, kit.RoundBox(new Vector3(1f, 0.16f, 1.4f), 0.03f), ChipsOf(wood, Random.Range(0.8f, 1.05f)), "Decree plate", null, ChipMaterial()) { inkWidth = 0f };
                p.prop.Show(false);
                plates.Add(p);
                x.props.Add(p.prop);
            }
        }

        void StepPlates(List<DecreePlate> plates, float t, float after, float close, bool off, float gone)
        {
            foreach (var p in plates)
            {
                float since = t - p.dist * 0.06f;
                if (since < 0f) continue;
                p.prop.Show(true);
                float pop = Kit.EaseOutBack(since / 0.12f);
                float y = p.lift * pop, tilt = p.tilt * pop, turn = p.yaw;
                // The sword goes in again: each jumps, turns a little and comes down lower.
                float jump = after - p.dist * 0.05f;
                if (jump > 0f && !off)
                {
                    float up = Mathf.Lerp(1.9f, 0.9f, p.dist / 1.3f);
                    y += Mathf.Max(0f, up * jump - 0.5f * 9.81f * jump * jump);
                    turn += p.spin * Mathf.Min(jump, 2f * up / 9.81f);
                    tilt *= Mathf.Lerp(1f, 0.6f, Mathf.Clamp01(jump / 0.4f));
                }
                float sink = off ? Mathf.Clamp01(gone / 0.5f) : close;
                var flat = Quaternion.LookRotation(p.way) * Quaternion.Euler(0f, turn, 0f);
                // Its inner end is the one pushed up: it leans away from the blade.
                p.prop.t.SetPositionAndRotation(p.at + Vector3.up * (y - 0.07f * sink), flat * Quaternion.Euler(tilt * (1f - sink), 0f, 0f));
                p.prop.t.localScale = new Vector3(p.size.x, p.size.y / 0.16f, p.size.z / 1.4f) * (1f - 0.35f * sink);
                p.prop.Apply();
            }
        }

        // ---------------------------------------------------------------- the moments (DrawFx)

        /// <summary>Wood thrown up where the sword goes in: chips, long splinters, dust along the floor.</summary>
        void DecreeWood(Vector3 at, Vector3 ahead, int chips, int splinters, int dust, float speed)
        {
            Color wood = FloorWood(at);
            var keepA = chipA; var keepB = chipB; float keepShare = chipShare;
            chipA = ChipsOf(wood); chipB = ChipsOf(wood, 0.7f); chipShare = 0.6f;
            WallChips(at + Vector3.up * 0.04f, Vector3.up + ahead * 0.25f, chips, speed, 0.75f, 0.015f, 0.05f);
            chipA = keepA; chipB = keepB; chipShare = keepShare;
            Splinters(at + Vector3.up * 0.04f, Vector3.up + ahead * 0.3f, splinters, wood, speed * 1.05f);
            if (dust > 0) DustSpread(at, dust, 0.9f, 0.26f, wood);
        }

        /// <summary>The sword strikes the floor.</summary>
        void KingDecreeStrikeFx(SfFxEvent e)
        {
            var king = e.by.Pawn;
            if (king == null) return;
            Vector3 at = Kit.FloorUnder(e.at + Vector3.up * 0.3f, 1.2f), ahead = Kit.FlatDir(e.dir, Vector3.forward);
            HitStop(3, king);
            Shake(king, null, 0.16f, 11);
            Punch(king, null, 3.5f, 12);
            LensShock(king, null, 0.3f, 0.18f);
            DecreeWood(at, ahead, 16, 9, 9, 3.4f);
            SparkLight(at + Vector3.up * 0.25f, 2.6f, 0.16f, 3.8f, KingGold);
            Air.Kick(at + Vector3.up * 0.12f, Vector3.up, 1.1f, null, 0.05f, 1.6f, 1.1f);
        }

        /// <summary>The splits have got to a piece: it goes down. A jolt, wood under its feet, and dust as its front lands.</summary>
        void KingDecreeDownFx(SfFxEvent e)
        {
            var down = e.target;
            if (down == null || e.by.Pawn == null) return;
            Vector3 feet = Kit.FloorUnder(down.Hips.position, 1.5f);
            Shake(e.by.Pawn, down, 0.09f, 7);
            if (OnBoard(feet)) DecreeWood(feet, Vector3.zero, 6, 4, 0, 2.3f);
            bool landed = false;
            kit.Run(0.6f, (x, d) =>
            {
                if (landed || down == null) return false;
                Vector3 floor = Kit.FloorUnder(down.Hips.position, 1.5f);
                if (x.age < 0.08f || down.Hips.position.y - floor.y > 0.34f) return true;
                landed = true;
                if (OnBoard(floor)) DustSpread(floor, 5, 0.45f, 0.2f, FloorWood(floor));
                Shake(down, null, 0.1f, 7);
                return false;
            });
        }

        /// <summary>The sword goes in the second time: light out of every split, wood jumping along them.</summary>
        void KingDecreePlantFx(SfFxEvent e)
        {
            var king = e.by.Pawn;
            if (king == null) return;
            Vector3 at = Kit.FloorUnder(e.at + Vector3.up * 0.3f, 1.2f), ahead = Kit.FlatDir(e.dir, Vector3.forward);
            HitStop(4, king);
            Shake(king, null, 0.22f, 14);
            Punch(king, null, 5f, 14);
            LensShock(king, null, 0.5f, 0.24f);
            DecreeWood(at, ahead, 20, 12, 12, 4.2f);
            for (int i = 0; i < 7; i++)
            {
                Vector3 there = at + Quaternion.AngleAxis(i * 51f + Random.Range(-15f, 15f), Vector3.up) * ahead * Random.Range(0.9f, 2f);
                if (OnBoard(there)) DecreeWood(there, Vector3.zero, 2, 2, 0, 2.8f);
            }
            SparkLight(at + Vector3.up * 0.4f, 3.4f, 0.26f, 5f, KingGold);
        }

        /// <summary>The turn strikes: the dust and the chips on the floor swept out from under him.</summary>
        void KingDecreeSpinFx(SfFxEvent e)
        {
            var king = e.by.Pawn;
            if (king == null) return;
            Vector3 at = Kit.FloorUnder(e.at + Vector3.up * 0.3f, 1.2f);
            DustSpread(at, 14, e.size * 0.75f, 0.3f, FloorWood(at));
            Shake(king, null, 0.14f, 10);
            Punch(king, null, 4f, 12);
            Vector3 ahead = Kit.FlatDir(e.dir, Vector3.forward);
            for (int i = 0; i < 4; i++)
            {
                Vector3 way = Quaternion.AngleAxis(i * 90f + 45f, Vector3.up) * ahead;
                Air.Kick(at + way * 0.7f + Vector3.up * 0.6f, way, 1.2f, null, 0.04f, 1.8f, 1.2f);
            }
        }
    }
}
