using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using ChessFight.Game;
using ChessFight.Network;
using ChessFight.VFX;
using UnityEngine;
using Object = UnityEngine.Object;

namespace ChessFight.RagdollLab
{
    // R1052 (the 12-09 Steam test, 8 PCs, 4 v 4: every PC froze the first time a thing was used in the match - a skill's
    // cast 0.11-0.16 s, the rook's slam and hit 0.10-0.14 s, the king's stab, vault and charged hit 0.57-0.82 s on four of
    // them, the first ultimates 0.12-0.31 s): Sword Fight warmed nothing up. A Direct3D 12 player makes a shader's pipeline
    // the first time it is drawn in a state, and the skills, the charge and the ultimates load their effect sets and make
    // their materials, meshes and textures the first time they are wanted - all of it in the middle of a fight. Behind the
    // match's loading screen this does each of them once, a step or two a frame, as RoundPrewarm does for Pawn Rush's
    // courses:
    //   1. every piece's effect set (Resources/VfxSets) loaded;
    //   2. every effect in them played for three frames in front of the camera, each frame at another of its capture
    //      moments (VfxCue.Seek), then destroyed;
    //   3. the skills', the charge's and the ultimates' parts made (through their internal Prewarm accessors, into their
    //      own fields) and drawn in front of the camera for two frames, with a particle of each of the ultimates' emitters
    //      (stand-ins of their material and render mode, WarmupDraws.Particles);
    //   4. the HUD stamps' letters put in their fonts at the sizes they are drawn at (in OnGUI: the lines' font is the
    //      skin's);
    //   5. a spot light with a cookie from the camera over the arena for three frames (an ultimate's stage lights switch
    //      every lit shader to its cookie variant), the parts drawn again under it, then removed;
    //   6. the skills' and the ultimates' sounds (Resources/SwordFightSkillSfx, SwordFightUltSfx: Vorbis, decompressed on
    //      load, their data neither preloaded nor loaded in the background, so the first play of each decoded it on the
    //      spot) given their data now, a few clips a frame, none played. This component then stays, switched off, holding
    //      the clips until the match's scene goes, so nothing unloads them before they are played.
    // The match loader waits for it (LoadWarmup). Nothing of it stays or shows once the loading screen is gone: no effect
    // moment (SwordFightSkills.Fx, RagdollPawn.SkillFx) is raised, no sound is played, no hit stop, shake, dimming or music
    // duck, the camera is not moved, and the effects, the particles, the light and every stand-in are destroyed. Each step
    // is in try/catch: a failure is logged and the warm-up goes on. Never added offline (no loading screen), in the skill
    // bed (BedAwake) or in automated runs (-swordFightTest: no SwordFightMatch).
    [DisallowMultipleComponent]
    public sealed class SwordFightPrewarm : MonoBehaviour
    {
        const float GiveUpSeconds = 30f;     // the whole warm-up at most
        const float Ahead = 6f;              // metres in front of the camera the effects and the parts are drawn
        const int EffectFrames = 3;          // frames the effects stay, each at another of their moments
        const int PartFrames = 2;            // frames the parts and the particles stay
        const int CookieFrames = 3;          // frames the cookie light stays
        const float UltWaitSeconds = 1f;     // how long the ultimates' layer is waited for (SwordFightMatch.StepRush adds it)
        const float SoundBudget = 0.012f;    // seconds of decoding a frame at most (one clip at least)
        const int LoggedFailures = 5;

        static readonly string[] Sets = { "King", "Queen", "Rook", "Bishop", "Knight" };
        // The skills' sounds (SwordFightSkillSfx loads its folder whole) and the ultimates' (PawnRushSkillFx's SwordCueFolder,
        // loaded clip by clip as each show first wants one).
        static readonly string[] SoundFolders = { SwordFightSkillSfx.Folder, "SwordFightUltSfx" };
        static readonly PieceKind[] Pieces = { PieceKind.King, PieceKind.Queen, PieceKind.Rook, PieceKind.Bishop, PieceKind.Knight, PieceKind.Pawn };

        // The HUD's big stamps (SwordFightMatch.Hud.cs, ReworkHud.cs, Box.cs) as their keys go to Loc: the titles in Black
        // Han Sans (78 px on the 720 canvas), the lines (15) and chips (11) in the skin's label font, bold (BandStamp).
        static readonly string[] StampTitles =
        {
            "장외!", "빼앗음!", "반격!", "귀환!", "역전!", "탈출!", "성벽 붕괴!", "각성!", "막판 {0}초",
            "상자가 열렸어요!", "궁극기 상자 등장!", "{0} 궁극기 획득!", "궁극기", "무승부", "백팀 승리", "흑팀 승리",
        };
        static readonly string[] StampLines =
        {
            "칼을 받아냄", "칼을 박고 매달림", "나이트가 머리를 넘는다", "비숍이 대각선으로 빠져나간다", "바닥째 무너진다",
            "{0} 스스로 떨어짐", "{0} ← {1}의 {2}", "스스로", "백팀 +1", "흑팀 +1", "백팀 +2", "흑팀 +2", "떨어뜨리면 2점!",
            "스킬이 빨리 돌아와요", "{0}의 궁극기", "백팀", "흑팀", "빛나는 아이템을 먼저 밟으면 궁극기", "칼로 {0}번 쳐서 부수세요",
            "Q: {0}",
        };
        const string Always = "0123456789+-!?:.,·→←—ABCDEFGHIJKLMNOPQRSTUVWXYZ";

        readonly WarmupDraws draws = new WarmupDraws();
        readonly List<Object> made = new List<Object>();
        /// <summary>Step 6's clips, held while this match's scene lasts (not cleared with the stand-ins).</summary>
        readonly List<AudioClip> clips = new List<AudioClip>();
        Coroutine work;
        GameObject effectsHolder, particlesHolder;
        Light cookieLight;
        bool done, glyphsWanted, blind, particlesTried;
        int effects, glyphs, particles, cookieFramesShown, sounds, failures;
        float slowest, soundSeconds;
        string charge = "없음", ults = "없음";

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
            // The match's own first frames: the ultimates' layer is added in its Update (SwordFightMatch.StepRush).
            yield return null;
            yield return null;
            string stopped = Stopped(began);

            // 1. Every piece's effect set.
            var sets = new List<VfxSet>();
            if (stopped == null)
            {
                LoadSets(sets);
                LoadWarmup.Hold(this, .1f);
                yield return null;
                Note();
                stopped = Stopped(began);
            }

            // 2. Every effect in them, a few frames in front of the camera (none drawn without one).
            var cam = Eye();
            if (stopped == null && cam != null)
            {
                var cues = SpawnEffects(sets, cam);
                for (int f = 0; f < EffectFrames && stopped == null; f++)
                {
                    SeekEffects(cues, f);
                    yield return null;
                    Note();
                    stopped = Stopped(began);
                }
                ClearEffects();
                LoadWarmup.Hold(this, .3f);
            }

            // 3. The skills', the charge's and the ultimates' parts, made, then drawn for two frames with a particle of each
            //    of the ultimates' emitters.
            Texture cookie = null;
            if (stopped == null)
            {
                var rush = GetComponent<PawnRushSkillFx>();
                float until = Time.realtimeSinceStartup + UltWaitSeconds;
                while (rush == null && SwordReworkNow.Has(SwordFeature.RushUlt) && Time.realtimeSinceStartup < until && LoadingScreenView.Showing)
                {
                    yield return null;
                    rush = GetComponent<PawnRushSkillFx>();
                }
                cookie = MakeParts(rush);
                for (int f = 0; f < PartFrames && stopped == null; f++)
                {
                    cam = Eye();
                    if (cam != null)
                    {
                        if (!particlesTried) SpawnParticles(rush, cam);
                        if (particlesHolder != null) WarmupDraws.Follow(particlesHolder.transform, cam, Ahead);
                        draws.Draw(cam, Ahead, Fail);
                    }
                    yield return null;
                    Note();
                    stopped = Stopped(began);
                }
                ClearParticles();
                LoadWarmup.Hold(this, .45f);
            }

            // 4. The HUD stamps' letters (OnGUI, the next frame or two).
            if (stopped == null)
            {
                glyphsWanted = true;
                ChessFight.Game.MatchCount.Warm(Loc.T("시작!"));   // R1148: the 3, 2, 1's panel and letters
                for (int f = 0; f < 3 && glyphsWanted; f++)
                {
                    yield return null;
                    Note();
                }
                glyphsWanted = false;
                stopped = Stopped(began);
                LoadWarmup.Hold(this, .5f);
            }

            // 5. The cookie light over what the camera sees, the parts drawn again under it.
            cam = Eye();
            if (stopped == null && cam != null)
            {
                LightUp(cam, cookie);
                for (int f = 0; f < CookieFrames && stopped == null && cookieLight != null; f++)
                {
                    draws.Draw(cam, Ahead, Fail);
                    yield return null;
                    cookieFramesShown++;
                    Note();
                    stopped = Stopped(began);
                }
                LoadWarmup.Hold(this, .6f);
            }
            if (cookieLight != null) Destroy(cookieLight.gameObject);
            cookieLight = null;

            // 6. The sounds' data, a folder a frame, then a few clips a frame (each clip at least, SoundBudget at most).
            if (stopped == null)
            {
                var waiting = new List<AudioClip>();
                foreach (var folder in SoundFolders)
                {
                    LoadSounds(folder, waiting);
                    yield return null;
                    Note();
                    stopped = Stopped(began);
                    if (stopped != null) break;
                }
                int next = 0;
                while (stopped == null && next < waiting.Count)
                {
                    next = LoadSoundData(waiting, next);
                    LoadWarmup.Hold(this, .6f + .35f * next / waiting.Count);
                    yield return null;
                    Note();
                    stopped = Stopped(began);
                }
            }

            Report(Time.realtimeSinceStartup - began, stopped);
            Clear();
            LoadWarmup.Release(this);
            work = null;
            done = true;
            // Switched off, not destroyed: step 6's clips stay held (by `clips`) until the match's scene goes.
            enabled = false;
        }

        // ---------------------------------------------------------------- the steps

        void LoadSets(List<VfxSet> sets)
        {
            foreach (var name in Sets)
            {
                try
                {
                    var set = VfxSet.Load(name);
                    if (set != null) sets.Add(set);
                }
                catch (Exception e) { Fail("효과 묶음 " + name, e); }
            }
        }

        /// <summary>Every effect of the sets, once each, under one holder in front of the camera (standing up, along the
        /// camera's heading); their cues, to be seeked.</summary>
        List<VfxCue> SpawnEffects(List<VfxSet> sets, Camera cam)
        {
            var cues = new List<VfxCue>();
            try
            {
                var view = cam.transform;
                effectsHolder = new GameObject("Sword Fight warm-up (effects)");
                effectsHolder.transform.SetPositionAndRotation(view.position + view.forward * Ahead, Quaternion.Euler(0f, view.eulerAngles.y, 0f));
                var holder = effectsHolder.transform;
                var seen = new HashSet<GameObject>();
                foreach (var set in sets)
                    foreach (var entry in set.entries)
                    {
                        if (entry.prefab == null || !seen.Add(entry.prefab)) continue;
                        try
                        {
                            var go = Instantiate(entry.prefab, holder.position, holder.rotation, holder);
                            effects++;
                            var cue = go.GetComponent<VfxCue>();
                            if (cue != null) cues.Add(cue);
                        }
                        catch (Exception e) { Fail("효과 " + entry.key, e); }
                    }
            }
            catch (Exception e) { Fail("효과", e); }
            return cues;
        }

        /// <summary>Each effect held at another of its moments: the capture moments it was made to be seen at (VfxCue
        /// .captureTimes) from the first to the last over the frames, else spread over its length.</summary>
        void SeekEffects(List<VfxCue> cues, int frame)
        {
            foreach (var cue in cues)
            {
                if (cue == null) continue;
                try
                {
                    var times = cue.captureTimes;
                    float t = times != null && times.Length > 0
                        ? times[Mathf.Clamp(Mathf.RoundToInt(frame * (times.Length - 1) / (float)Mathf.Max(1, EffectFrames - 1)), 0, times.Length - 1)]
                        : cue.length * (frame + 1) / (EffectFrames + 1);
                    cue.Seek(t);
                }
                catch (Exception e) { Fail("효과 " + cue.name, e); }
            }
        }

        void ClearEffects()
        {
            if (effectsHolder != null) Destroy(effectsHolder);
            effectsHolder = null;
        }

        /// <summary>The parts to draw: the skills' (SwordFightSkillFx.PrewarmParts), the charge's kit once a fighter stands
        /// (SwordFightPawn.PrewarmChargeKit), the ultimates' (PawnRushSkillFx.PrewarmSwordUlts). The cookie for step 5: the
        /// ultimates' key light's own, else a plain one of this warm-up's (the variant is the same whatever the cookie).</summary>
        Texture MakeParts(PawnRushSkillFx rush)
        {
            Texture cookie = null;
            var fx = GetComponent<SwordFightSkillFx>();
            if (fx != null)
            {
                try { fx.PrewarmParts(draws.Add, made); }
                catch (Exception e) { Fail("스킬 재질", e); }
            }
            try
            {
                var kit = SwordFightPawn.PrewarmChargeKit();
                if (kit != null)
                {
                    foreach (var m in new[] { kit.matTile, kit.matInk, kit.matLine, kit.matBand, kit.matToon })
                        foreach (var mesh in new[] { kit.meshQuad, kit.meshPuff, kit.meshBall, kit.meshTorus })
                            draws.Add(m, mesh);
                    charge = "있음";
                }
                SwordFightPawn.PrewarmChargeLook(draws.Add);   // R1114: the charge's VFX shaders
            }
            catch (Exception e) { Fail("충전 키트", e); }
            // R1199: what the match itself makes later on: the ultimates' box and its item, the board's warned squares.
            var match = GetComponent<SwordFightMatch>();
            if (match != null)
            {
                try { match.PrewarmLater(draws.Add); }
                catch (Exception e) { Fail("상자 · 판 경고", e); }
            }
            if (rush != null)
            {
                try
                {
                    cookie = rush.PrewarmSwordUlts(draws.Add);
                    ults = "있음";
                }
                catch (Exception e) { Fail("궁극기 재질", e); }
            }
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

        /// <summary>A particle of each of the ultimates' emitters (PawnRushSkillFx.PrewarmParticles: stand-ins of their
        /// material and render mode) under a holder that follows the camera. Tried once.</summary>
        void SpawnParticles(PawnRushSkillFx rush, Camera cam)
        {
            particlesTried = true;
            if (rush == null) return;
            try
            {
                var looks = new List<(Material mat, bool stretch)>();
                rush.PrewarmParticles((mat, stretch) => looks.Add((mat, stretch)));
                if (looks.Count == 0) return;
                particlesHolder = new GameObject("Sword Fight warm-up (particles)");
                WarmupDraws.Follow(particlesHolder.transform, cam, Ahead);
                particles = WarmupDraws.Particles(particlesHolder.transform, looks);
            }
            catch (Exception e) { Fail("입자", e); }
        }

        void ClearParticles()
        {
            if (particlesHolder != null) Destroy(particlesHolder);
            particlesHolder = null;
        }

        /// <summary>The spot light with the cookie from the camera (WarmupDraws.CookieLight).</summary>
        void LightUp(Camera cam, Texture cookie)
        {
            try { cookieLight = WarmupDraws.CookieLight(cam, cookie); }
            catch (Exception e) { Fail("쿠키 조명", e); }
        }

        // ---------------------------------------------------------------- step 6: the sounds

        /// <summary>Every clip in one of the sound folders, loaded as their players load them (the same objects a later
        /// Resources.Load gives), held in <see cref="clips"/>; those whose data is not loaded yet and not streamed put in
        /// <paramref name="waiting"/>.</summary>
        void LoadSounds(string folder, List<AudioClip> waiting)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                foreach (var clip in Resources.LoadAll<AudioClip>(folder))
                {
                    if (clip == null || clips.Contains(clip)) continue;
                    clips.Add(clip);
                    if (clip.loadType != AudioClipLoadType.Streaming && clip.loadState == AudioDataLoadState.Unloaded) waiting.Add(clip);
                }
            }
            catch (Exception e) { Fail("소리 " + folder, e); }
            soundSeconds += (float)watch.Elapsed.TotalSeconds;
        }

        /// <summary>The data of <paramref name="waiting"/> from <paramref name="next"/> on, until SoundBudget of this frame is
        /// spent (one clip at least; decoded on the spot, as these clips do not load in the background). Nothing is played.
        /// Returns where the next frame goes on.</summary>
        int LoadSoundData(List<AudioClip> waiting, int next)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (next < waiting.Count)
            {
                var clip = waiting[next++];
                try
                {
                    if (clip != null && clip.loadState == AudioDataLoadState.Unloaded && clip.LoadAudioData()) sounds++;
                }
                catch (Exception e) { Fail("소리 " + (clip != null ? clip.name : "?"), e); }
                if (watch.Elapsed.TotalSeconds >= SoundBudget) break;
            }
            soundSeconds += (float)watch.Elapsed.TotalSeconds;
            return next;
        }

        // ---------------------------------------------------------------- step 4: the letters

        void OnGUI()
        {
            if (!glyphsWanted) return;
            glyphsWanted = false;
            try { glyphs = RequestGlyphs(); }
            catch (Exception e) { Fail("글자", e); }
        }

        /// <summary>The stamps' letters at the sizes BandStamp draws them on this screen (its HudScale): the titles in Black
        /// Han Sans, the lines and chips in the skin's label font, bold. Returns how many letters were asked for.</summary>
        int RequestGlyphs()
        {
            float s = Mathf.Clamp(Screen.height / 720f, 0.7f, 2.4f);
            var titles = new StringBuilder(Always);
            foreach (var key in StampTitles) titles.Append(Loc.T(key));
            foreach (var kind in Pieces)
            {
                string ult = SwordFightSkills.RushUltLabel(kind);
                if (!string.IsNullOrEmpty(ult)) titles.Append(Loc.T(ult));
            }
            var lines = new StringBuilder(Always);
            foreach (var key in StampLines) lines.Append(Loc.T(key));
            foreach (var kind in Pieces) lines.Append(Loc.T(ChessPieces.Name(kind)));
            string title = Distinct(titles), line = Distinct(lines);
            int asked = 0;
            var display = Resources.Load<Font>("Fonts/BlackHanSans-Regular");
            if (display != null)
            {
                display.RequestCharactersInTexture(title, Mathf.Max(1, Mathf.RoundToInt(78f * s)), FontStyle.Normal);
                asked += title.Length;
            }
            var body = GUI.skin.label.font != null ? GUI.skin.label.font : GUI.skin.font;
            if (body != null)
            {
                body.RequestCharactersInTexture(line, Mathf.Max(1, Mathf.RoundToInt(15f * s)), FontStyle.Bold);
                body.RequestCharactersInTexture(line, Mathf.Max(1, Mathf.RoundToInt(11f * s)), FontStyle.Bold);
                asked += line.Length;
            }
            return asked;
        }

        static string Distinct(StringBuilder from)
        {
            var seen = new HashSet<char>();
            var to = new StringBuilder();
            for (int i = 0; i < from.Length; i++)
                if (!char.IsWhiteSpace(from[i]) && seen.Add(from[i])) to.Append(from[i]);
            return to.ToString();
        }

        // ---------------------------------------------------------------- the rest

        /// <summary>Why to stop now (null: go on): the loading screen gone, or the time up.</summary>
        static string Stopped(float began)
        {
            if (!LoadingScreenView.Showing) return "로딩 화면 닫힘";
            if (Time.realtimeSinceStartup - began > GiveUpSeconds) return "30초 넘김";
            return null;
        }

        /// <summary>The match's camera (the skills' view camera, else the main one) if it draws; null (and noted) if none
        /// does: the drawing steps are left out then, the loading and making still done.</summary>
        Camera Eye()
        {
            Camera cam = null;
            try
            {
                var fx = GetComponent<SwordFightSkillFx>();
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
            if (failures <= LoggedFailures) Debug.LogWarning($"[ChessFight] 소드 파이트 미리 데우기: {what} 실패 - {e.Message}");
        }

        /// <summary>The stand-ins, the effects, the particles and the light destroyed (the parts' own materials stay their
        /// layers'; step 6's clips stay held).</summary>
        void Clear()
        {
            glyphsWanted = false;
            ClearEffects();
            ClearParticles();
            if (cookieLight != null) Destroy(cookieLight.gameObject);
            cookieLight = null;
            WarmupDraws.DestroyAll(made);
            draws.Clear();
        }

        void Report(float seconds, string stopped)
        {
            var text = new StringBuilder();
            text.AppendFormat(CultureInfo.InvariantCulture,
                "[ChessFight] 소드 파이트 미리 데우기: 효과 {0} · 재질 {1} · 그린 쌍 {2} · 입자 {3} · 충전 {4} · 궁극기 {5} · 글자 {6} · 쿠키 조명 {7}프레임 · 소리 {8}/{9}개 {10:0.0}초 · 가장 긴 프레임 {11:0.00}초 · {12:0.0}초",
                effects, draws.Materials(), draws.Count, particles, charge, ults, glyphs, cookieFramesShown, sounds, clips.Count, soundSeconds, slowest, seconds);
            if (stopped != null) text.Append(" (멈춤: ").Append(stopped).Append(')');
            if (blind) text.Append(" (카메라 없음: 그리기 빠짐)");
            if (failures > 0) text.AppendFormat(CultureInfo.InvariantCulture, " · 실패 {0}", failures);
            Debug.Log(text.ToString());
        }
    }
}
