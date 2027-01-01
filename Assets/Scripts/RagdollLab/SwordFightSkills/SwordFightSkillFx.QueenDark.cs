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
    /// 암전 (개편판, the queen's E) as it is seen since 2026-12-31 (the user: "암전 vfx 이펙트를 멋있게 해주고 암전을 쓸 때 상대
    /// 화면에는 검은 화면과 암전 눈 밖에 보이지 않아야 해"). Two pictures of the same half second:
    /// <list type="bullet">
    /// <item>whoever is caught in it sees black and the eyes, and nothing else (<see cref="SwordDarkScreen"/>);</item>
    /// <item>everyone else sees it from outside: her shadow runs over the board to the enemy, ink spreads from its feet and
    /// smoke stands up over it; in it the red eyes open, narrow and come on, while a point of light scratches the cut's reach
    /// round them; then she is there, a black crescent goes round once to exactly that reach, the dark is cut through level
    /// and burns off, and what is left of her where she stood falls away.</item>
    /// </list>
    /// All of it is drawn from the skill's state and its clock (every screen has them: SwordWire). The ring round the eyes and
    /// the crescent's edge are the cut's own reach (darkRadius), the ink's edge the dark's (darkZone). Shader: ChessFight/Sword
    /// Dark. Red on the other side's screens, her gold in it on her own side's. No sounds yet. Not seen in Unity by the user yet.
    /// Since the dark stands (the same day): between her coming out of the eyes and her last cut it is all still there, the
    /// eyes are in her own face, and the scratched ring goes with her: where the last cut will reach, whole as its time runs out.
    /// </summary>
    public partial class SwordFightSkillFx
    {
        static readonly Color DarkEdge = new Color(1.9f, 0.075f, 0.045f, 1f), DarkLip = new Color(2.6f, 1.55f, 0.62f, 1f), DarkDeep = new Color(0.2f, 0f, 0f, 1f);
        static readonly Color DarkLampColor = new Color(1f, 0.14f, 0.09f);
        // For herself and her side (the user, 2026-12-31: "퀸 스킬 고유색을 좀 더 섞어 줬으면 좋겠어", so that friend and foe are
        // told apart): the same black, its lights in her own gold, her eyes with a red heart. A foe's stays red, offline too.
        static readonly Color DarkEdgeOwn = new Color(1.75f, 1.22f, 0.37f, 1f), DarkEyesOwn = new Color(1.9f, 0.74f, 0.12f, 1f), DarkLampOwn = new Color(0.36f, 0.26f, 0.10f);

        static readonly int DarkSolidId = Shader.PropertyToID("_Solid"), DarkSpotId = Shader.PropertyToID("_Spot"), DarkLookId = Shader.PropertyToID("_Look");

        /// <summary>The dome's height (m), and how high over the floor her cut goes through it.</summary>
        const float DarkHigh = 2.5f, DarkCutAt = 1.05f;
        /// <summary>The share of the floor quad's half side the dark takes: the rest is room for its fingers.</summary>
        const float DarkShare = 0.88f;

        Material matDarkFloor, matDarkShell, matDarkTrail, matDarkEyes, matDarkCut, matDarkLeft, matDarkRing;
        Mesh meshDome;
        bool darkLooked;
        SwordDarkScreen darkScreen;

        bool DarkReady()
        {
            if (darkLooked) return matDarkFloor != null;
            darkLooked = true;
            var shader = Shader.Find("ChessFight/Sword Dark");
            if (shader == null) shader = Resources.Load<Shader>("SwordFightSkillFx/SwordDark");
            if (shader == null || !shader.isSupported) return false;
            Material Made(string look, int over)
            {
                var m = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "Sword dark " + look };
                m.EnableKeyword(look);
                m.renderQueue = (int)RenderQueue.Transparent + over;
                return m;
            }
            // From the floor up: the ink, her shadow on it, the smoke, the eyes through the smoke, the cut over all.
            matDarkFloor = Made("DARK_FLOOR", 12);
            matDarkTrail = Made("DARK_TRAIL", 13);
            matDarkRing = new Material(matDarkFloor) { hideFlags = HideFlags.HideAndDontSave, name = "Sword dark ring", renderQueue = (int)RenderQueue.Transparent + 13 };   // over the ink always (the same look: nothing more to warm up)
            matDarkShell = Made("DARK_SHELL", 14);
            matDarkEyes = Made("DARK_EYES", 16);
            matDarkCut = Made("DARK_CUT", 17);
            matDarkLeft = LitMaterials.NewLit(new Color(0.012f, 0.006f, 0.01f), 0.1f);
            matDarkLeft.hideFlags = HideFlags.HideAndDontSave;
            matDarkLeft.name = "Queen dark (left)";
            LitMaterials.MakeTransparent(matDarkLeft);
            meshDome = Dome();
            return true;
        }

        void WarmDark(System.Action<Material, Mesh> pair)
        {
            if (DarkReady())
            {
                foreach (var m in new[] { matDarkFloor, matDarkTrail, matDarkEyes, matDarkCut, matDarkLeft }) pair(m, kit.meshQuad);
                pair(matDarkShell, meshDome);
            }
            if (darkScreen == null) darkScreen = gameObject.AddComponent<SwordDarkScreen>();
            darkScreen.Warm();
        }

        void DestroyDarkParts()
        {
            foreach (var m in new[] { matDarkFloor, matDarkTrail, matDarkShell, matDarkEyes, matDarkCut, matDarkLeft, matDarkRing }) if (m != null) Destroy(m);
            if (meshDome != null) Destroy(meshDome);
            if (darkScreen != null) Destroy(darkScreen);
        }

        /// <summary>This player's own screen, once the view camera is where it stays: dark if they are caught in it. (The
        /// film's camera is nobody's.)</summary>
        void StepDarkScreen(Camera cam)
        {
            var v = effects && ViewOverride == null ? Viewer : null;
            if (darkScreen == null)
            {
                if (v == null || SwordDarkView.Catching(v) == null) return;
                darkScreen = gameObject.AddComponent<SwordDarkScreen>();
            }
            darkScreen.Step(v, cam, dt);
        }

        /// <summary>Half a ball's shell, radius 1 and 1 high; uv: once round, and from the floor to the top.</summary>
        static Mesh Dome()
        {
            const int Round = 48, Tall = 12;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            for (int j = 0; j <= Tall; j++)
            {
                float k = j / (float)Tall, up = k * Mathf.PI * 0.5f;
                for (int i = 0; i <= Round; i++)
                {
                    float a = i * Mathf.PI * 2f / Round;
                    var way = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    v.Add(way * Mathf.Max(0.002f, Mathf.Cos(up)) + Vector3.up * Mathf.Sin(up));
                    n.Add((way * Mathf.Max(0.002f, Mathf.Cos(up)) + Vector3.up * Mathf.Sin(up)).normalized);
                    uv.Add(new Vector2(i / (float)Round, k));
                }
            }
            for (int j = 0; j < Tall; j++)
                for (int i = 0; i < Round; i++)
                {
                    int k = j * (Round + 1) + i;
                    t.AddRange(new[] { k, k + Round + 1, k + 1, k + 1, k + Round + 1, k + Round + 2 });
                }
            var m = new Mesh { name = "Queen dark dome", hideFlags = HideFlags.HideAndDontSave };
            m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>One part of the dark: its own object, its numbers set each frame (the colours too: SkillTeamTint reads
        /// them on the other side's screens).</summary>
        sealed class DarkPart
        {
            readonly Transform t;
            readonly MeshRenderer r;
            readonly MaterialPropertyBlock block = new MaterialPropertyBlock();
            readonly float seed = Random.Range(0f, 40f);
            /// <summary>The colour of its light (a foe's, unless said).</summary>
            public Color Edge = DarkEdge;

            public DarkPart(Kit kit, Material material, Mesh mesh, string name)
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

            public void Set(Vector3 at, Quaternion way, Vector3 scale)
            {
                if (t == null) return;
                t.SetPositionAndRotation(at, way);
                t.localScale = scale;
            }

            /// <summary>Level (or tipped by <paramref name="tilt"/>), its middle at <paramref name="centre"/>, its half side
            /// <paramref name="half"/> m, its +y along <paramref name="along"/>.</summary>
            public void Level(Vector3 centre, Vector3 along, float half, Quaternion tilt) =>
                Set(centre, tilt * Quaternion.LookRotation(Vector3.up, along), new Vector3(2f * half, 2f * half, 1f));

            /// <summary>On the floor from one point to another, its +y that way. False if they are too near for one.</summary>
            public bool Along(Vector3 from, Vector3 to, float halfWide)
            {
                Vector3 way = to - from;
                float len = way.magnitude;
                if (len < 0.6f) return false;
                way /= len;
                Vector3 up = Vector3.Cross(Vector3.Cross(way, Vector3.up), way);
                if (up.sqrMagnitude < 1e-6f) return false;
                Set((from + to) * 0.5f, Quaternion.LookRotation(up.normalized, way), new Vector3(2f * halfWide, len, 1f));
                return true;
            }

            /// <summary>Where a point is on it, -1..1 either way.</summary>
            public Vector2 On(Vector3 point)
            {
                if (t == null) return Vector2.zero;
                Vector3 p = t.InverseTransformPoint(point);
                return new Vector2(p.x * 2f, p.y * 2f);
            }

            public void Paint(float alpha, float fill, float undone, Vector4 spot, Vector4 look, float solid, float clock)
            {
                if (r == null) return;
                bool on = alpha > 0.004f;
                if (r.enabled != on) r.enabled = on;
                if (!on) return;
                block.SetColor(ThirdEdgeId, Edge);
                block.SetColor(ThirdLipId, DarkLip);
                block.SetColor(ThirdDeepId, DarkDeep);
                block.SetFloat(ThirdAlphaId, Mathf.Clamp01(alpha));
                block.SetFloat(ThirdFillId, fill);
                block.SetFloat(ThirdTurnId, undone);
                block.SetFloat(DarkSolidId, solid);
                block.SetVector(DarkSpotId, spot);
                block.SetVector(DarkLookId, look);
                block.SetFloat(ThirdClockId, clock + seed);
                block.SetFloat(ThirdSeedId, seed);
                r.SetPropertyBlock(block);
            }

            public void Destroy() { if (t != null) Object.Destroy(t.gameObject); }
        }

        static float DarkEase(float from, float to, float x)
        {
            float k = Mathf.Clamp01((x - from) / Mathf.Max(1e-4f, to - from));
            return k * k * (3f - 2f * k);
        }

        /// <summary>The eyes on their upright quad, facing the view; <paramref name="unit"/> m between them.</summary>
        void PlaceEyes(DarkPart eyes, Vector3 at, Vector3 prey, float unit, float open, float fierce, float alpha, float clock)
        {
            var cam = ViewCamera;
            Vector3 toEye = Kit.FlatDir(cam != null ? cam.transform.position - at : Vector3.back, Vector3.back);
            var way = Quaternion.LookRotation(-toEye, Vector3.up);
            eyes.Set(at, way, new Vector3(2.6f * unit, 1.3f * unit, 1f));
            // They look at who they came for.
            float to = Vector3.Dot(prey - at, way * Vector3.right);
            eyes.Paint(alpha, open, 0f, default, new Vector4(Mathf.Clamp(to * 0.05f, -0.04f, 0.04f), -0.008f, fierce, 0f), 1f, clock);
        }

        /// <summary>This screen's player is on the other side from her: the smoke hides more from them.</summary>
        bool DarkFor(RagdollPawn queen)
        {
            var v = SeenBy != null && SeenBy() != null ? SeenBy() : Viewer;
            return v != null && queen != null && v != queen && v.Team != queen.Team;
        }

        /// <summary>The dark from outside it, from its first moment to its end; for herself, whom it would take now.</summary>
        void QueenDarkMarks(SwordFightSkills s, bool mine)
        {
            if (mine && ReadyMarks && s.EdgeStage == SfEdge.None && s.EdgeCondition && s.EdgeCooldown <= 0f && s.EdgeTarget != null)
            {
                var who = s.EdgeTarget;
                RealCircle(s, "queen dark target", () => s.EdgeTarget == who && who != null && s.EdgeCondition ? who.Hips.position : (Vector3?)null, 0.55f, 0.35f);
            }
            if (!s.DarkUp || s.Pawn == null || !DarkReady()) return;
            kit.Keep(s, "queen dark", () => NewDark(s));
        }

        Kit.Fx NewDark(SwordFightSkills owner)
        {
            const float Undo = 0.44f, CalledOff = 0.14f;
            var f = new Kit.Fx();
            var ink = new DarkPart(kit, matDarkFloor, kit.meshQuad, "Queen dark (ink)");
            var ring = new DarkPart(kit, matDarkRing, kit.meshQuad, "Queen dark (the last cut's reach)");
            var trail = new DarkPart(kit, matDarkTrail, kit.meshQuad, "Queen dark (her shadow)");
            var smoke = new DarkPart(kit, matDarkShell, meshDome, "Queen dark (smoke)");
            var eyes = new DarkPart(kit, matDarkEyes, kit.meshQuad, "Queen dark (eyes)");
            var lampGo = new GameObject("Queen dark (lamp)");
            lampGo.transform.SetParent(kit.root, false);
            var lamp = lampGo.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.shadows = LightShadows.None;
            bool foe = DarkFor(owner.Pawn);
            lamp.color = foe ? DarkLampColor : DarkLampOwn;
            if (!foe)
            {
                ink.Edge = ring.Edge = trail.Edge = smoke.Edge = DarkEdgeOwn;
                eyes.Edge = DarkEyesOwn;
            }
            lamp.range = 3.6f;
            lamp.intensity = 0f;
            Vector3 from = Kit.FloorUnder(owner.Pawn.Hips.position, 1.5f) + Vector3.up * (ThirdLift + 0.03f);
            Vector3 at = owner.EdgeAt, eyeAt = owner.EdgeLand, prey = at + Vector3.up;
            float solid = foe ? 0.72f : 0.34f;
            float released = -1f, t = 0f, stood = -1f;   // stood: s since she came out of the eyes
            bool cut = false;
            f.end = () =>
            {
                ink.Destroy();
                ring.Destroy();
                trail.Destroy();
                smoke.Destroy();
                eyes.Destroy();
                if (lampGo != null) Destroy(lampGo);
            };
            f.step = (x, d) =>
            {
                var T = SwordFightSkills.Third;
                bool held = owner != null && owner.Pawn != null && kit.Held(x) && owner.DarkUp;
                if (held)
                {
                    released = -1f;
                    at = owner.EdgeAt;
                    eyeAt = owner.EdgeLand;
                    t = owner.DarkOn ? T.darkWarn + owner.EdgeTime : owner.EdgeTime;
                    if (owner.DarkOn && stood < 0f)
                    {
                        // Out of the eyes: what she left where she stood falls away.
                        Vector3 gone = owner.EdgeStart - owner.Pawn.Hips.position;
                        if (owner.EdgeTime < 0.3f && gone.magnitude > 0.8f && gone.magnitude < 30f) DarkLeft(owner.Pawn, Kit.FlatDir(owner.EdgeOut, Vector3.forward), owner.EdgeStart);
                        Shake(owner.Pawn, null, 0.06f, 6);
                    }
                    stood = owner.DarkOn ? owner.EdgeTime : -1f;
                    if (owner.EdgeTarget != null) prey = owner.EdgeTarget.bodies[(int)BodyId.Head].transform.position;
                }
                else
                {
                    if (released < 0f)
                    {
                        released = x.age;
                        cut = owner != null && owner.EdgeStage == SfEdge.Recovery;
                    }
                    t += d;
                }
                float off = released < 0f ? 0f : x.age - released;
                if (off >= (cut ? Undo : CalledOff)) return false;
                float left = cut ? 1f : 1f - off / CalledOff, undone = cut ? Mathf.Max(0.001f, off / Undo) : 0f;
                float warn = Mathf.Max(0.05f, T.darkWarn);

                // The ink, over the floor as far as the dark reaches; in it the cut's own reach, scratched round the eyes.
                float half = T.darkZone / DarkShare;
                ink.Level(at + Vector3.up * (ThirdLift + 0.02f), Vector3.forward, half, Quaternion.identity);
                bool stands = stood >= 0f && owner != null && owner.Pawn != null;
                Vector3 middle = stands && !cut ? owner.Pawn.Hips.position : eyeAt;
                Vector2 spot = ink.On(middle);
                float spread = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.24f), 3f);
                ink.Paint(left, spread, undone, new Vector4(spot.x, spot.y, T.darkRadius / half, 0f), default, 1f, x.age);
                // Where her last cut will reach: with her, wherever she goes, drawn round as its time runs out.
                if (stands) ring.Level(Kit.FloorUnder(middle, 1.5f) + Vector3.up * (ThirdLift + 0.035f), Vector3.forward, T.darkRadius / 0.9f, Quaternion.identity);
                ring.Paint(stands ? left * (cut ? 1f - Mathf.Clamp01(off / 0.12f) : 1f) : 0f, 0f, 0f, new Vector4(0f, 0f, 0.9f, Mathf.Clamp01(stood / Mathf.Max(0.1f, T.darkHold))), default, 0f, x.age);

                // Her shadow, gone over before the eyes are open.
                bool runs = trail.Along(from, eyeAt + Vector3.up * (ThirdLift + 0.03f), 0.5f);
                trail.Paint(runs ? left : 0f, 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.2f), 2f), Mathf.Clamp01((t - 0.24f) / 0.26f), default, default, 1f, x.age);

                // The smoke over it; her cut goes through it level.
                smoke.Set(at, Quaternion.identity, new Vector3(T.darkZone * 0.97f, DarkHigh, T.darkZone * 0.97f));
                // (Once she fights in it, thinner for her and her side.)
                float thin = stands && solid < 0.5f ? 1f - 0.45f * DarkEase(0f, 0.4f, stood) : 1f;
                smoke.Paint(left * thin, DarkEase(0.03f, 0.3f, t), Mathf.Clamp01(undone * 1.25f), new Vector4(0f, 0f, 0f, Mathf.Asin(DarkCutAt / DarkHigh) / (Mathf.PI * 0.5f)), default, solid, x.age);

                // The eyes: opened, narrowed, then at whoever they came for.
                float k = t / warn, open = DarkEase(0.17f, 0.44f, k), fierce = DarkEase(0.46f, 0.82f, k), rush = Mathf.Clamp01((k - 0.85f) / 0.15f);
                rush *= rush;
                Vector3 eyePos = eyeAt + Vector3.up * SwordDarkView.EyeHeight;
                float eyesLeft = released < 0f ? 1f : cut ? 1f - Mathf.Clamp01(off / 0.05f) : left, unit = 0.74f * (1f + 0.12f * fierce + 0.4f * rush);
                if (stands)
                {
                    // In her own face now: seen from before her, not through the back of her head.
                    float back = DarkEase(0f, 0.22f, stood);
                    Vector3 face = owner.Pawn.bodies[(int)BodyId.Head].transform.position;
                    var cam = ViewCamera;
                    Vector3 toCam = cam != null ? (cam.transform.position - face).normalized : Vector3.back;
                    eyePos = Vector3.Lerp(eyePos, face + toCam * 0.32f, back);
                    unit = Mathf.Lerp(unit, 0.40f, back);
                    float front = Vector3.Dot(Kit.FlatDir(owner.Pawn.Facing, Vector3.forward), Kit.FlatDir(toCam, Vector3.back));
                    eyesLeft *= Mathf.Lerp(1f, DarkEase(-0.05f, 0.35f, front), back);
                }
                else eyePos += Kit.FlatDir(prey - eyePos, Vector3.zero) * (0.3f * rush);
                PlaceEyes(eyes, eyePos, prey, unit, open, fierce, eyesLeft, x.age);
                if (lamp != null)
                {
                    lampGo.transform.position = eyePos + Vector3.up * 0.1f;
                    lamp.intensity = (1.4f * open + (stands ? 0.4f : 1.8f) * fierce) * (stands ? left : eyesLeft) * GameSettings.FlashScale;
                }
                return true;
            };
            return f;
        }

        /// <summary>She is there: the black crescent round her to the cut's reach and its scar on the floor, black splinters,
        /// the light back on, her eyes closing in her own face - and what is left of her where she stood.</summary>
        void QueenDarkCutFx(SfFxEvent e)
        {
            var pal = PieceColors(PieceKind.Queen);
            Vector3 along = Kit.FlatDir(e.dir, Vector3.forward), side = Vector3.Cross(Vector3.up, along);
            var owner = e.by;
            var pawn = owner != null ? owner.Pawn : null;
            SparkLight(e.at + Vector3.up * 0.9f, 4.2f, 0.18f, 5f, Color.Lerp(pal.light, Color.white, 0.5f));

            if (DarkReady())
            {
                const float Life = 0.5f;
                var blade = new DarkPart(kit, matDarkCut, kit.meshQuad, "Queen dark (cut)");
                var scar = new DarkPart(kit, matDarkCut, kit.meshQuad, "Queen dark (scar)");
                var eyes = new DarkPart(kit, matDarkEyes, kit.meshQuad, "Queen dark (her eyes)");
                if (!DarkFor(pawn))
                {
                    blade.Edge = scar.Edge = DarkEdgeOwn;
                    eyes.Edge = DarkEyesOwn;
                }
                // Tipped: down before her, up behind.
                var tilt = Quaternion.AngleAxis(9f, side) * Quaternion.AngleAxis(-5f, along);
                var fx = kit.Run(Life, (x, d) =>
                {
                    float half = e.size / 0.94f;
                    var reach = new Vector4(0f, 0f, 0.94f, 0f);
                    blade.Level(e.at + Vector3.up * DarkCutAt, along, half, tilt);
                    blade.Paint(1f, Mathf.Max(0.001f, x.age / Life), 0f, reach, default, 1f, x.age);
                    scar.Level(e.at + Vector3.up * (ThirdLift + 0.05f), along, half, Quaternion.identity);
                    scar.Paint(0.8f, Mathf.Max(0.001f, (x.age - 0.02f) / Life), 0f, reach, default, 1f, x.age);
                    if (pawn != null)
                    {
                        Vector3 head = pawn.bodies[(int)BodyId.Head].transform.position;
                        var cam = ViewCamera;
                        if (cam != null) head += (cam.transform.position - head).normalized * 0.32f;
                        PlaceEyes(eyes, head, head, 0.42f, 1f - DarkEase(0.14f, 0.34f, x.age), 1f, 1f - DarkEase(0.2f, 0.36f, x.age), x.age);
                    }
                    return true;
                });
                fx.end = () =>
                {
                    blade.Destroy();
                    scar.Destroy();
                    eyes.Destroy();
                };
            }

            // Splinters of the dark, thrown out the way she cuts.
            var keepA = chipA; var keepB = chipB; float keepShare = chipShare;
            chipA = ChipsOf(new Color(0.045f, 0.035f, 0.045f)); chipB = ChipsOf(DarkFor(pawn) ? new Color(0.16f, 0.02f, 0.025f) : new Color(0.30f, 0.19f, 0.045f)); chipShare = 0.75f;
            WallChips(e.at + Vector3.up * DarkCutAt + along * 0.5f, along + Vector3.up * 0.25f, 10, 5.5f, 0.75f, 0.03f, 0.085f);
            chipA = keepA; chipB = keepB; chipShare = keepShare;

            if (pawn == null) return;
            // What she left behind: her shape where she stood, black, going.
            Vector3 back = owner.EdgeStart - pawn.Hips.position;
            if (back.magnitude > 0.8f && back.magnitude < 14f) DarkLeft(pawn, along, owner.EdgeStart);
            Shake(pawn, null, 0.1f, 8);
            Punch(pawn, null, 3.5f, 12);
        }

        /// <summary>Her shape left where she stood: black, thinning away as it is drawn after her into the dark.</summary>
        void DarkLeft(RagdollPawn pawn, Vector3 way, Vector3 stood)
        {
            var skin = DrawnSkin(pawn);
            if (skin == null || !DarkReady()) return;
            var mesh = new Mesh { name = "Queen dark (left)", hideFlags = HideFlags.HideAndDontSave };
            skin.BakeMesh(mesh, true);
            var go = new GameObject("Queen dark (left)");
            go.transform.SetParent(kit.root, false);
            go.transform.SetPositionAndRotation(skin.transform.position, skin.transform.rotation);
            go.transform.localScale = skin.transform.lossyScale;   // the bake leaves the renderer's own scale out (the pieces' is 100)
            // The body is over there already; what is drawn of her follows it only later in the frame, so it is mostly still here.
            mesh.RecalculateBounds();
            Vector3 drawn = go.transform.TransformPoint(mesh.bounds.center) - stood, moved = stood - pawn.Hips.position;
            drawn.y = 0f;
            Vector3 at = skin.transform.position + (drawn.magnitude < 0.5f * moved.magnitude ? Vector3.zero : moved);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = matDarkLeft;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            var block = new MaterialPropertyBlock();
            const float Life = 0.42f;
            var fx = kit.Run(Life, (x, d) =>
            {
                float k = Mathf.Clamp01(x.age / Life);
                go.transform.position = at + way * (0.5f * k * k);
                block.SetColor(LitMaterials.BaseColorId, new Color(0.012f, 0.006f, 0.01f, 0.92f * (1f - k) * (1f - 0.4f * k)));
                r.SetPropertyBlock(block);
                return true;
            });
            fx.end = () =>
            {
                Destroy(go);
                Destroy(mesh);
            };
        }
    }
}
