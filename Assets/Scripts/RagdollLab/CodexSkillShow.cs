using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering;
#if CF_URP
using UnityEngine.Rendering.Universal;
#endif

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1135 ⑤ (the user, 2026-12-23: "왼쪽에서는 실제로 마우스로 클릭 하거나 버튼을 눌렀을 때 기물이 스킬을 보여줄 수 있어야 함 인 게임에서"):
    /// a piece doing one of its skills for the lobby's 기물 도감. Not a film: the match's own body, skill code, effects and sounds,
    /// played by a script (Pawn Rush's are PawnRushFxSheet's, Sword Fight's are the test bed's, SwordFightSkillProbe).
    ///
    /// Nor a picture on the page ("동영상 말고 3d로"): it stands far from the lobby, but the whole page is seen by its camera, the
    /// lobby's soft hall behind. The camera begins exactly where the lobby's sees the piece on its stand, in the same light, so
    /// the piece seems to step off it; the floor opens from the stand (CodexFloor.shader), the camera swings out and goes
    /// with the piece, and at the end all of it closes round the piece on its stand again.
    ///
    /// The piece holds and wears what it would in a match (CourtAppearance.Dress), and its effects are the match's components: what a
    /// sword skin comes to change there (SwordFightPawn.SkinItem) shows here without a line of its own.
    ///
    /// Everything is made as a skill begins and gone as it ends. What a match sets for the whole program - gravity, the
    /// physics step, SwordReworkNow, the ultimates' hooks, the effects' camera - is set for that long and put back after, and
    /// only where it is still what was set here. No rule and no number of either game is changed.
    /// </summary>
    [DefaultExecutionOrder(-80)]   // as the test bed: before the skills (-75), the sword (-60) and the pawn (-50)
    public sealed class CodexSkillShow : MonoBehaviour, ISkillShow
    {
        /// <summary>A whole number of both games' squares (1.75 m, 2 m) from the lobby.</summary>
        static readonly Vector3 Centre = new Vector3(1400f, 0f, 0f);
        const float SwordHalf = 7f, RushHalf = 24f;
        /// <summary>Where the Pawn Rush piece stands: the floor's long side is ahead of it.</summary>
        static readonly Vector3 RushSpot = Centre + new Vector3(0f, 0f, -12f);
        const float Settle = 0.3f, Longest = 28f;
        /// <summary>The camera's way out from the stand, back to it, and back when another skill waits; how far out it is as the skill
        /// begins (seconds).</summary>
        const float WayOut = 1.15f, WayHome = 0.9f, WayHomeSoon = 0.4f, Lead = 0.8f;
        /// <summary>The effects' volumes are seen by this camera and no other: a layer nothing else uses.</summary>
        internal const int LookLayer = 30;
        /// <summary>The floor's rendering layer (CodexFloor.shader): of the lamps only the key has it.</summary>
        const uint FloorLayer = 1u << 5;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install() => SkillTheatre.Open = space =>
        {
            var show = new GameObject("Codex skill show").AddComponent<CodexSkillShow>();
            show.space = space;
            return show;
        };

        /// <summary>One piece of the scene, and the input it is given every physics step.</summary>
        sealed class Actor
        {
            public RagdollPawn pawn;
            public SwordFightPawn sword;   // null in Pawn Rush
            public Vector3 spot, face, move, aim;
            public bool jump, click, clickHeld, grab, sprint;
            public int press = -1;         // Pawn Rush: the skill slot whose key goes down
            public float cutAge = -1f;     // Sword Fight: a click cut under way
            public Vector3 cutAim;
            public Actor at;               // whom it keeps aiming at
            public List<Renderer> unseen;  // its parts while the floor has not opened to it (or has closed before it)
            public float above = 0.75f, below = 0.4f;   // its top over its hips, and its hips over the floor (m)
            public Vector3 Hips => pawn.Hips.position;
        }

        Func<Rect> space;   // the part of the screen the pieces keep to
        CodexShowCast cast;
        GameObject house;
        GameObject kit;   // the sounds, made once for all the skills of one visit (they are cut and levelled as they are made); the effects beside them
        Camera view;
        readonly List<Actor> actors = new List<Actor>();
        Actor me;
        bool playing, staged;
        bool again;   // an ultimate: whoever falls off the board is stood up again
        float since;
        Coroutine running;
        (PieceKind piece, int team, bool sword, string key)? next;   // pressed while one is going on
        Vector3 eye, eyeSpeed, way = new Vector3(0.8f, 0.5f, -0.4f);   // way: from what is seen to the camera
        bool eyeSet, small;     // small: Sword Fight's board, there whole
        float hurry, nearest;   // nearest: how near the camera may come
        Vector2 turned;         // the player's own turn of the camera (degrees round, over), and how far off (1: as it is set)
        float zoom = 1f;
        // From the stand (0) out to the skill (1), and the piece's facing the stand's camera goes by.
        float opened, openTime, homeYaw, tall = 1.1f;   // tall: the piece's height as it is drawn here
        bool leaving, alone;    // alone: on the way home the others and the effects are gone
        SwordFightSkillFx swordFx;   // Sword Fight's effects, and whether its E is still to come (its marks before the press)
        bool edgeToCome;
        GameObject stand;
        Material floorLook;
        Vector3 round, roundSpeed;   // the middle of the floor that is there
        float ring, thin;            // how far it reaches, and how much of that thins out
        Transform lamps;
        float fov = 36f, lobbyYaw;
        readonly List<Vector3> frame = new List<Vector3>();   // what stays in the picture beside the pieces themselves
        readonly List<Vector3> seen = new List<Vector3>();
        static readonly int RoundId = Shader.PropertyToID("_Round");

        public bool Playing => this != null && playing;

        // ---------------------------------------------------------------- the page's calls

        public void Play(PieceKind piece, int team, bool sword, string key)
        {
            if (this == null) return;
            if (playing && staged)
            {
                // The one going on goes back to its stand first, quickly.
                next = (piece, team, sword, key);
                if (leaving) return;
                if (running != null) StopCoroutine(running);
                foreach (var a in actors) if (a.pawn != null && a.pawn.SkillRunning) a.pawn.ResetSkill();
                running = StartCoroutine(Leave(WayHomeSoon));
                return;
            }
            Begin(piece, team, sword, key);
        }

        void Begin(PieceKind piece, int team, bool sword, string key)
        {
            Clear();
            if (cast == null) cast = Resources.Load<CodexShowCast>("CodexShowCast");
            if (cast == null || cast.pawnPrefab == null) return;
            playing = true;
            since = Time.unscaledTime;
            running = StartCoroutine(Run(piece, team == Teams.Black ? Teams.Black : Teams.White, sword, key));
        }

        public void Turn(float roundBy, float overBy)
        {
            if (this == null || !staged) return;
            var was = Looking();
            turned.x += roundBy;
            float set = Mathf.Asin(Mathf.Clamp(way.y, -1f, 1f)) * Mathf.Rad2Deg;
            turned.y = Mathf.Clamp(set + turned.y + overBy, 6f, 80f) - set;
            if (!eyeSet || me == null || me.pawn == null) return;
            var by = Looking() * Quaternion.Inverse(was);
            eye = me.Hips + by * (eye - me.Hips);
            eyeSpeed = by * eyeSpeed;
        }

        public void Zoom(float by)
        {
            if (this != null && staged) zoom = Mathf.Clamp(zoom * by, 0.55f, 1.7f);
        }

        public void Stop()
        {
            if (this != null) Clear();
        }

        public void Dispose()
        {
            if (this == null) return;
            Clear();
            Destroy(gameObject);
        }

        void Awake() => FxPixels.Remember = true;

        void OnDestroy()
        {
            Clear();
            if (floorLook != null) Destroy(floorLook);
            if (measured != null) Destroy(measured);
        }

        void Clear()
        {
            if (running != null) StopCoroutine(running);
            running = null;
            next = null;
            if (staged && LobbyStage.Current != null) LobbyStage.Current.Theatre(null);
            playing = staged = again = leaving = alone = false;
            foreach (var a in actors) if (a.pawn != null && a.pawn.SkillRunning) a.pawn.ResetSkill();
            // Off at once, gone at the frame's end: with this camera away the effects would take the lobby's for the frame's rest.
            if (house != null) { house.SetActive(false); Destroy(house); }   // (the effects' own ends put the lobby's lights back)
            ClearEffects();
            if (kit != null) foreach (var voice in kit.GetComponentsInChildren<AudioSource>()) voice.Stop();
            foreach (var a in actors) PutAway(a);
            actors.Clear();
            RagdollPawn.ResetSetThree();
            frame.Clear();
            eyeSet = false;
            turned = Vector2.zero;
            zoom = 1f;
            me = null;
            house = null;
            view = null;
            TakeBack();
        }

        static void PutAway(Actor a)
        {
            if (a.pawn == null) return;
            a.pawn.gameObject.SetActive(false);
            Destroy(a.pawn.gameObject);
        }

        void ClearEffects()
        {
            if (kit != null)
                foreach (var part in kit.GetComponents<MonoBehaviour>())
                    if (part is PawnRushSkillFx || part is SwordFightSkillFx || part is PawnRushPlanMarks) { part.enabled = false; Destroy(part); }
            // What a skill leaves standing on a course: the rook's walls, the bishop's puddles.
            foreach (var wall in PawnRushKitWall.All.ToArray())
                if (wall != null && (wall.Middle - Centre).sqrMagnitude < 100f * 100f) { wall.gameObject.SetActive(false); Destroy(wall.gameObject); }
        }

        /// <summary>Half the way home: nothing but the piece itself is left on what is still there of the floor.</summary>
        void LeaveAlone()
        {
            alone = true;
            if (me.pawn.SkillRunning) me.pawn.ResetSkill();
            ClearEffects();
            foreach (var a in actors) if (a != me) PutAway(a);
            actors.RemoveAll(a => a != me);
        }

        IEnumerator Run(PieceKind piece, int team, bool sword, string key)
        {
            yield return null;   // the one before is gone from here on
            BuildHouse(sword);
            SetWorld();
            var script = sword ? Sword(piece, team, key) : Rush(piece, team, key);
            while (script.MoveNext()) yield return script.Current;
            script = Leave(WayHome);
            while (script.MoveNext()) yield return script.Current;
        }

        /// <summary>Back to the stand, then the lobby's own piece on it - or the skill that waits.</summary>
        IEnumerator Leave(float time)
        {
            leaving = true;
            again = false;
            if (me != null && me.pawn != null)
            {
                if (me.Hips.y < Centre.y - 0.2f) Stand(me, me.spot, me.face);
                me.move = Vector3.zero;
                homeYaw = Yaw(me.pawn.Facing);
                openTime = GameSettings.ReduceShake ? 0.01f : time;
                while (opened > 0f)
                {
                    if (!alone && opened < 0.55f) LeaveAlone();
                    yield return null;
                }
            }
            running = null;
            var then = next;
            Clear();
            if (then != null) Begin(then.Value.piece, then.Value.team, then.Value.sword, then.Value.key);
        }

        void Update()
        {
            if (!playing) return;
            if (Time.unscaledTime - since > Longest) { Clear(); return; }
            // Every frame before the effects shake it (LateUpdate 210).
            if (view != null && staged) Aim();
        }

        /// <summary>The marks before Sword Fight's E stand on the board: from when it is all there till the press.</summary>
        void MarkReady()
        {
            if (swordFx == null) return;
            var skills = me != null && me.sword != null ? me.sword.Skills : null;
            if (skills == null || skills.EdgeStage != SfEdge.None) edgeToCome = false;
            swordFx.ReadyMarks = edgeToCome && opened >= 1f && !leaving;
        }

        static float Yaw(Vector3 v) => Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;

        /// <summary>How the camera looks at the skill: its set way and the player's turn of it.</summary>
        Quaternion Looking() => Quaternion.Euler(Mathf.Asin(Mathf.Clamp(way.y, -1f, 1f)) * Mathf.Rad2Deg + turned.y, Yaw(-way) + turned.x, 0f);

        /// <summary>The camera keeps its way of looking and moves so that the pieces (and <see cref="frame"/>) just fit their part of the
        /// screen; on the way out from the stand and home to it, somewhere between that and the lobby's own view of the stand.</summary>
        void Aim()
        {
            float dt = Time.deltaTime;
            opened = Mathf.MoveTowards(opened, leaving ? 0f : 1f, dt / Mathf.Max(0.01f, openTime));
            MarkReady();
            var turn = Looking();
            seen.Clear();
            Vector3 mine = me != null && me.pawn != null ? me.Hips : Centre;
            const float with = 9f;   // what is further than this from the one who plays the skill is let go: it is the one to watch
            foreach (var p in frame) if (Flat(p - mine).sqrMagnitude < 14f * 14f) seen.Add(p);
            foreach (var a in actors)
            {
                if (a.pawn == null || a.Hips.y < Centre.y - 2.2f) continue;   // and one that fell off
                Vector3 at = a.Hips, off = at - a.spot;
                if (a != me && (Flat(off).sqrMagnitude > 5f * 5f || Flat(at - mine).sqrMagnitude > with * with)) continue;   // or was sent flying
                at.y = Mathf.Min(at.y, Centre.y + 4.5f);
                seen.Add(at + Vector3.up * (a.above + 0.15f));
                seen.Add(at - Vector3.up * (a.below + 0.1f));
                float side = a.sword != null ? 0.7f : 0.5f;
                seen.Add(at + turn * Vector3.right * side);
                seen.Add(at - turn * Vector3.right * side);
            }
            if (seen.Count == 0) return;
            // Their part of the screen, as slopes from the camera's line of sight.
            view.fieldOfView = fov;
            float tall = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad), wide = tall * view.aspect;
            var part = space != null ? space() : new Rect(0f, 0f, 1f, 1f);
            float left = (2f * part.xMin - 1f) * wide, right = (2f * part.xMax - 1f) * wide, low = (2f * part.yMin - 1f) * tall, high = (2f * part.yMax - 1f) * tall;
            float r = float.MinValue, l = float.MinValue, u = float.MinValue, d = float.MinValue, near = float.MaxValue;
            var back = Quaternion.Inverse(turn);
            foreach (var p in seen)
            {
                Vector3 q = back * (p - Centre);
                r = Mathf.Max(r, q.x - right * q.z);
                l = Mathf.Max(l, left * q.z - q.x);
                u = Mathf.Max(u, q.y - high * q.z);
                d = Mathf.Max(d, low * q.z - q.y);
                near = Mathf.Min(near, q.z);
            }
            float far = Mathf.Max((r + l) / (right - left), (u + d) / (high - low), nearest - near) * zoom;
            Vector3 to = Centre + turn * new Vector3((r - l - (right + left) * far) * 0.5f, (u - d - (high + low) * far) * 0.5f, -far);
            // Slowly, but at once after a piece that is about to leave its part of the screen.
            bool lost = false;
            if (eyeSet)
            {
                Vector3 q = back * (mine + Vector3.up * 0.4f - eye);
                float z = Mathf.Max(0.1f, q.z), x = Mathf.InverseLerp(left, right, q.x / z), y = Mathf.InverseLerp(low, high, q.y / z);
                lost = x < 0.03f || x > 0.97f || y < 0.03f || y > 0.97f;
            }
            hurry = Mathf.MoveTowards(hurry, lost ? 1f : 0f, dt * (lost ? 12f : 1.5f));
            eye = eyeSet ? Vector3.SmoothDamp(eye, to, ref eyeSpeed, Mathf.Lerp(0.3f, 0.07f, hurry)) : to;
            if (!eyeSet) eyeSpeed = Vector3.zero;
            eyeSet = true;

            Vector3 ground = new Vector3(mine.x, Centre.y, mine.z);
            Vector3 at0 = eye;
            float k = Ease(opened);
            if (k < 1f && Home(out float yaw, out float pitch, out Vector3 there))
            {
                // Round the piece, not straight across: it slides over the screen from the one place to the other.
                Vector3 here = back * (ground - eye), e = turn.eulerAngles;
                here.z = Mathf.Max(1f, here.z);
                float z = there.z * Mathf.Pow(here.z / there.z, k);
                turn = Quaternion.Euler(Mathf.LerpAngle(pitch, e.x, k), Mathf.LerpAngle(yaw, e.y, k), 0f);
                at0 = ground - turn * new Vector3(Mathf.Lerp(there.x / there.z, here.x / here.z, k) * z, Mathf.Lerp(there.y / there.z, here.y / here.z, k) * z, z);
            }
            view.transform.SetPositionAndRotation(at0, turn);
            if (lamps != null)
            {
                // The lobby's party light goes with its camera; so does this one.
                lamps.position = small ? Centre : ground;
                lamps.rotation = Quaternion.Euler(0f, turn.eulerAngles.y - lobbyYaw, 0f);
            }
            Floor(ground, dt);
        }

        static float Ease(float x) => x * x * x * (x * (6f * x - 15f) + 10f);

        /// <summary>The lobby's view of the piece on its stand, as if that were this one: the camera's turn and where in its sight the spot
        /// under the piece is.</summary>
        bool Home(out float yaw, out float pitch, out Vector3 there)
        {
            yaw = pitch = 0f;
            there = default;
            var stage = LobbyStage.Current;
            if (stage == null || stage.View == null || !stage.OnStand(out var on) || on.Tall < 0.01f) return false;
            var from = stage.View.transform;
            there = Quaternion.Inverse(from.rotation) * (on.Foot - from.position) * (tall / on.Tall);
            pitch = from.eulerAngles.x;
            yaw = from.eulerAngles.y - on.Facing + homeYaw;
            return there.z > 0.1f;
        }

        /// <summary>The floor that is there: from nothing on the stand to all of it, going with the piece. The stand sinks into it, and comes
        /// up under the piece at the end; the others are seen once it has opened to them.</summary>
        void Floor(Vector3 ground, float dt)
        {
            if (small && !leaving) round = me != null ? me.spot : Centre;
            else round = small ? ground : Vector3.SmoothDamp(round, ground, ref roundSpeed, leaving ? 0.1f : 0.35f);
            float k = Mathf.SmoothStep(0f, 1f, opened), reach = ring * k * k, soft = Mathf.Min(thin, reach * 0.6f);
            if (floorLook != null) floorLook.SetVector(RoundId, new Vector4(round.x, round.z, reach, soft));
            if (stand != null)
            {
                Vector3 at = leaving || me == null ? ground : me.spot;
                stand.transform.position = at + Vector3.up * Mathf.Lerp(0.006f, -0.4f, Mathf.InverseLerp(0.45f, 0.9f, opened));
                bool on = opened < 0.95f;
                if (stand.activeSelf != on) stand.SetActive(on);
            }
            foreach (var a in actors)
            {
                if (a == me || a.pawn == null) continue;
                bool there = Flat(a.Hips - round).magnitude < reach - soft * 0.4f;
                if (there && a.unseen != null)
                {
                    foreach (var part in a.unseen) if (part != null) part.forceRenderingOff = false;
                    a.unseen = null;
                }
                else if (!there && a.unseen == null)
                {
                    a.unseen = new List<Renderer>();
                    foreach (var part in a.pawn.GetComponentsInChildren<Renderer>(true))
                        if (!part.forceRenderingOff) { part.forceRenderingOff = true; a.unseen.Add(part); }
                }
            }
        }

        void FixedUpdate()
        {
            foreach (var a in actors)
            {
                if (a.pawn == null) continue;
                if (again && a != me && a.Hips.y < Centre.y - 3f) Stand(a, a.spot, a.face);
                if (a.at != null && a.at.pawn != null) a.aim = (a.at.Hips + Vector3.down * 0.7f - (a.Hips + Vector3.up * 0.55f)).normalized;
                if (a.sword != null) SwordStep(a);
                else RushStep(a);
                a.jump = a.click = false;
                a.press = -1;
            }
        }

        static void RushStep(Actor a)
        {
            a.pawn.SetInput(new PawnInput
            {
                move = a.move, aim = a.aim, sprint = a.sprint, jump = a.jump, shove = a.click, shoveHeld = a.click || a.clickHeld, grab = a.grab,
                ability = a.press == 1, ability2 = a.press >= 3, ability3 = a.press == 2,
            });
            a.pawn.SetSkillInput(a.press == 0);
        }

        // ability2 is Sword Fight's "a click cuts" (the players' way of holding the sword).
        static void SwordStep(Actor a)
        {
            var input = new PawnInput { move = a.move, aim = a.aim, jump = a.jump, shove = a.click, shoveHeld = a.click, ability2 = true };
            if (a.cutAge >= 0f)
            {
                float dt = Time.fixedDeltaTime;
                a.cutAge += dt;
                bool click = a.cutAge > 2.5f * dt && a.cutAge < 3.5f * dt;
                input = new PawnInput { aim = a.cutAim, ability2 = true, shove = click, shoveHeld = click };
                if (a.cutAge > SwordFightPawn.SwingDuration + 0.15f) a.cutAge = -1f;
            }
            a.sword.SetInput(input);
        }

        // ---------------------------------------------------------------- the floor, the camera, the light

        void BuildHouse(bool sword)
        {
            if (kit == null)
            {
                kit = new GameObject("Codex skill kit");
                kit.transform.SetParent(transform, false);
            }
            house = new GameObject("Codex skill stage");
            house.transform.position = Centre;
            float half = sword ? SwordHalf : RushHalf;
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Codex floor";
            floor.transform.SetParent(house.transform, false);
            floor.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(2f * half, 1f, 2f * half);
            var board = MenuArt.Board(8, MenuArt.Maple, MenuArt.Walnut, 0.35f);
            if (floorLook == null)
            {
                var shader = Resources.Load<Shader>("Lobby/CodexFloor");
                if (shader != null) floorLook = new Material(shader) { name = "Codex floor", mainTexture = board.mainTexture };
            }
            if (floorLook != null) floorLook.SetVector(RoundId, Vector4.zero);
            var look = floorLook != null ? floorLook : board;
            floor.GetComponent<Renderer>().sharedMaterial = look;
            if (!sword)
            {
                // 2 m squares: three boards of eight each way (the board's picture does not repeat).
                floor.GetComponent<Renderer>().enabled = false;
                for (int i = 0; i < 9; i++)
                {
                    var part = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    part.name = "Codex board";
                    Destroy(part.GetComponent<Collider>());
                    part.transform.SetParent(house.transform, false);
                    part.transform.localPosition = new Vector3((i % 3 - 1) * 16f, 0f, (i / 3 - 1) * 16f);
                    part.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    part.transform.localScale = new Vector3(16f, 16f, 1f);
                    part.GetComponent<Renderer>().sharedMaterial = look;
                }
            }

            small = sword;
            nearest = 5.5f;
            hurry = 0f;
            ring = sword ? 26f : 11f;
            thin = sword ? 3f : 4.5f;
            var stage = LobbyStage.Current;
            var lobby = stage != null ? stage.View : null;
            fov = lobby != null ? lobby.fieldOfView : 36f;
            lobbyYaw = lobby != null ? lobby.transform.eulerAngles.y : 0f;

            // The lobby's party light (LobbyStage.HallPartyLight), from far enough off to light all of the floor alike.
            lamps = new GameObject("Codex lamps").transform;
            lamps.SetParent(house.transform, false);
            float lit = sword ? 11f : 15f;
            Lamp("Key", new Vector3(-3.4f, 3.2f, -4.4f), lit, 0xFFEBD0, 1.15f, ~0u, true);
            Lamp("Fill", new Vector3(4.6f, 0.8f, -4.2f), lit, 0xC6C4EA, 0.24f, ~FloorLayer, false);
            Lamp("Edge", new Vector3(3.4f, 2.8f, 4.2f), lit, 0xFFBE70, 1.5f, ~FloorLayer, false);

            if (stage != null && stage.Reflected != null)
            {
                // The lobby's hall in what shines here too, or the stand's gold and the pieces turn to the sky's blue.
                var probe = new GameObject("Codex reflection").AddComponent<ReflectionProbe>();
                probe.transform.SetParent(house.transform, false);
                probe.mode = ReflectionProbeMode.Custom;
                probe.customBakedTexture = stage.Reflected;
                probe.size = Vector3.one * 160f;
                probe.intensity = LobbyStage.ReflectedBy;
                probe.importance = 1;
            }

            var go = new GameObject("Codex skill camera");
            go.transform.SetParent(house.transform, false);
            view = go.AddComponent<Camera>();
            view.nearClipPlane = 0.1f;
            view.farClipPlane = 140f;
            view.fieldOfView = fov;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.03f, 0.018f, 0.011f);
            view.cullingMask = ~((1 << 4) | (1 << 5));   // not the lobby's page piece, nor any canvas
            view.allowHDR = true;
            view.enabled = false;
            if (lobby != null) view.depth = lobby.depth + 1f;
#if CF_URP
            // The lobby's own grade, and over it the effects' volumes.
            var data = go.AddComponent<UniversalAdditionalCameraData>();
            var its = lobby != null ? lobby.GetUniversalAdditionalCameraData() : null;
            data.renderPostProcessing = its == null || its.renderPostProcessing;
            data.antialiasing = its != null ? its.antialiasing : AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            if (its != null) data.antialiasingQuality = its.antialiasingQuality;
            data.volumeLayerMask = (its != null ? its.volumeLayerMask.value : 0) | 1 << LookLayer;
            if (its != null) data.volumeTrigger = its.volumeTrigger != null ? its.volumeTrigger : lobby.transform;
            data.requiresDepthTexture = true;
            data.requiresColorTexture = true;
            house.AddComponent<CodexShowVolumes>();
            house.AddComponent<CodexShowLight>().Begin(view);
#endif
            PawnRushSkillFx.PrepareCamera(view);
            if (stage != null && stage.PageSheet != null)
            {
                // The hall behind the page: the sheet is read by the place on the screen, so it only has to cover it.
                var hall = GameObject.CreatePrimitive(PrimitiveType.Quad);
                hall.name = "Codex hall";
                Destroy(hall.GetComponent<Collider>());
                hall.transform.SetParent(go.transform, false);
                hall.transform.localPosition = new Vector3(0f, 0f, 60f);
                hall.transform.localScale = new Vector3(600f, 400f, 1f);
                var sheet = hall.GetComponent<Renderer>();
                sheet.sharedMaterial = stage.PageSheet;
                sheet.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>A lamp far enough off to light a circle of <paramref name="reach"/> evenly, <paramref name="power"/> where it
        /// is aimed (as a sun's).</summary>
        void Lamp(string what, Vector3 from, float reach, int colour, float power, uint layers, bool shadows)
        {
            const float off = 32f;
            var go = new GameObject("Codex " + what);
            go.transform.SetParent(lamps, false);
            go.transform.localPosition = from.normalized * off;
            go.transform.localRotation = Quaternion.LookRotation(-from);
            var light = go.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = MenuArt.Hex(colour);
            light.intensity = power * off * off;
            light.range = off * 3f;
            light.spotAngle = 2f * Mathf.Atan(reach / off) * Mathf.Rad2Deg;
            light.innerSpotAngle = light.spotAngle * 0.6f;
            light.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            light.shadowStrength = 0.7f;
            light.renderingLayerMask = unchecked((int)layers);
#if CF_URP
            light.GetUniversalAdditionalLightData().renderingLayers = layers;
#endif
        }

        /// <summary>The side the camera looks from.</summary>
        void Look(Vector3 from, Vector3 to) => way = (from - to).normalized;

        /// <summary>A spot of the floor that stays in the picture.</summary>
        void Keep(Vector3 at) => frame.Add(at);

        /// <summary>The pieces stand: from here the page is seen by this camera, first just as the lobby's saw it.</summary>
        void Raise()
        {
            staged = true;
            if (view == null || me == null) return;
            foreach (var a in actors) Measure(a);
            tall = me.above + me.below;
            homeYaw = Yaw(me.face);
            round = me.spot;
            var stage = LobbyStage.Current;
            bool home = Home(out _, out _, out _);
            opened = home ? 0f : 1f;
            openTime = GameSettings.ReduceShake ? 0.01f : WayOut;
            if (home && stage.OnStand(out var on)) stand = stage.StandCopy(house.transform, tall / on.Tall);
            if (stage != null)
            {
                view.targetTexture = stage.View != null ? stage.View.targetTexture : null;
                stage.Theatre(view);
            }
            Aim();
            view.enabled = true;
        }

        /// <summary>How high it stands over the floor as it is drawn (its bounds are far wider than it is).</summary>
        void Measure(Actor a)
        {
            var skin = a.pawn != null ? a.pawn.skin : null;
            if (skin == null || skin.sharedMesh == null) return;
            if (measured == null) measured = new Mesh { name = "Codex measure" };
            skin.BakeMesh(measured, true);
            measured.GetVertices(corners);
            var place = Matrix4x4.TRS(skin.transform.position, skin.transform.rotation, Vector3.one);
            float top = float.MinValue;
            foreach (var v in corners) top = Mathf.Max(top, place.MultiplyPoint3x4(v).y);
            float hips = a.Hips.y;
            if (top - hips < 0.2f || top - hips > 3f) return;
            a.above = top - hips;
            a.below = Mathf.Clamp(hips - Centre.y, 0.1f, 1.5f);
        }

        Mesh measured;
        readonly List<Vector3> corners = new List<Vector3>();

        // ---------------------------------------------------------------- what a match sets for the whole program

        Vector3 gravityWas, gravitySet;
        float stepWas, stepSet;
        bool worldSet, swordOnlyWas;
        SwordMatchSettings rules;
        Func<int, float> comeback;
        Func<RagdollPawn, bool> untouchable;

        void SetWorld()
        {
            worldSet = true;
            gravityWas = Physics.gravity;
            stepWas = Time.fixedDeltaTime;
            Physics.gravity = gravitySet = Vector3.down * 9.81f * (cast.tuning != null ? cast.tuning.values.gravityScale : 1f);
            Time.fixedDeltaTime = stepSet = 1f / 120f;
            PawnRushSkillFx.ViewOverride = view;
            SwordFightSkillFx.ViewOverride = view;
            swordOnlyWas = SwordFightSkills.GuardTakesSwordOnly;
        }

        void TakeBack()
        {
            if (!worldSet) return;
            worldSet = false;
            if (Physics.gravity == gravitySet) Physics.gravity = gravityWas;
            if (Mathf.Approximately(Time.fixedDeltaTime, stepSet)) Time.fixedDeltaTime = stepWas;
            PawnRushSkillFx.ViewOverride = null;
            SwordFightSkillFx.ViewOverride = null;
            if (rules != null)
            {
                if (SwordReworkNow.Settings == rules) SwordReworkNow.Clear();
                SwordFightSkills.GuardTakesSwordOnly = swordOnlyWas;
                rules = null;
            }
            if (comeback != null)
            {
                if (RagdollPawn.TeamComeback == comeback) RagdollPawn.TeamComeback = null;
                if (RagdollPawn.SkillUntouchable == untouchable) RagdollPawn.SkillUntouchable = null;
                PawnRushSkillFx.GridShift = Vector2.zero;
                comeback = null;
                untouchable = null;
            }
        }

        // ---------------------------------------------------------------- the pieces

        Actor Make(PieceKind piece, int team, Vector3 at, Vector3 face, bool self)
        {
            var pawn = Instantiate(cast.pawnPrefab, at + Vector3.up * 0.02f, Quaternion.LookRotation(face));
            pawn.name = pawn.DisplayName = "Codex " + piece;
            if (cast.tuning != null) pawn.tuning = cast.tuning;
            pawn.Team = team;
            if (team == Teams.Black && pawn.skin != null)
            {
                var black = Resources.Load<Material>("PieceModels/Black/Pawn");
                if (black != null) pawn.skin.sharedMaterial = black;
            }
            foreach (var rb in pawn.bodies) { rb.solverIterations = 24; rb.solverVelocityIterations = 6; }
            pawn.IsSelf = self;
            var actor = new Actor { pawn = pawn, spot = at, face = face, aim = face };
            actors.Add(actor);
            if (self) me = actor;
            return actor;
        }

        static void Stand(Actor a, Vector3 at, Vector3 face)
        {
            a.pawn.Teleport(at + Vector3.up * (a.pawn.standHeight + 0.02f), face);
            a.aim = face;
            a.move = Vector3.zero;
            if (a.sword != null && a.sword.Skills != null) a.sword.Skills.ResetSkill();
        }

        // ---------------------------------------------------------------- Pawn Rush

        static bool FindShot(int id, out PawnRushFxSheet.Shot shot)
        {
            foreach (var each in PawnRushFxSheet.Shots)
                if (each.id == id && !string.IsNullOrEmpty(each.script)) { shot = each; return true; }
            shot = default;
            return false;
        }

        IEnumerator Rush(PieceKind piece, int team, string key)
        {
            Vector3 ground = RushSpot, face = Vector3.forward, right = Vector3.right;
            // The game's numbers and loadout, as a course's (PawnRushCourseSkills).
            var skills = new PawnRushSkillParams { testCooldown = 0f };
            PawnRushFunNumbers.Follow(skills, true);
            skills.loadout.CopyFrom(PawnRushFunHud.GameLoadout());
            skills.loadout.hostOnly = true;
            skills.feel = skills.basicEdgeSafe = true;
            var physics = new PawnRushPhysicsParams();
            var fx = kit.AddComponent<PawnRushSkillFx>();
            fx.ParamsOverride = skills;
            fx.ViewerOverride = () => me != null ? me.pawn : null;
            fx.OnlineOverride = true;   // no hit stop: the lobby's time goes on
            fx.NoGui = fx.NoWords = true;
            fx.RealSet = true;   // R1227: as a match's (PawnRushCourseSkills)
            fx.NoAim = true;     // but no aim marks: nobody aims here
            Sounds(false);
            var marks = kit.AddComponent<PawnRushPlanMarks>();
            marks.Viewer = fx.ViewerOverride;
            marks.NoGui = true;

            var self = Make(piece, team, ground, face, true);
            Dress(self, piece, skills, physics);
            int slot = key == "F" ? 0 : key == "E" ? 1 : key == "R" ? 2 : 3;
            int id = self.pawn.SlotSkill(slot);
            if (!FindShot(id, out var shot))
                shot = new PawnRushFxSheet.Shot { script = "k", enemies = new[] { new Vector2(0f, 2.5f) }, seconds = 3.5f, eye = new Vector3(5f, 3f, -2f), look = new Vector3(0f, 0.7f, 0f) };
            Restage(id, ref shot);
            Stand(self, ground, face);
            foreach (var e in shot.enemies)
            {
                Vector3 at = ground + right * e.x + face * e.y;
                var foe = Make(PieceKind.Pawn, 1 - team, at, (ground - at).normalized, false);
                Dress(foe, PieceKind.Pawn, skills, physics);
                Stand(foe, at, foe.face);
            }
            Look(right * shot.eye.x + Vector3.up * shot.eye.y + face * shot.eye.z, right * shot.look.x + Vector3.up * shot.look.y + face * shot.look.z);
            Keep(ground);
            if (id == PawnRushSkillIds.WallBuild) { Keep(ground + face * 9f); Keep(ground + face * 9f + right * 8f); ring = 15f; }
            yield return null;
            yield return new WaitForSeconds(Settle);
            Raise();
            yield return new WaitForSeconds(Lead);
            float began = Time.time;
            foreach (string word in shot.script.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string rest = word.Substring(1);
                switch (word[0])
                {
                    case 'w': yield return new WaitForSeconds(Number(rest)); continue;
                    case 'k': self.press = slot; break;
                    case 'c': self.click = rest != "-"; self.clickHeld = rest == "+"; break;
                    case 'g': self.grab = rest != "-"; break;
                    case 's': self.sprint = rest == "+"; break;
                    case 'j': self.jump = true; break;
                    case 'm': self.move = Way(rest, right, face, Vector3.zero); break;
                    case 'a': self.aim = Way(rest, right, face, face); break;
                    case 't': self.at = actors[1 + int.Parse(rest, CultureInfo.InvariantCulture)]; break;   // (the foes, in their order)
                }
                yield return new WaitForFixedUpdate();   // the step has taken the press
            }
            while (Time.time - began < shot.seconds) yield return null;
        }

        /// <summary>The sheet films the effects; here the piece is what is looked at, so the far ones are brought near, and seen from
        /// a side where it does not leave the picture.</summary>
        static void Restage(int id, ref PawnRushFxSheet.Shot shot)
        {
            var from = new Vector3(1f, 0.55f, -0.35f);
            if (id == PawnRushSkillIds.PinBeam)
            {
                shot.enemies = new[] { new Vector2(0.2f, 3f), new Vector2(-0.2f, 5.4f) };
            }
            else if (id == PawnRushSkillIds.HolyWater4)
            {
                shot.script = "a0,1,-0.22 w0.1 k";   // aimed at the floor a few metres ahead, not as far as it goes
                shot.enemies = new[] { new Vector2(0f, 4.6f), new Vector2(1f, 5.2f) };
                from = new Vector3(1f, 0.6f, -0.4f);
            }
            else if (id == PawnRushSkillIds.JumpStomp)
            {
                shot.script = "t0 w0.1 k w0.75 k";   // down onto the middle one, the two beside it within its reach
                shot.enemies = new[] { new Vector2(0f, 4.2f), new Vector2(1.7f, 4.9f), new Vector2(-1.7f, 4.9f) };
            }
            else if (id == PawnRushSkillIds.WallBuild) from = new Vector3(-0.45f, 1.05f, -0.9f);
            else if (id == PawnRushSkillIds.Insolent) from = new Vector3(0.75f, 0.6f, -0.85f);
            else if (id == PawnRushSkillIds.Procession) from = new Vector3(0.9f, 0.6f, -0.7f);
            else if (id == PawnRushSkillIds.BackKick4) from = new Vector3(1f, 0.45f, 0.25f);
            shot.eye = from;
            shot.look = Vector3.zero;
        }

        /// <summary>The sounds of the mode, made at its first skill.</summary>
        void Sounds(bool sword)
        {
            if (!sword)
            {
                var rush = kit.GetComponent<PawnRushSkillSfx>();
                if (rush == null) rush = kit.AddComponent<PawnRushSkillSfx>();
                foreach (var fx in kit.GetComponents<PawnRushSkillFx>()) if (fx.enabled) rush.Follow(fx);
                return;
            }
            var sounds = kit.GetComponent<SwordFightSkillSfx>();
            if (sounds == null) sounds = kit.AddComponent<SwordFightSkillSfx>();
            foreach (var fx in kit.GetComponents<SwordFightSkillFx>()) if (fx.enabled) sounds.Follow(fx);
        }

        static void Dress(Actor a, PieceKind piece, PawnRushSkillParams skills, PawnRushPhysicsParams physics)
        {
            a.pawn.PawnRushSkills = skills;
            a.pawn.PawnRushPhysics = physics;
            a.pawn.SetPiece(piece);
            a.pawn.ResetSkill();
        }

        static float Number(string text) => float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : 0f;

        // "x,y[,up]" in the piece's frame, "-" for none.
        static Vector3 Way(string text, Vector3 right, Vector3 face, Vector3 none)
        {
            var parts = text.Split(',');
            if (parts.Length < 2) return none;
            Vector3 v = right * Number(parts[0]) + face * Number(parts[1]) + Vector3.up * (parts.Length > 2 ? Number(parts[2]) : 0f);
            return v.sqrMagnitude > 1e-4f ? v.normalized : none;
        }

        // ---------------------------------------------------------------- Sword Fight

        static Vector3 At(float x, float z) => Centre + new Vector3(x, 0f, z);

        IEnumerator Sword(PieceKind piece, int team, string key)
        {
            Vector3 east = Vector3.right, west = Vector3.left;
            rules = new SwordMatchSettings();
            SwordRework.Apply(rules, SwordVariant.Trio);
            SwordReworkNow.Settings = rules;
            SwordReworkNow.ClockOf = () => 1000d;
            SwordReworkNow.LiveOf = () => true;
            SwordFightSkills.GuardTakesSwordOnly = true;   // as a match (SwordFightMatch.Awake)
            var numbers = new SwordFightSkillParams { testCooldown = 0f };
            var edge = new SwordFightEdgeParams();
            Physics.SyncTransforms();
            var floor = house.AddComponent<SwordFightEdgeFloor>();
            floor.Centre = Centre;
            var fx = kit.AddComponent<SwordFightSkillFx>();
            fx.ParamsOverride = numbers;
            fx.EdgeOverride = edge;
            fx.ViewerOverride = () => me != null ? me.pawn : null;
            fx.hitStop = fx.slowMotion = false;   // the lobby's time goes on
            fx.ReadyMarks = false;   // (MarkReady)
            swordFx = fx;
            edgeToCome = key == "E";
            Sounds(true);

            bool ult = key == "Q";
            Vector3 mine, facing = east;
            Vector3[] foes;
            if (ult)
            {
                mine = At(-3f, 0f);
                foes = new[] { At(1.2f, 0.8f), At(3.6f, -2f), At(3.4f, 3.2f) };
                Look(new Vector3(-0.25f, 0.85f, -1f), Vector3.zero);
                nearest = 10.5f;   // its end lifts the floor's squares: from nearer one of them hides everything
            }
            else if (key == "E") EdgeScene(piece, out mine, out facing, out foes);
            else if (key == "T") ThirdScene(piece, out mine, out foes);
            else SkillScene(piece, out mine, out foes);

            var self = Make(piece, team, mine, facing, true);
            Arm(self, piece, 1, numbers, edge);
            CourtAppearance.Dress(self.pawn, CourtCloset.Look);
            var foeKind = piece == PieceKind.Knight ? PieceKind.Bishop : PieceKind.Knight;
            for (int i = 0; i < foes.Length; i++)
            {
                Vector3 to = mine - foes[i];
                var foe = Make(foeKind, 1 - team, foes[i], Mathf.Abs(to.x) > 0.8f ? (to.x > 0f ? east : west) : to.normalized, false);
                Arm(foe, foeKind, i + 2, numbers, edge);
            }
            if (ult) RushKit();
            yield return null;
            yield return new WaitForSeconds(Settle);
            Raise();
            yield return new WaitForSeconds(Lead);
            var script = ult ? Ultimate(self, piece) : key == "E" ? Edge(self, piece, edge) : key == "T" ? Third(self, piece) : Skill(self, piece);
            while (script.MoveNext()) yield return script.Current;
        }

        void Arm(Actor a, PieceKind piece, int number, SwordFightSkillParams numbers, SwordFightEdgeParams edge)
        {
            a.sword = a.pawn.gameObject.AddComponent<SwordFightPawn>();
            a.sword.Initialize((ulong)number, number - 1, a != me);
            a.sword.Respawn(a.spot, a.face, true);
            a.sword.EndProtection();
            var skills = a.pawn.gameObject.AddComponent<SwordFightSkills>();
            skills.Init(a.sword, numbers, edge);
            a.pawn.SetPiece(piece);
            Stand(a, a.spot, a.face);
        }

        // The spots and views of the test bed's film (SwordFightSkillBed.Stage / StageEdge, SwordFightSkillFilm).
        void SkillScene(PieceKind piece, out Vector3 mine, out Vector3[] foes)
        {
            switch (piece)
            {
                case PieceKind.Queen:
                    mine = At(0f, 0f);
                    foes = new[] { At(4.2f, 0.4f), At(-1.4f, 4.4f), At(3.4f, -3.4f) };
                    Look(Centre + new Vector3(-1.6f, 5.6f, -7f), Centre + new Vector3(0.6f, 0.2f, 0.2f));
                    break;
                case PieceKind.Rook:
                    mine = At(-3.4f, -2f);
                    foes = new[] { At(0.2f, -2.05f), At(5.8f, -1.9f), At(1.5f, 1.6f) };
                    Look(Centre + new Vector3(-6f, 4.4f, -7.5f), Centre + new Vector3(0.9f, 0.2f, -1.9f));
                    break;
                case PieceKind.Bishop:
                    mine = At(-3.4f, -0.6f);
                    foes = new[] { At(1.6f, -0.2f) };
                    Look(Centre + new Vector3(-1f, 3f, -5.6f), Centre + new Vector3(-0.6f, 0.3f, -0.3f));
                    break;
                case PieceKind.Knight:
                    mine = At(0.4f, 0f);
                    foes = new[] { At(5.75f, 2.5f), At(5.75f, -2.5f), At(4.7f, -0.3f) };
                    Look(Centre + new Vector3(-2.6f, 4.6f, -8.4f), Centre + new Vector3(3.2f, 1.3f, 0f));
                    break;
                default:
                    mine = At(-0.5f, -1.5f);
                    foes = new[] { At(0.62f, -1.38f), At(-1.2f, 0.6f) };   // the first within a sword's reach: it cuts at him
                    Look(Centre + new Vector3(-2.6f, 2.7f, -5.3f), Centre + new Vector3(-0.1f, 0.4f, -1.1f));
                    break;
            }
        }

        void EdgeScene(PieceKind piece, out Vector3 mine, out Vector3 facing, out Vector3[] foes)
        {
            facing = Vector3.left;
            switch (piece)
            {
                case PieceKind.Queen:
                    mine = At(-3f, -0.4f);
                    facing = Vector3.right;
                    foes = new[] { At(1.4f, 0f) };
                    Look(Centre + new Vector3(-1.4f, 4.6f, -6.6f), Centre + new Vector3(0.8f, 0.3f, 0f));
                    break;
                case PieceKind.Rook:
                    mine = At(5.9f, -0.4f);
                    facing = Vector3.right;
                    foes = new[] { At(6.3f, 0.6f), At(5.5f, -1.5f) };
                    Look(Centre + new Vector3(10.8f, 2.6f, -4.2f), Centre + new Vector3(5.6f, -0.4f, -0.3f));
                    break;
                case PieceKind.Bishop:
                    mine = At(2.6f, -0.85f);
                    foes = new[] { At(1.4f, -1.05f), At(0.5f, 1.25f) };
                    Look(Centre + new Vector3(6f, 4.5f, -5.25f), Centre + new Vector3(1.3f, 0f, 0.65f));
                    break;
                case PieceKind.Knight:
                    mine = At(6f, 0f);
                    foes = new[] { At(4.1f, 0.1f) };
                    Look(Centre + new Vector3(5f, 1.9f, -5.2f), Centre + new Vector3(5f, 0.6f, 0f));
                    break;
                default:
                    mine = At(5.7f, 0f);
                    foes = new[] { At(4.9f, 0.05f) };
                    Look(Centre + new Vector3(10.6f, 2.3f, -4.6f), Centre + new Vector3(6.3f, 0.5f, 0.1f));
                    break;
            }
        }

        // The third skills (R1229).
        void ThirdScene(PieceKind piece, out Vector3 mine, out Vector3[] foes)
        {
            switch (piece)
            {
                case PieceKind.Queen:
                    mine = At(-2.8f, -0.4f);
                    foes = new[] { At(2.4f, -0.35f), At(0.2f, 2.2f) };
                    Look(Centre + new Vector3(-2.2f, 4.2f, -7f), Centre + new Vector3(-0.2f, 0.3f, -0.2f));
                    break;
                case PieceKind.Rook:
                    mine = At(-2.6f, -0.4f);
                    foes = new[] { At(1.7f, 0.1f), At(0.9f, -2.8f), At(0.4f, 2.6f) };
                    Look(Centre + new Vector3(-4.6f, 5.2f, -7f), Centre + new Vector3(0f, 0.4f, -0.2f));
                    break;
                case PieceKind.Bishop:
                    mine = At(-3f, -1.4f);
                    foes = new[] { At(1.6f, 0.4f), At(3.4f, -2f) };
                    Look(Centre + new Vector3(-1.6f, 4.8f, -7.2f), Centre + new Vector3(0.4f, 0.2f, -0.4f));
                    break;
                case PieceKind.Knight:
                    mine = At(-3.4f, 0.4f);
                    foes = new[] { At(-2.1f, 0.5f), At(0.4f, -0.95f), At(2.9f, 0.5f) };
                    Look(Centre + new Vector3(-1.6f, 6f, -6.6f), Centre + new Vector3(0.4f, 0.2f, -0.2f));
                    break;
                default:
                    mine = At(-0.4f, -0.4f);
                    foes = new[] { At(1.5f, -0.2f), At(-1.6f, 1.2f), At(0.2f, -2.4f) };
                    Look(Centre + new Vector3(-3f, 4.4f, -6f), Centre + new Vector3(0f, 0.3f, -0.3f));
                    break;
            }
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        // It walks up to another till they are this near, or for this long (s).
        static IEnumerator Walk(Actor a, Actor to, float near, float most)
        {
            for (float t = 0f; t < most && a.pawn != null && to.pawn != null; t += Time.deltaTime)
            {
                Vector3 off = Flat(to.Hips - a.Hips);
                if (off.magnitude < near) break;
                a.move = a.aim = off.normalized;
                yield return null;
            }
            a.move = Vector3.zero;
        }

        static void Cut(Actor a, Vector3 at)
        {
            a.cutAim = Flat(at - a.Hips).normalized;
            a.cutAge = 0f;
        }

        IEnumerator Skill(Actor self, PieceKind piece)
        {
            var skills = self.sword.Skills;
            if (piece == PieceKind.King)
            {
                // His guard takes a sword's blow: one of them cuts at him.
                skills.PressKey();
                yield return new WaitForSeconds(0.3f);
                Cut(actors[1], self.Hips);
                skills.HoldGuard(SwordFightPawn.SwingDuration + 0.1f);
                yield return new WaitForSeconds(2.6f);
                yield break;
            }
            if (piece == PieceKind.Queen)
            {
                // Her swords strike who comes near, one after the other; the rest fly out at the end.
                skills.OverrideAim(Vector3.right);
                skills.PressKey();
                yield return new WaitForSeconds(0.35f);
                float began = Time.time;
                for (int i = 1; i < actors.Count && i <= 2; i++) yield return Walk(actors[i], self, 1.7f, 0.9f);
                yield return new WaitForSeconds(Mathf.Max(0f, SwordFightSkills.Third.crownHold + SwordFightSkills.Third.crownStar - 0.35f - (Time.time - began)) + 1.7f);
                yield break;
            }
            Vector3 point = piece == PieceKind.Knight ? At(4.5f, 0f) : actors[1].Hips;
            skills.OverrideAim(Vector3.right, point);
            skills.PressKey();
            yield return new WaitForSeconds(0.7f);
            skills.Confirm();
            yield return new WaitForSeconds(piece == PieceKind.Rook ? 2.8f : 2.6f);
        }

        IEnumerator Edge(Actor self, PieceKind piece, SwordFightEdgeParams edge)
        {
            var skills = self.sword.Skills;
            switch (piece)
            {
                case PieceKind.Queen:
                    // Shut in the dark it cuts where she is not; she ends it with her cut.
                    skills.OverrideAim(Vector3.right);
                    yield return new WaitForSeconds(0.25f);
                    skills.PressEdge();
                    yield return new WaitForSeconds(SwordFightSkills.Third.darkWarn + 0.35f);
                    Cut(actors[1], actors[1].Hips + Flat(actors[1].Hips - self.Hips));
                    yield return new WaitForSeconds(0.9f);
                    skills.PressEdge();
                    yield return new WaitForSeconds(2.2f);
                    break;
                case PieceKind.Rook:
                    skills.OverrideAim(Vector3.right);
                    yield return new WaitForSeconds(0.25f);
                    skills.PressEdge();
                    yield return new WaitForSeconds(edge.rookSlam + 0.02f);
                    self.aim = self.move = Vector3.left;   // off the piece that breaks away
                    yield return new WaitForSeconds(0.9f);
                    self.move = Vector3.zero;
                    yield return new WaitForSeconds(edge.rookCrack + 0.9f);
                    break;
                case PieceKind.Bishop:
                    skills.OverrideAim(new Vector3(-1f, 0f, 1f).normalized);
                    yield return new WaitForSeconds(0.25f);
                    skills.PressEdge();
                    yield return new WaitForSeconds(0.6f);
                    skills.PressEdge();
                    yield return new WaitForSeconds(2.4f);
                    break;
                case PieceKind.Knight:
                    skills.OverrideAim(Vector3.left);
                    yield return new WaitForSeconds(0.3f);
                    skills.PressEdge();
                    yield return new WaitForSeconds(2.4f);
                    break;
                default:
                    // Pushed off, he comes back.
                    Cut(actors[1], self.Hips);
                    yield return new WaitForSeconds(SwordFightPawn.Windup + 0.04f);
                    self.pawn.TakeHit((Vector3.right * 3.4f + Vector3.up * 1.3f) * self.pawn.Weight, 0.65f, 0f, true);
                    self.sword.StopCombat();
                    float waited = 0f;
                    while (skills.FallTime < 0.12f && waited < 2.5f) { waited += Time.deltaTime; yield return null; }
                    skills.PressEdge();
                    yield return new WaitForSeconds(2.6f);
                    break;
            }
        }

        // The third skills (R1229), as a player would use them.
        IEnumerator Third(Actor self, PieceKind piece)
        {
            var skills = self.sword.Skills;
            var t = SwordFightSkills.Third;
            skills.OverrideAim(Vector3.right);
            yield return new WaitForSeconds(0.2f);
            skills.PressThird();
            switch (piece)
            {
                case PieceKind.Queen:
                    // Pulled in and turned, it is before her: a step in, and the cut after a skill (연계 베기) sends it away.
                    yield return new WaitForSeconds(t.queenWindup + t.queenChainTime + t.queenBind + t.queenPull + t.queenCaughtRecovery + 0.12f);
                    yield return Walk(self, actors[1], 1.1f, 0.5f);
                    Cut(self, actors[1].Hips);
                    yield return new WaitForSeconds(2.2f);
                    break;
                case PieceKind.Rook:
                    self.move = self.aim = Vector3.right;   // he walks while the sword is built
                    yield return new WaitForSeconds(t.rookWindup * 0.6f);
                    self.move = Vector3.zero;
                    yield return new WaitForSeconds(t.rookWindup * 0.4f + t.rookSweep + t.rookRecovery + 1.3f);
                    break;
                case PieceKind.Bishop:
                    // Under the board he goes round to his man, and comes up under it.
                    yield return new WaitForSeconds(t.bishopDive + 0.05f);
                    self.move = new Vector3(0.6f, 0f, -0.8f);
                    yield return new WaitForSeconds(0.35f);
                    yield return Walk(self, actors[1], 0.3f, 2.4f);
                    skills.PressThird();
                    yield return new WaitForSeconds(t.bishopLock + t.bishopAir + t.bishopRecovery + 0.9f);
                    break;
                case PieceKind.Knight:
                    yield return new WaitForSeconds(t.knightWindup + t.knightHops * t.knightHopTime + t.knightLinger + t.knightRecovery + 1.8f);
                    break;
                default:
                    yield return new WaitForSeconds(t.kingWindup + t.KingTurnedAt + t.kingRecovery + 1.2f);
                    break;
            }
        }

        // ---------------------------------------------------------------- Sword Fight's ultimates: Pawn Rush's, on this board

        // As a match's (SwordFightMatch.Rush.cs) and the test bed's StepRush.
        void RushKit()
        {
            const float cell = 2f * SwordHalf / SwordBoard.Size;
            var area = new Rect(Centre.x - SwordHalf, Centre.z - SwordHalf, 2f * SwordHalf, 2f * SwordHalf);
            var numbers = SwordFightMatch.RushParams(cell);
            numbers.qdZone = area;
            numbers.qdZoneY = Centre.y;
            foreach (var a in actors) a.pawn.PawnRushSkills = numbers;
            RagdollPawn.TeamComeback = comeback = _ => 1f;
            RagdollPawn.SkillUntouchable = untouchable = SwordFightSkills.SeizedPawn;
            RagdollPawn.ResetTeamGauges();
            var fx = kit.AddComponent<PawnRushSkillFx>();
            fx.ParamsOverride = numbers;
            fx.ViewerOverride = () => me != null ? me.pawn : null;
            fx.OnlineOverride = true;
            fx.SwordLook = fx.SwordHud = true;
            fx.NoGui = fx.NoWords = true;
            fx.SwordSkyCentre = Centre;
            Sounds(false);
            PawnRushSkillFx.GridShift = new Vector2(area.xMin + cell * 0.5f, area.yMin + cell * 0.5f);
        }

        IEnumerator Ultimate(Actor self, PieceKind piece)
        {
            var skills = self.sword.Skills;
            again = true;   // who falls comes back, so there is someone for the next blow
            skills.AddUlt(SwordFightSkills.UltFull);
            yield return new WaitForFixedUpdate();
            skills.PressUlt();
            // Its clicks: the knight's leaps, the queen's cuts, the king's waves.
            float next = piece == PieceKind.Knight ? 1.1f : piece == PieceKind.Queen ? 1.9f : 1.4f;
            float every = piece == PieceKind.Knight ? 1.6f : piece == PieceKind.Queen ? 1.5f : 2.2f;
            bool clicks = piece == PieceKind.Knight || piece == PieceKind.Queen || piece == PieceKind.King;
            bool moves = piece == PieceKind.Rook || piece == PieceKind.King, jumped = false;
            float t = 0f, idle = 0f;
            while (t < 16f && idle < 0.7f)
            {
                yield return null;
                if (self.pawn == null) yield break;
                t += Time.deltaTime;
                idle = skills.UltActive || self.pawn.SkillRunning ? 0f : idle + Time.deltaTime;
                var foe = Nearest(self);
                Vector3 target = foe != null ? foe.Hips : Centre, flat = Flat(target - self.Hips);
                // What a player's camera behind the head looks at (RagdollPawn.DriveEye).
                Vector3 from = RagdollPawn.DriveEye(self.pawn, self.aim.sqrMagnitude > 0.01f ? self.aim : Vector3.right);
                self.aim = (target - from).normalized;
                if (moves)
                {
                    Vector3 off = Flat(self.Hips - Centre);
                    bool rim = Mathf.Max(Mathf.Abs(off.x), Mathf.Abs(off.z)) > 4.4f;
                    self.move = rim ? -off.normalized : flat.sqrMagnitude > 0.04f ? flat.normalized : self.move;
                }
                if (piece == PieceKind.Rook && !jumped && t > 3.2f) jumped = self.jump = true;
                if (clicks && t >= next) { next += every; self.click = true; }
            }
            self.move = Vector3.zero;
            again = false;
            yield return new WaitForSeconds(0.6f);
        }

        Actor Nearest(Actor of)
        {
            Actor best = null;
            float near = float.MaxValue;
            foreach (var a in actors)
            {
                if (a == of || a.pawn == null || a.pawn.State != PawnState.Active || a.Hips.y < Centre.y) continue;
                float d = Flat(a.Hips - of.Hips).sqrMagnitude;
                if (d < 0.25f || d >= near) continue;
                near = d;
                best = a;
            }
            return best;
        }
    }

#if CF_URP
    /// <summary>The effects' global volumes (bloom, an ultimate's grading) are for this stage's camera, not for the lobby's: each one made
    /// while the stage stands is moved to the stage's layer in the frame it comes, before anything is drawn.</summary>
    [DefaultExecutionOrder(400)]   // after the effects (210, 250)
    sealed class CodexShowVolumes : MonoBehaviour
    {
        readonly HashSet<Volume> before = new HashSet<Volume>();

        static Volume[] All() => FindObjectsByType<Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None);

        void Awake()
        {
            foreach (var v in All()) before.Add(v);
        }

        void LateUpdate()
        {
            foreach (var v in All())
            {
                if (before.Contains(v) || v.gameObject.layer == CodexSkillShow.LookLayer) continue;
                bool on = v.enabled;
                v.enabled = false;   // out of the volumes' list under its old layer
                v.gameObject.layer = CodexSkillShow.LookLayer;
                v.enabled = on;
            }
        }
    }

    /// <summary>The lobby's suns light everything however far off: they are out while this stage's camera draws, and only then - the lobby's
    /// party is not lit by them either.</summary>
    sealed class CodexShowLight : MonoBehaviour
    {
        Camera view;
        readonly List<Light> suns = new List<Light>(), off = new List<Light>();

        public void Begin(Camera of)
        {
            view = of;
            foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (light.type == LightType.Directional) suns.Add(light);
            RenderPipelineManager.beginCameraRendering += Before;
            RenderPipelineManager.endCameraRendering += After;
        }

        void Before(ScriptableRenderContext context, Camera cam)
        {
            if (cam != view) return;
            off.Clear();
            foreach (var sun in suns) if (sun != null && sun.enabled) { sun.enabled = false; off.Add(sun); }
        }

        void After(ScriptableRenderContext context, Camera cam)
        {
            if (cam == view) PutBack();
        }

        void PutBack()
        {
            foreach (var sun in off) if (sun != null) sun.enabled = true;
            off.Clear();
        }

        void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= Before;
            RenderPipelineManager.endCameraRendering -= After;
            PutBack();
        }
    }
#endif
}
