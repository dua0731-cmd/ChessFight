using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The first-run tutorial (R829 grey box, Docs/Player/TUTORIAL_DESIGN_v0.1.md): one offline pawn on the ragdoll lab's
    /// map, played exactly as in a Pawn Rush match (PlaytestSpawner, the Pawn Rush movement, skills and key card -
    /// CourseSkills.PawnRush), led through the lessons one at a time. A lesson ends when the player has done the move
    /// (passed under the bar, stood on the wall...), never on a "next" button; then a gold square shows the next one.
    ///
    /// Grey box 1: lessons 1-6, 7 and 10. Lesson 7 (user 11-25) is three parts against three practice bots that walk to
    /// and fro (TutorialBots): tackle one (7-1), hold one (7-2), get free when one holds you (7-3). Lessons 8-9 (the pawn's
    /// skill, promotion) come later. Skipping opens once lesson 7 is done (the user, 11-24): before that the Esc menu's
    /// leave only says so.
    ///
    /// Every lesson has its own checkpoint at its start: a fall comes back there (KillVolume under the whole map).
    /// The grappling hook is off as in a match (SectionPlaytest's hook zone far below).
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public sealed partial class TutorialCourse : MonoBehaviour
    {
        /// <summary>GameSettings flag: the tutorial was finished or skipped at this PC (the intro reads it, grey box 3).</summary>
        public const string DoneKey = SceneNames.TutorialDone;
        /// <summary>The lesson number from which leaving (skipping) is allowed: after lesson 7 (user 11-24).</summary>
        // Was: skipping opened after lesson 7 (user 11-24). Now a first run is played to the end (user 11-27).
        const string FirstRunLocked = "첫 튜토리얼은 끝까지 마쳐야 로비로 갈 수 있어요";
        const float HintAfter = 20f;
        const float PraiseFor = 1.3f;
        const float GoalWait = 3f;

        [SerializeField] PlaytestSpawner spawner;
        [Tooltip("The gold square and pillar that show where to go.")]
        [SerializeField] Material gold;
        [Tooltip("The practice bots' skin: the black set (the lab's P2), so they are not mistaken for the player.")]
        [SerializeField] Material botSkin;

        enum Goal { Reach, Hurdles, UnderBar, AirDive, Sprint, StandOnTop, Tackle, Hold, Escape, Step, DiagHit, Goal }

        sealed class Lesson
        {
            public int number;
            public string label;         // "7-1" for a lesson's parts, else the number
            public string title;
            public Goal goal;
            public Bounds zone;          // Reach / Hurdles / UnderBar / Sprint / Goal: where the hips must be
            public Rect top;             // StandOnTop: the wall top on the ground plan
            public float topY;
            public Vector3 start, mark;
            public float startYaw;
            public Func<string> line, hint;
            public Checkpoint checkpoint;
        }

        readonly List<Lesson> lessons = new List<Lesson>();
        int current = -1, lastDone;
        float lessonStart, sprintFor, onTopFor, praiseUntil = -1f, fellUntil = -1f, noSkipUntil = -1f, goalAt = -1f, overBarUntil = -1f;
        float holdFor, heldFor, lastDive = -99f;
        bool underBar, sprinted, skipOpen;
        bool airDived, wasDiving;
        float airFor;
        TutorialBots bots;
        readonly bool[] hurdles = new bool[TutorialLayout.HurdleX.Length];
        Vector3 lastHips;
        bool hasLast;
        Transform marker;
        string doneTitle = "";

        public static TutorialCourse Current { get; private set; }
        public int LessonNumber => current >= 0 && current < lessons.Count ? lessons[current].number : 0;
        public string LessonLabel => current >= 0 && current < lessons.Count ? lessons[current].label : "";
        public TutorialBots Bots => bots;
        public bool Finished => goalAt >= 0f;
        public int LessonCount => lessons.Count;

        /// <summary>The automatic check's way past a lesson it cannot do without a held key (lesson 4's sprint).</summary>
        public void SkipLessonForTest()
        {
            if (current >= 0 && current < lessons.Count - 1) Done();
        }

        RagdollPawn Pawn => spawner != null && spawner.Driver is RagdollDriver driver ? driver.Pawn : null;

        void Awake()
        {
            Current = this;
            // The Pawn Rush movement, piece skills and key card, as in a match (PawnRushCourseSkills attaches itself).
            CourseSkills.PawnRush = true;
            CourseSkills.MatchKit = true;   // R1043: the match's skills (the 1st confirmed loadout), not the old ones
            // No grappling hook in Pawn Rush (SectionPlaytest): one hook zone far below the map.
            var noHook = new GameObject("No hook here");
            noHook.transform.SetParent(transform, false);
            noHook.transform.position = new Vector3(0f, -500f, 0f);
            noHook.AddComponent<BoxCollider>().isTrigger = true;
            noHook.AddComponent<HookStartZone>();
            BuildLessons();
            BuildKillFloor();
            BuildMoat();
            BuildMarker();
            // Its own Esc menu, not the match's (user 11-27): paused, the lesson on show. A first-time player cannot
            // leave before the end (user 11-27 "처음 다운 받은 플레이어는 튜토리얼 나가기 못하게 막아"): skipping stays locked.
            GameMenu.UseTutorial(gameObject, Leave, () => skipOpen, () => Finished, MenuLine, () => Loc.T(FirstRunLocked));
            // R842: played again from the settings window (done before): leaving is open from the start.
            if (GameSettings.Bool(DoneKey, false)) skipOpen = true;
        }

        void OnEnable()
        {
            KillVolume.Entered += OnFell;
            WaterZone.Entered += OnSplash;
            RagdollPawn.SkillFx += OnSkillFx;
        }

        void OnDisable()
        {
            KillVolume.Entered -= OnFell;
            WaterZone.Entered -= OnSplash;
            RagdollPawn.SkillFx -= OnSkillFx;
        }

        // R1043: lesson 8 by the skills' own moments (RagdollPawn.SetFourJY.cs) - 첫 두걸음 begun (JyStep, count 0) and the
        // 대각선 공격's headbutt landed on a bot (JyStep, count 2, its target). A diagonal press with nobody there (count 1,
        // the cells shown) does not count.
        bool stepped, diagHit;

        void OnSkillFx(SkillFxEvent e)
        {
            var me = Pawn;
            if (me == null || e.by != me || e.kind != SkillFxKind.JyStep) return;
            if (e.count == 0) stepped = true;
            else if (e.count == 2 && e.target != null) diagHit = true;
        }

        void OnDestroy()
        {
            if (Current == this) Current = null;
            CourseSkills.PawnRush = false;
            CourseSkills.MatchKit = false;
            foreach (var look in markLooks) Destroy(look);
        }

        // ------------------------------------------------------------------ lessons

        // Key(...) in a line: the key as bound now, drawn as a key or a mouse (TutorialCourse.Look.cs, R1160).
        // The lines are written as a game's tutorial prompts (11-25 "너무 AI 자막 같아 실제 인게임 튜토리얼 식"): the key
        // first, one short order, no asides; the hint (after 20 s) is one plain fact. No wall heights in metres
        // (11-25 "몇 m 오르기 자막 빼").
        void BuildLessons()
        {
            Add(1, "이동", Goal.Reach, TutorialLayout.Start, TutorialLayout.StartYaw, TutorialLayout.WalkMark,
                () => GamePad.Showing ? Loc.F("{0} 로 이동해 빛기둥에 도착하세요", Key(WholeStick))
                    : Loc.F("{0} {1} {2} {3} 로 이동해 빛기둥에 도착하세요",
                            Key(GameKey.Forward), Key(GameKey.Left), Key(GameKey.Back), Key(GameKey.Right)),
                () => GamePad.Showing ? Loc.T("오른쪽 스틱으로 시점을 조작할 수 있습니다") : Loc.T("화면을 클릭하면 마우스로 시점을 조작할 수 있습니다"));
            Add(2, "점프", Goal.Hurdles, TutorialLayout.JumpStart, 90f, TutorialLayout.JumpMark,
                () => Loc.F("{0} 로 장애물 2개를 뛰어넘으세요", Key(GameKey.Jump)),
                () => Loc.F("장애물 바로 앞에서 {0} 를 누르세요", Key(GameKey.Jump)));
            Add(3, "다이빙", Goal.UnderBar, TutorialLayout.DiveStart, 180f, TutorialLayout.DiveMark,
                () => Loc.F("달리면서 {0} 로 봉 아래를 통과하세요", Key(GameKey.Shove)),
                () => Loc.T("걸어서 지나가거나 위로 넘으면 인정되지 않습니다"), -1, "3-1");
            // 3-2 (user 11-25 "점프 다이빙도 넣어줘"): a dive begun in the air, back west along the open floor.
            Add(3, "점프 다이빙", Goal.AirDive, TutorialLayout.DiveMark, 270f, TutorialLayout.AirDiveMark,
                () => Loc.F("{0} 로 점프해 {1} 로 빛기둥까지 다이빙하세요", Key(GameKey.Jump), Key(GameKey.Shove)),
                () => Loc.F("발이 땅에서 떨어진 뒤에 {0} 를 누르세요", Key(GameKey.Shove)), -1, "3-2");
            Add(4, "질주", Goal.Sprint, TutorialLayout.SprintStart, 90f, TutorialLayout.SprintMark,
                () => Loc.F("{0} 를 누른 채 벽 앞까지 질주하세요", Key(GameKey.Sprint)),
                () => Loc.T("질주하면 스태미나가 줄어듭니다"));
            Add(5, "매달리기", Goal.StandOnTop, TutorialLayout.LedgeStart, 90f, TutorialLayout.WallTopMark(0),
                () => Loc.F("{0} 로 점프해 {1} 를 누른 채 벽을 오르세요", Key(GameKey.Jump), Key(GameKey.Grab)),
                () => Loc.F("모서리에 매달린 상태에서 {0} 를 누르면 올라갑니다", Key(GameKey.Jump)),
                0);
            Add(6, "벽 타기", Goal.StandOnTop, TutorialLayout.ClimbStart, 90f, TutorialLayout.WallTopMark(1),
                () => Loc.F("벽에 붙어 {0} 를 누른 채 {1} 로 오르세요", Key(GameKey.Grab), Key(GameKey.Forward)),
                () => Loc.T("멈춰 있으면 스태미나가 줄지 않습니다"),
                1);
            // 7: rough and tumble against the practice bots (user 11-25). 8-9 (the pawn's skill, promotion) come later.
            Add(7, "밀치기", Goal.Tackle, TutorialLayout.FightStart, TutorialLayout.FightStartYaw, TutorialLayout.FightMark,
                () => Loc.F("{0} 로 연습 상대를 넘어뜨리세요", Key(GameKey.Shove)),
                () => Loc.T("연습 상대는 정면 공격을 피합니다. 뒤나 옆에서 접근하세요"), -1, "7-1");
            Add(7, "잡기", Goal.Hold, TutorialLayout.FightStart, TutorialLayout.FightStartYaw, TutorialLayout.FightMark,
                () => Loc.F("{0} 를 누른 채 연습 상대를 붙잡으세요", Key(GameKey.Grab)),
                () => Loc.F("{0} 로 추격하세요. 잡은 상태에서 {1} 로 던질 수 있습니다", Key(GameKey.Sprint), Key(GameKey.Shove)), -1, "7-2");
            Add(7, "탈출", Goal.Escape, TutorialLayout.FightStart, TutorialLayout.FightStartYaw, TutorialLayout.FightMark,
                () => Loc.F("잡히면 {0} 연타로 탈출하세요", Key(GameKey.Shove)),
                () => Loc.T("연타하면서 반대 방향으로 이동하면 더 빨리 풀립니다"), -1, "7-3");
            // 8: the pawn's skills as a match plays them (R1043, the user 12-09: "튜토리얼 맵에 적용되어있는 폰의 스킬은 예전 버전
            // 스킬이야. 최신 버전으로 업데이트 해줘" - CourseSkills.MatchKit, the game's loadout): F 첫 두걸음, then E 대각선 공격 into a
            // practice bot (the bots are the other side, so the headbutt has a target when one stands on a front diagonal).
            // (Until R1043: the old step on F and its second press into a bot - user 11-25 "폰 f 스킬 … 넣어줘".)
            Add(8, "첫 두걸음", Goal.Step, TutorialLayout.FightStart, TutorialLayout.FightStartYaw, TutorialLayout.FightMark,
                () => Loc.F("{0} 로 첫 두걸음을 사용하세요", Key(GameKey.Use)),
                () => Loc.T("보는 방향으로 두 걸음 나아갑니다. 부딪힌 상대는 살짝 밀립니다"), -1, "8-1");
            Add(8, "대각선 공격", Goal.DiagHit, TutorialLayout.FightStart, TutorialLayout.FightStartYaw, TutorialLayout.FightMark,
                () => Loc.F("연습 상대를 앞 대각선에 두고 {0} 로 대각선 공격하세요", Key(GameKey.Skill)),
                () => Loc.T("상대가 비스듬히 앞 가까이에 있을 때만 나갑니다"), -1, "8-2");
            Add(10, "외나무다리", Goal.Goal, TutorialLayout.BeamStart, TutorialLayout.BeamStartYaw, TutorialLayout.GoalMark,
                () => Loc.T("다리를 건너 금빛 문에 도착하세요"),
                () => Loc.T("떨어지면 다리 앞에서 다시 시작합니다"));
        }

        void Add(int number, string name, Goal goal, Vector3 start, float yaw, Vector3 mark, Func<string> line, Func<string> help,
                 int wall = -1, string label = null)
        {
            var lesson = new Lesson
            {
                number = number, label = label ?? number.ToString(), title = name, goal = goal, start = start, startYaw = yaw, mark = mark, line = line, hint = help,
                zone = new Bounds(mark + Vector3.up * 1.5f, new Vector3(2.6f, 4f, 2.6f)),
            };
            switch (goal)
            {
                case Goal.Hurdles: lesson.zone = new Bounds(mark + Vector3.up * 1.5f, new Vector3(2.4f, 4f, TutorialLayout.HurdleLength)); break;
                case Goal.UnderBar: lesson.zone = new Bounds(mark + Vector3.up * 1.5f, new Vector3(4f, 4f, 2f)); break;
                case Goal.Sprint: lesson.zone = new Bounds(mark + Vector3.up * 1.5f, new Vector3(2.6f, 4f, LabLayout.WallWidth)); break;
                case Goal.Goal: lesson.zone = new Bounds(mark + Vector3.up * 1.5f, new Vector3(6f, 4f, 6f)); break;
                case Goal.StandOnTop:
                    lesson.top = TutorialLayout.WallTop(wall);
                    lesson.topY = LabLayout.WallHeights[wall];
                    break;
            }
            // Each lesson's checkpoint at its start (order = its place): R and a fall come back here.
            var cp = new GameObject($"Lesson {number} checkpoint");
            cp.transform.SetParent(transform, false);
            cp.transform.SetPositionAndRotation(start + Vector3.up * 0.5f, Quaternion.Euler(0f, yaw, 0f));
            cp.AddComponent<BoxCollider>().size = Vector3.one;
            lesson.checkpoint = cp.AddComponent<Checkpoint>();
            lesson.checkpoint.Configure(lessons.Count);
            lessons.Add(lesson);
        }

        void BuildKillFloor()
        {
            var kill = new GameObject("Fall (KillVolume)");
            kill.transform.SetParent(transform, false);
            kill.transform.position = TutorialLayout.KillCenter;
            kill.AddComponent<BoxCollider>().size = TutorialLayout.KillSize;
            kill.AddComponent<KillVolume>();
        }

        // R857 (user 11-26: "물에 떨어지면 충돌 판정 없이 떨어지니까 수정해"): the moat's water holds what falls into it - the
        // pawn splashes in, floats and thrashes, and is put back after a moment (PlaytestSpawner). The picture is
        // TutorialMoatWater's, at the same height; the kill box lies under it for anything that gets past.
        void BuildMoat()
        {
            var moat = new GameObject("Moat (WaterZone)");
            moat.transform.SetParent(transform, false);
            moat.transform.position = TutorialLayout.MoatCenter;
            moat.AddComponent<BoxCollider>().size = TutorialLayout.MoatSize;
            JsonUtility.FromJsonOverwrite("{\"respawnDelay\":" + TutorialLayout.MoatRespawnDelay.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}",
                                          moat.AddComponent<WaterZone>());
        }

        // Where to go, seen from across the map: a waypoint as in a game's tutorial (11-25 "이 막대도 튜토리얼처럼 효과",
        // then "그래픽을 더 좋게 하고 밑에 발판 지워" - no gold slab any more). A column of light in three layers (a wide soft
        // one with streaks rising through it, a brighter inner one, a pale core), a glow and a thin ring on the floor
        // where to stand, rings spreading out of it, motes of light drifting up, and a gold diamond turning and bobbing
        // above. Shader Resources/TutorialFx/TutorialBeacon ("ChessFight/Tutorial Beacon"). Drawn only - no colliders.
        Transform beam, gem;
        Transform[] rings;
        Renderer[] ringDraws;
        Renderer glowDraw;
        Material columnLook;
        readonly List<Material> markLooks = new List<Material>();
        MaterialPropertyBlock markBlock;
        float markAt;
        const float BeamHeight = 8f, GemHeight = 3.3f;
        static readonly int FadeId = Shader.PropertyToID("_Fade"), IntensityId = Shader.PropertyToID("_Intensity");

        void BuildMarker()
        {
            marker = new GameObject("Tutorial mark").transform;
            marker.SetParent(transform, false);
            markBlock = new MaterialPropertyBlock();

            // Without the beacon shader (not imported yet): Sprites/Default, plain vertex colours.
            var shader = Shader.Find("ChessFight/Tutorial Beacon");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            Material Look(float shape, float intensity, float cover)
            {
                if (shader == null) return gold;
                var look = new Material(shader) { enableInstancing = false };
                look.SetFloat("_Shape", shape);
                look.SetFloat(IntensityId, intensity);
                look.SetFloat("_Opacity", cover);
                markLooks.Add(look);
                return look;
            }
            columnLook = Look(0f, 1.7f, .55f);
            var floorLook = Look(1f, 1.8f, .6f);
            var moteLook = Look(2f, 2.2f, .35f);
            var white = new Color(1f, 1f, 1f, 1f);
            Color Faded(float a) => new Color(1f, 1f, 1f, a);

            beam = MarkPart("Beam", Tube(.8f, BeamHeight, 48, Faded(.6f)), columnLook);
            MarkPart("Beam inner", Tube(.4f, BeamHeight * .8f, 32, Faded(.75f)), columnLook).SetParent(beam, false);
            MarkPart("Beam core", Tube(.07f, BeamHeight * .9f, 12, white), columnLook).SetParent(beam, false);

            var glow = MarkPart("Floor glow", Ring(0f, 1.35f, 48, Faded(.75f), Faded(0f)), floorLook);
            glow.localPosition = new Vector3(0f, .03f, 0f);
            glowDraw = glow.GetComponent<Renderer>();
            // Where to stand: a thin bright ring, soft on both sides.
            MarkPart("Floor ring in", Ring(.72f, .8f, 64, Faded(0f), white), floorLook).localPosition = new Vector3(0f, .035f, 0f);
            MarkPart("Floor ring out", Ring(.8f, .86f, 64, white, Faded(0f)), floorLook).localPosition = new Vector3(0f, .035f, 0f);

            rings = new Transform[3];
            ringDraws = new Renderer[rings.Length];
            var ring = Ring(.84f, 1f, 64, Faded(0f), Faded(.9f));
            for (int i = 0; i < rings.Length; i++)
            {
                rings[i] = MarkPart("Ring " + i, ring, floorLook);
                rings[i].localPosition = new Vector3(0f, .04f + .004f * i, 0f);
                ringDraws[i] = rings[i].GetComponent<Renderer>();
            }

            BuildMotes(moteLook);
            gem = MarkPart("Diamond", Diamond(.26f, .42f), gold);
            gem.localPosition = new Vector3(0f, GemHeight, 0f);
            marker.gameObject.SetActive(false);
        }

        // Motes of light drifting up through the column.
        void BuildMotes(Material look)
        {
            var motes = new GameObject("Motes");
            motes.transform.SetParent(marker, false);
            motes.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);   // the cone's axis (+Z) straight up
            var system = motes.AddComponent<ParticleSystem>();
            var main = system.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.6f, 2.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(.7f, 1.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(.07f, .18f);
            main.startColor = Color.white;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 80;
            var emission = system.emission;
            emission.rateOverTime = 18f;
            var shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 0f;
            shape.radius = .75f;
            var color = system.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                         new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, .2f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
            var draw = motes.GetComponent<ParticleSystemRenderer>();
            draw.sharedMaterial = look;
            draw.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            draw.receiveShadows = false;
        }

        Transform MarkPart(string name, Mesh mesh, Material look)
        {
            var part = new GameObject(name);
            part.transform.SetParent(marker, false);
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = look;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return part.transform;
        }

        // An open tube standing on the floor: uv x round it, uv y up it, normals pointing out.
        static Mesh Tube(float radius, float height, int sides, Color color)
        {
            var points = new Vector3[(sides + 1) * 2];
            var normals = new Vector3[points.Length];
            var uvs = new Vector2[points.Length];
            var colors = new Color[points.Length];
            var tris = new int[sides * 6];
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                for (int k = 0; k < 2; k++)
                {
                    points[i * 2 + k] = dir * radius + Vector3.up * (height * k);
                    normals[i * 2 + k] = dir;
                    uvs[i * 2 + k] = new Vector2(i / (float)sides, k);
                    colors[i * 2 + k] = color;
                }
            }
            for (int i = 0; i < sides; i++)
            {
                int v = i * 2, t = i * 6;
                tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2;
                tris[t + 3] = v + 2; tris[t + 4] = v + 1; tris[t + 5] = v + 3;
            }
            var mesh = new Mesh { name = "Tutorial mark tube", vertices = points, normals = normals, uv = uvs, colors = colors, triangles = tris };
            mesh.RecalculateBounds();
            return mesh;
        }

        // A flat ring on the floor, one colour at its inner edge and another at its outer edge.
        static Mesh Ring(float inner, float outer, int sides, Color inside, Color outside)
        {
            var points = new Vector3[(sides + 1) * 2];
            var colors = new Color[points.Length];
            var tris = new int[sides * 6];
            for (int i = 0; i <= sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                points[i * 2] = dir * inner; colors[i * 2] = inside;
                points[i * 2 + 1] = dir * outer; colors[i * 2 + 1] = outside;
            }
            for (int i = 0; i < sides; i++)
            {
                int v = i * 2, t = i * 6;
                tris[t] = v; tris[t + 1] = v + 2; tris[t + 2] = v + 1;
                tris[t + 3] = v + 2; tris[t + 4] = v + 3; tris[t + 5] = v + 1;
            }
            var mesh = new Mesh { name = "Tutorial mark ring", vertices = points, colors = colors, triangles = tris };
            mesh.RecalculateBounds();
            return mesh;
        }

        // A four-sided diamond (two pyramids, flat faces), its middle at the origin.
        static Mesh Diamond(float radius, float half)
        {
            var points = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * .5f, b = (i + 1) * Mathf.PI * .5f;
                var p = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                var q = new Vector3(Mathf.Cos(b) * radius, 0f, Mathf.Sin(b) * radius);
                foreach (var face in new[] { new[] { Vector3.up * half, q, p }, new[] { Vector3.down * half, p, q } })
                    foreach (var corner in face) { tris.Add(points.Count); points.Add(corner); }
            }
            var mesh = new Mesh { name = "Tutorial mark diamond" };
            mesh.SetVertices(points);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        // The mark's life: it grows out of the floor when it moves to a new place, the light breathes, the rings spread
        // and fade one after the other, the diamond turns and bobs.
        void LateUpdate()
        {
            if (marker == null || beam == null || !marker.gameObject.activeSelf) return;
            float t = Time.time, born = Mathf.Clamp01((t - markAt) / .45f);
            float pop = 1f - (1f - born) * (1f - born);
            float breath = .5f + .5f * Mathf.Sin(t * 2.4f);
            beam.localScale = new Vector3(Mathf.Lerp(.6f, 1f, pop), pop, Mathf.Lerp(.6f, 1f, pop));
            if (columnLook != null && columnLook != gold) columnLook.SetFloat(IntensityId, 1.5f + .45f * breath);
            Fade(glowDraw, pop * (.7f + .3f * breath));
            for (int i = 0; i < rings.Length; i++)
            {
                float phase = Mathf.Repeat(t * .5f + i / (float)rings.Length, 1f);
                float size = Mathf.Lerp(.75f, 1.9f, phase);
                rings[i].localScale = new Vector3(size, 1f, size);
                Fade(ringDraws[i], pop * Mathf.Sin(phase * Mathf.PI) * (1f - phase));
            }
            gem.localPosition = new Vector3(0f, GemHeight + .18f * Mathf.Sin(t * 3f), 0f);
            gem.localRotation = Quaternion.Euler(0f, t * 120f, 0f);
            gem.localScale = Vector3.one * pop;
        }

        void Fade(Renderer draw, float amount)
        {
            markBlock.SetFloat(FadeId, Mathf.Clamp01(amount));
            draw.SetPropertyBlock(markBlock);
        }

        void Start()
        {
            gameObject.AddComponent<TutorialAmbience>();   // the breeze and the birds, from the first frame
            gameObject.AddComponent<TutorialMusic>();      // the opening's flight, then the lessons' theme
            gameObject.AddComponent<TutorialSunset>();     // R855: the intro's sunset light (sun, ambient, haze)
            MarkBridge();   // wooden footsteps on the plank bridge (TutorialCourse.Sound)
            MarkRails();    // the hurdles and the bar are jumped over, not stood off (no launching off them)
            // The practice bots walk their lines from the start (seen from lesson 1 on, met in lesson 7).
            if (spawner != null && spawner.CharacterPrefab != null)
            {
                bots = new GameObject("Practice bots").AddComponent<TutorialBots>();
                bots.transform.SetParent(transform, false);
                bots.Spawn(spawner.CharacterPrefab, botSkin);
            }
            Begin(0);
        }

        // The low things to jump over (Gameplay.LowRail): the hurdles, the limbo bar and its posts. Found where the layout
        // has them, by their colliders standing 0.3 to 1 m high (the floor's top is at 0).
        void MarkRails()
        {
            void Mark(Vector3 middle, Vector3 half)
            {
                foreach (var c in Physics.OverlapBox(middle, half, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore))
                    if (c.attachedRigidbody == null && c.bounds.max.y > 0.3f && c.bounds.max.y < 1f && c.GetComponent<LowRail>() == null)
                        c.gameObject.AddComponent<LowRail>();
            }
            foreach (float x in TutorialLayout.HurdleX)
                Mark(new Vector3(x, TutorialLayout.HurdleHeight * 0.5f, TutorialLayout.HurdleZ),
                     new Vector3(0.1f, 0.1f, TutorialLayout.HurdleLength * 0.45f));
            Mark(LabLayout.LimboCenter + Vector3.up * 0.65f, new Vector3(2.2f, 0.05f, 0.2f));
        }

        void Begin(int index)
        {
            current = index;
            CueBegan();
            lessonStart = Time.time;
            sprintFor = onTopFor = holdFor = heldFor = 0f;
            underBar = sprinted = airDived = stepped = diagHit = false;
            Array.Clear(hurdles, 0, hurdles.Length);
            hasLast = false;
            var lesson = lessons[index];
            if (spawner != null && spawner.Driver != null) Checkpoint.Report(spawner.Driver, lesson.checkpoint);
            marker.position = lesson.mark;
            marker.gameObject.SetActive(true);
            markAt = Time.time;
            // 7-3: the first bot comes for the player and holds on until the player struggles free.
            // The bots' minds follow the lesson (TutorialBots): 7-1 dodge dives, 7-2 run and struggle, 7-3 hunt.
            if (bots != null)
            {
                bots.Target = Pawn;
                bots.Now = lesson.goal == Goal.Tackle ? TutorialBots.Mode.Dodge
                         : lesson.goal == Goal.Hold ? TutorialBots.Mode.Evade
                         : lesson.goal == Goal.Escape ? TutorialBots.Mode.Hunt
                         : TutorialBots.Mode.Wander;
            }
        }

        void Done()
        {
            var finished = lessons[current];
            lastDone = finished.number;
            doneTitle = finished.title;
            praiseUntil = Time.time + PraiseFor;
            CueDone();
            if (current + 1 < lessons.Count) Begin(current + 1);
        }

        void Update()
        {
            if (Finished)
            {
                if (Time.time >= goalAt + GoalWait) { goalAt = float.MaxValue; LeaveToLobby(); }
                return;
            }
            var pawn = Pawn;
            if (pawn == null || current < 0) return;
            // The opening (TutorialIntro: the eagle's ride and the crash landing): the first lesson's clock starts after it.
            if (TutorialIntro.Playing) { lessonStart = Time.time; hasLast = false; return; }
            CueUpdate();
            var hips = pawn.Hips.position;
            var lesson = lessons[current];
            if (pawn.Diving) lastDive = Time.time;
            // A dive begun in the air: off the floor for a moment (a jump, not the dive's own lift) when the dive starts.
            if (pawn.Diving && !wasDiving && airFor >= 0.08f) airDived = true;
            wasDiving = pawn.Diving;
            airFor = pawn.Grounded ? 0f : pawn.Diving ? airFor : airFor + Time.deltaTime;
            switch (lesson.goal)
            {
                case Goal.Reach:
                    if (lesson.zone.Contains(hips)) Done();
                    break;
                case Goal.Hurdles:
                    for (int i = 0; i < hurdles.Length; i++)
                    {
                        float x = TutorialLayout.HurdleX[i];
                        if (hasLast && lastHips.x < x && hips.x >= x && Mathf.Abs(hips.z - TutorialLayout.HurdleZ) < TutorialLayout.HurdleLength * 0.5f)
                            hurdles[i] = true;
                    }
                    if (Array.TrueForAll(hurdles, h => h) && lesson.zone.Contains(hips)) Done();
                    break;
                case Goal.UnderBar:
                    var bar = LabLayout.LimboCenter;
                    // R856 (user 11-26 "넘어가도 클리어가 된다"): only a dive that takes the hips under the bar counts -
                    // not a jump over it, nor walking under it (the body squeezes through). Either way says so.
                    if (hasLast && lastHips.z > bar.z && hips.z <= bar.z && Mathf.Abs(hips.x - bar.x) < TutorialLayout.LimboHalfSpan)
                    {
                        if (hips.y < LabLayout.LimboClearance && Time.time - lastDive < TutorialLayout.UnderBarDiveWindow) underBar = true;
                        else { overBarUntil = Time.time + 3f; CueRefused(); }
                    }
                    if (underBar && lesson.zone.Contains(hips)) Done();
                    break;
                case Goal.AirDive:
                    if (airDived && lesson.zone.Contains(hips)) Done();
                    break;
                case Goal.Step:
                    if (stepped) Done();
                    break;
                case Goal.DiagHit:
                    if (diagHit) Done();
                    break;
                case Goal.Sprint:
                    sprintFor = pawn.Sprinting && pawn.Grounded ? sprintFor + Time.deltaTime : 0f;
                    if (sprintFor >= TutorialLayout.SprintNeeded) sprinted = true;
                    if (sprinted && lesson.zone.Contains(hips)) Done();
                    break;
                case Goal.StandOnTop:
                    bool onTop = lesson.top.Contains(new Vector2(hips.x, hips.z)) && hips.y > lesson.topY + 0.1f   // standing hips are about 0.25 m above the feet
                                 && pawn.Grounded && !pawn.Climbing && pawn.State == PawnState.Active;
                    onTopFor = onTop ? onTopFor + Time.deltaTime : 0f;
                    if (onTopFor >= 0.3f) Done();
                    break;
                case Goal.Tackle:
                    // A bot knocked over near the player just after the player's dive.
                    if (bots != null && Time.time - lastDive < TutorialLayout.TackleWindow)
                        for (int i = 0; i < bots.Count; i++)
                        {
                            var bot = bots[i];
                            if (bot != null && bot.State != PawnState.Active
                                && Vector3.Distance(bot.Hips.position, hips) < TutorialLayout.TackleRange) { Done(); break; }
                        }
                    break;
                case Goal.Hold:
                    holdFor = pawn.HoldingPawn(out _) ? holdFor + Time.deltaTime : 0f;
                    if (holdFor >= TutorialLayout.GrabHold) Done();
                    break;
                case Goal.Escape:
                    // Held for a moment, then free again by the player's own struggle: only a struggle that fills the
                    // gauge gives the second of grab immunity (RagdollPawn struggleFreeTime) - R, a fall or the bot
                    // letting go do not, and start the count again.
                    if (pawn.BeingHeld) heldFor += Time.deltaTime;
                    else if (heldFor >= TutorialLayout.HeldBeforeEscape && pawn.GrabImmune) Done();
                    else heldFor = 0f;
                    break;
                case Goal.Goal:
                    if (lesson.zone.Contains(hips) && pawn.Grounded)
                    {
                        lastDone = lesson.number;
                        goalAt = Time.time;
                        CueGoal();
                        marker.gameObject.SetActive(false);
                        GameSettings.SetBool(DoneKey, true);
                    }
                    break;
            }
            lastHips = hips;
            hasLast = true;
        }

        void OnFell(ICharacterDriver who, KillVolume volume) => Fell(who, volume.RespawnDelay);

        void OnSplash(ICharacterDriver who, WaterZone water) => Fell(who, water.RespawnDelay);

        // The notice and the sounds of a fall: the pawn comes back to the lesson's start after the delay.
        void Fell(ICharacterDriver who, float delay)
        {
            if (spawner == null || who != spawner.Driver) return;
            fellUntil = Time.time + delay + 1.2f;
            CueFell(delay);
            hasLast = false;
        }

        // The Esc menu's line under its title: the lesson the player is on ("3-1단계 · 허들 넘기").
        string MenuLine()
        {
            if (Finished) return Loc.T("모든 단계를 마쳤어요");
            if (current < 0 || current >= lessons.Count) return "";
            var lesson = lessons[current];
            return Loc.F("{0}단계 {1}", lesson.label, Loc.T(lesson.title));
        }

        // The Esc menu's leave: open only when the tutorial was done before (a replay) or is finished now.
        void Leave()
        {
            if (!skipOpen && !Finished)
            {
                noSkipUntil = Time.time + 3f;
                CueRefused();
                return;
            }
            GameSettings.SetBool(DoneKey, true);
            LeaveToLobby();
        }

        // R842: behind the scene transition's board, as the intro goes to the lobby (a bare LoadScene froze on the
        // tutorial's last frame until the lobby was up). The Esc menu closes first, so it is not left on the screen.
        static void LeaveToLobby()
        {
            GameMenu.Close();
            SceneTransition.ToLobby(new Vector2(.5f, .5f));
        }
    }
}
