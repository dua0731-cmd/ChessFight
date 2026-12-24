using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ChessFight.Game;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab
{
    // R1052 (the 12-09 build test, Docs/Network/BUILD_TEST_2026-12-09.md §5-3: every PC in every Pawn Rush round froze
    // 0.13-0.32 s together, 1-10 s after the start bar dropped; the user: "폰 러쉬 마차뜰 시작 할 때 프레임 드랍"): Pawn Rush's
    // counterpart of SwordFightPrewarm, for the piece skills' effects (PawnRushSkillFx). A Direct3D 12 player makes a
    // shader's pipeline the first time it draws it, and the skills make some of their parts the first time they want them -
    // the first skill of a round, on every screen at once. Behind a Pawn Rush round's loading screen (PawnRushCourseSkills
    // adds it: the round's skill system, the loading screen up), a step or two a frame:
    //   1. the skills' parts made and drawn in front of the camera for two frames (PawnRushSkillFx.PrewarmCourse: what Awake
    //      made and what a skill makes the first time), with a particle of each of the layer's emitters (stand-ins of their
    //      material and render mode) and the knock-down names in the layer's font (their letters put in it);
    //   2. only when UltimatesWanted says so: the ultimates' parts (PrewarmRushUlts) drawn, then a spot light with the key
    //      spot's cookie from the camera for three frames, the parts drawn again under it.
    // The match loader waits for it (LoadWarmup), as for RoundPrewarm's tour of the course, whose camera it draws in front of
    // wherever the tour has it. No skill moment (RagdollPawn.SkillFx) is raised, no sound, hit stop or shake, the camera is
    // not moved, and the stand-ins, the particles, the words and the light are destroyed. Each step is in try/catch: a
    // failure is logged and the warm-up goes on. Not added offline (the section and map tests have no loading screen), in
    // the tutorial or the practice yard (their skills are the match kit, not the round's skill system) or the skill bed.
    [DisallowMultipleComponent]
    public sealed class PawnRushPrewarm : MonoBehaviour
    {
        /// <summary>
        /// Whether this round may see ultimates, asked when step 2 comes (null: no). The game's loadout has none, and a room's
        /// own (which may) is played over it only once the round has started (the match link, ReplaySaved), so nothing
        /// behind the loading screen says so; one that knows its room (the match link) may set this. With it the ultimates'
        /// parts are made in every such round (a 1024 x 512 sky among them) and every lit shader in view gets its cookie
        /// variant: seconds on a first run, so not for rounds without ultimates.
        /// </summary>
        public static Func<bool> UltimatesWanted;

        const float GiveUpSeconds = 30f;     // the whole warm-up at most
        const float Ahead = 6f;              // metres in front of the camera the parts are drawn
        const int PartFrames = 2;            // frames the parts, the particles and the words stay
        const int CookieFrames = 3;          // frames the cookie light stays
        const int LoggedFailures = 5;

        readonly WarmupDraws draws = new WarmupDraws();
        readonly List<Object> made = new List<Object>();
        Coroutine work;
        GameObject holder;
        Light cookieLight;
        bool done, blind;
        int particles, words, partFramesShown, cookieFramesShown, failures;
        float slowest;
        string ults = "없음";

        void OnEnable()
        {
            if (done) return;
            if (!Application.isPlaying || !LoadingScreenView.Showing)
            {
                Destroy(this);
                return;
            }
            LoadWarmup.Hold(this, 0f);
            work = StartCoroutine(Warm());
        }

        void OnDisable()
        {
            if (work != null) StopCoroutine(work);
            work = null;
            Clear();
            LoadWarmup.Release(this);
        }

        IEnumerator Warm()
        {
            float began = Time.realtimeSinceStartup;
            // The course's own first frames (its loadout, the pawns given their skills).
            yield return null;
            yield return null;
            string stopped = Stopped(began);
            var fx = GetComponent<PawnRushSkillFx>();
            if (stopped == null && fx == null) stopped = "효과 없음";

            // R1149: and what they first made in the middle of the race (their sounds and pictures), a frame each.
            for (int step = 0; step < PawnRushSkillFx.PrewarmSoundSteps && stopped == null; step++)
            {
                try { fx.PrewarmSounds(step); }
                catch (Exception e) { Fail("스킬 소리", e); }
                yield return null;
                Note();
                stopped = Stopped(began);
            }

            // 1. The skills' parts, with the particles and the knock-down names, for two frames.
            if (stopped == null)
            {
                MakeParts(fx);
                LoadWarmup.Hold(this, .3f);
                for (int f = 0; f < PartFrames && stopped == null; f++)
                {
                    var cam = Eye(fx);
                    if (cam != null)
                    {
                        if (holder == null) Spawn(fx, cam);
                        if (holder != null) WarmupDraws.Follow(holder.transform, cam, Ahead);
                        draws.Draw(cam, Ahead, Fail);
                        partFramesShown++;
                    }
                    yield return null;
                    Note();
                    stopped = Stopped(began);
                }
                ClearHolder();
                LoadWarmup.Hold(this, .6f);
            }

            // 2. The ultimates' parts and the cookie light, if this round may see ultimates.
            if (stopped == null && Wanted())
            {
                Texture cookie = MakeUlts(fx);
                var cam = Eye(fx);
                if (cam != null)
                {
                    draws.Draw(cam, Ahead, Fail);
                    yield return null;
                    Note();
                    stopped = Stopped(began);
                    LoadWarmup.Hold(this, .75f);
                    cam = Eye(fx);
                    if (stopped == null && cam != null)
                    {
                        LightUp(cam, cookie);
                        for (int f = 0; f < CookieFrames && stopped == null && cookieLight != null; f++)
                        {
                            cam = Eye(fx);
                            if (cam == null) break;
                            cookieLight.transform.SetPositionAndRotation(cam.transform.position, cam.transform.rotation);
                            draws.Draw(cam, Ahead, Fail);
                            yield return null;
                            cookieFramesShown++;
                            Note();
                            stopped = Stopped(began);
                        }
                    }
                }
                LoadWarmup.Hold(this, .95f);
            }

            // R1149: the skill tree's letters, for the room's manager, who alone opens it.
            for (int step = 0; step < PawnRushSkillWindow.LetterSteps && stopped == null && OpensTree(); step++)
            {
                try { PawnRushSkillWindow.PrewarmLetters(step); }
                catch (Exception e) { Fail("스킬트리 글자", e); }
                yield return null;
                Note();
                stopped = Stopped(began);
            }

            Report(Time.realtimeSinceStartup - began, stopped);
            Clear();
            LoadWarmup.Release(this);
            work = null;
            done = true;
            Destroy(this);
        }

        // ---------------------------------------------------------------- the steps

        void MakeParts(PawnRushSkillFx fx)
        {
            try { fx.PrewarmCourse(draws.Add, made); }
            catch (Exception e) { Fail("스킬 재질", e); }
        }

        /// <summary>The particles and the knock-down names under one holder, which follows the camera.</summary>
        void Spawn(PawnRushSkillFx fx, Camera cam)
        {
            try
            {
                holder = new GameObject("Pawn Rush warm-up (particles, words)");
                WarmupDraws.Follow(holder.transform, cam, Ahead);
            }
            catch (Exception e)
            {
                Fail("임시 묶음", e);
                return;
            }
            try
            {
                var looks = new List<(Material mat, bool stretch)>();
                fx.PrewarmParticles((mat, stretch) => looks.Add((mat, stretch)));
                particles = WarmupDraws.Particles(holder.transform, looks);
            }
            catch (Exception e) { Fail("입자", e); }
            try { words = fx.PrewarmWords(holder.transform); }
            catch (Exception e) { Fail("상태 이름", e); }
        }

        static bool OpensTree()
        {
            var course = PawnRushCourseSkills.Current;
            return course != null && course.LoadoutManager != null && course.LoadoutManager();
        }

        bool Wanted()
        {
            try { return UltimatesWanted != null && UltimatesWanted(); }
            catch (Exception e)
            {
                Fail("궁극기 여부", e);
                return false;
            }
        }

        Texture MakeUlts(PawnRushSkillFx fx)
        {
            Texture cookie = null;
            try
            {
                cookie = fx.PrewarmRushUlts(draws.Add);
                ults = "있음";
            }
            catch (Exception e) { Fail("궁극기 재질", e); }
            if (cookie == null)
            {
                try
                {
                    var plain = WarmupDraws.PlainCookie();
                    made.Add(plain);
                    cookie = plain;
                }
                catch (Exception e) { Fail("쿠키", e); }
            }
            return cookie;
        }

        void LightUp(Camera cam, Texture cookie)
        {
            try { cookieLight = WarmupDraws.CookieLight(cam, cookie); }
            catch (Exception e) { Fail("쿠키 조명", e); }
        }

        // ---------------------------------------------------------------- the rest

        /// <summary>Why to stop now (null: go on): the loading screen gone, or the time up.</summary>
        static string Stopped(float began)
        {
            if (!LoadingScreenView.Showing) return "로딩 화면 닫힘";
            if (Time.realtimeSinceStartup - began > GiveUpSeconds) return "30초 넘김";
            return null;
        }

        /// <summary>The round's camera (the effects' view camera, else the main one) if it draws; null (and noted) if none
        /// does: that frame's drawing is left out.</summary>
        Camera Eye(PawnRushSkillFx fx)
        {
            Camera cam = null;
            try
            {
                cam = fx != null ? fx.ViewCamera : null;
                if (cam == null || !cam.isActiveAndEnabled) cam = Camera.main;
            }
            catch (Exception e) { Fail("카메라", e); }
            if (cam != null && cam.isActiveAndEnabled) return cam;
            blind = true;
            return null;
        }

        void Note() => slowest = Mathf.Max(slowest, Time.unscaledDeltaTime);

        void Fail(string what, Exception e)
        {
            failures++;
            if (failures <= LoggedFailures) Debug.LogWarning($"[ChessFight] 폰 러쉬 미리 데우기: {what} 실패 - {e.Message}");
        }

        void ClearHolder()
        {
            if (holder != null) Destroy(holder);
            holder = null;
        }

        /// <summary>The stand-ins, the particles, the words and the light destroyed (the parts' own materials stay the
        /// layer's, which gives them back as before).</summary>
        void Clear()
        {
            ClearHolder();
            if (cookieLight != null) Destroy(cookieLight.gameObject);
            cookieLight = null;
            WarmupDraws.DestroyAll(made);
            draws.Clear();
        }

        void Report(float seconds, string stopped)
        {
            var text = new StringBuilder();
            text.AppendFormat(CultureInfo.InvariantCulture,
                "[ChessFight] 폰 러쉬 미리 데우기: 재질 {0} · 그린 쌍 {1} · {2}프레임 · 입자 {3} · 상태 이름 {4}개 · 궁극기 {5} · 쿠키 조명 {6}프레임 · 가장 긴 프레임 {7:0.00}초 · {8:0.0}초",
                draws.Materials(), draws.Count, partFramesShown, particles, words, ults, cookieFramesShown, slowest, seconds);
            if (stopped != null) text.Append(" (멈춤: ").Append(stopped).Append(')');
            if (blind) text.Append(" (카메라 없음: 그리기 빠짐)");
            if (failures > 0) text.AppendFormat(CultureInfo.InvariantCulture, " · 실패 {0}", failures);
            Debug.Log(text.ToString());
        }
    }
}
