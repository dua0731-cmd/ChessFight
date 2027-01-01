using System.Collections.Generic;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// 룩앤롤 on the screens (JY-skill-lab, 2026-11-22; the rules in RagdollPawn.RookRoll.cs; the "!!" restyle after the
    /// spec's per-ultimate file): the rook on the open file, sweeping the seventh rank.
    ///
    ///   the column   the rook's model as it was at the key, baked once and drawn on its side, 3 m across and 4.5 m long,
    ///                turning with its speed (its own skin hidden meanwhile), teal neon rims on its round ends and a white line
    ///                flickering on its leading edge when it is fast; dust and grit off the ground behind it, the ground
    ///                shaking under whoever it passes, a rumble growing with its speed
    ///   the topple   its file and rank lit faintly for 1.5 s (the rook's lines), grey dust
    ///   the file     THE OPEN FILE ahead of it on the board, 2 squares wide and as long as 0.6 s of its run, bending with it:
    ///                teal on its side's screens, red with a red floor on the other side's, a red pool of light 6 m ahead;
    ///                on its own screen the edge speed lines
    ///   the pins     each capture a move of the rook on the seventh rank (R×a7, R×b7 … R×h7); four in a moment is the
    ///                STRIKE, its signature: the blow, the rook's own slow motion after it, "스트라이크!!", the pins' clatter
    ///   the rest     the rook lift (its jump: "룩 리프트!", a white square wave, a teal one where it lands), a crash into a
    ///                wall (grey: grit, a grey square wave, a boom, a punch on its own screen), a teammate launched ahead is
    ///                castling ("O-O!", a teal trail on it), standing up on a teal square with a tock
    ///
    /// R1028, Sword Fight (<see cref="SwordLook"/>; 사용자 12-08 "킹 베기 궁극기 작업 채팅 읽고 룩 시작해 궁극기 시작해", the king's way:
    /// "기존 연출은 유지", no HUD): the same beats drawn as the rook's F is - its own beige (#D3B596, the board's BOrange)
    /// instead of the teal (the other side's red on this screen), its own prefabs (Resources/VfxSets/Rook): the slam's
    /// scorched ring and flash where it topples and under the STRIKE (F_Slam), a scorched square where it lifts off, lands
    /// and stands up (F_Stamp), the wave's burnt line laid on the board behind the rolling column (F_Line, a new stretch
    /// each time it turns or lands, each burning out behind it), the F's flash and sparks on each pin (F_Hit, on their
    /// chest). The rims, the open file on its side's screens, the lines, the waves, the words' colour beige; the crash stays
    /// grey. The words are Pawn Rush's still; its sounds its own since R1029 ③ (RrSound, below).
    /// </summary>
    public partial class PawnRushSkillFx
    {
        sealed class RrFx
        {
            public Mesh baked;
            public Material[] mats;
            public Matrix4x4 canon = Matrix4x4.identity;
            public float angle, width = 1f, length = 1f, nextRumble, nextDust, rimFlareAt = -10f;
            public bool rolling, stood, wasAir, pooled;
            public float airHeld;   // a joining PC: it is in the air here until its slam comes, or this time (RrAir is ahead of the body)
            public AudioSource loop;
            public CellMesh file, fileFill;
            /// <summary>R1028 (Sword Fight): the stretch of burnt line being laid behind the column, where it started and
            /// the way it went then.</summary>
            public ChessFight.VFX.VfxBeam scorch;
            public Vector3 scorchFrom, scorchDir;
            /// <summary>R1029 ②b (Sword Fight): the column's shape as it is drawn (the baked tower scaled and laid on its side,
            /// one part) its charred afterimages are drawn with, how far it has rolled since the last one and when the next
            /// may go.</summary>
            public Mesh column;
            public float ghostRun, nextGhost;
            /// <summary>R1029 ③ (Sword Fight): the rolling loop's level now (it eases to what the speed asks).</summary>
            public float loopLevel;
            /// <summary>R1029 ⑧ (2027-01-01, Sword Fight): what he does to the board (PawnRushSkillFx.UltBreak.Rook.cs), or none.</summary>
            public RrBreakFx broke;
        }

        // ---------------------------------------------------------------- R1029 ③: its sounds in Sword Fight

        // R1029 ③ (사용자 12-09 "룩 궁극기 소리 작업 시작해"), as the king's (R1028 ③), the queen's (R1030 ③) and the
        // bishop's (R1033 ③): its own ElevenLabs takes (eleven_text_to_sound_v3, ArtSource/SwordFight/UltCommonSfx/prompts.md
        // round 16, take 1 of each until the user picks) in place of what Sword Fight played for it - the knight's leap at
        // the topple and the lift, the knight's stomp on each pin, the Pawn Rush rook's wall (the clacks, the castling, the
        // tock and the rumble made in code were already off there). Realistic and heavy - stone, grit, armour; no tones:
        //   Topple  at the key, over the common cue: the tower slamming down on its side, the column starting to roll
        //   Roll    looping while it rolls: the column's rumble and the grit under it, louder and higher the faster it goes,
        //           low in the air, eased in and out
        //   Jump · Land   the rook lift: pushing off, and the slam where it comes down (a crash while it was in the air)
        //   Hit     each piece it runs down (a crunch on armour, the body thrown), a little different each time
        //   Strike  the strike: a crash through a whole row of armour
        //   Wall    running into a wall (or a step too high) and thrown back
        //   Stand   the tower set upright at the end
        // Each at the viewer's level (UltAudience: their side, how far), the topple at the common cue's (SwordCueLevel).
        // Pawn Rush plays what it did.

        enum RrSnd { Topple, Roll, Jump, Land, Hit, Strike, Wall, Stand }

        static readonly string[] RrSndFiles =
            { "RookUltTopple", "RookUltRoll", "RookUltJump", "RookUltLand", "RookUltHit", "RookUltStrike", "RookUltWall", "RookUltStand" };

        AudioClip[] rrSnd;

        void RrSndLoad()
        {
            if (rrSnd != null) return;
            rrSnd = new AudioClip[RrSndFiles.Length];
            for (int i = 0; i < rrSnd.Length; i++) rrSnd[i] = Resources.Load<AudioClip>(SwordCueFolder + RrSndFiles[i]);
        }

        /// <summary>Whether <paramref name="clip"/> is one of the rook's own (Sword Fight keeps it, SwordKeepsSound).</summary>
        bool RrSndKeeps(AudioClip clip) => clip != null && rrSnd != null && System.Array.IndexOf(rrSnd, clip) >= 0;

        /// <summary>The rook's own <paramref name="which"/> at <paramref name="level"/> (Sword Fight only).</summary>
        void RrSound(RrSnd which, float level, float pitch = 1f, float delay = 0f)
        {
            if (!SwordLook) return;
            RrSndLoad();
            var clip = rrSnd[(int)which];
            if (clip == null) return;
            UltAudioBuild();
            if (level > 0.001f) UltPlay(clip, level, delay, pitch);
        }

        /// <summary>R1029 ③: the rolling loop (Sword Fight), silent at first; RrStep sets its level and pitch.</summary>
        AudioSource RrRollLoop()
        {
            RrSndLoad();
            var clip = rrSnd[(int)RrSnd.Roll];
            if (clip == null || root == null) return null;
            var src = root.gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.loop = true;
            src.clip = clip;
            src.volume = 0f;
            src.time = Random.Range(0f, clip.length * 0.9f);
            src.Play();
            return src;
        }

        /// <summary>The rumble over: Sword Fight's rolling loop fades out in 0.3 s (under the tower standing up), Pawn Rush's
        /// stops.</summary>
        void RrLoopOff(RrFx f)
        {
            var src = f.loop;
            f.loop = null;
            if (src == null) return;
            if (!SwordLook)
            {
                Destroy(src);
                return;
            }
            float from = src.volume;
            anims.Add(new Ongoing((age, dt) =>
            {
                if (src == null) return false;
                float k = 1f - age / 0.3f;
                if (k <= 0f) return false;
                src.volume = from * k;
                return true;
            }, () => { if (src != null) Destroy(src); }) { tick = UltTick.Real });
        }

        // ---------------------------------------------------------------- R1029 ②b: the roll in Sword Fight

        // R1029 ②b (사용자 12-09, the screenshot of the rolling rook: "룩 굴러 갈 때 멋있게 바꿔줘"): in Sword Fight the roll
        // is drawn in the rook F's own language - the towers' charred copies burning away, the board's real dust - in place
        // of the Pawn Rush neon: no glowing rings on its round ends or line on its leading edge, no glowing smoke or sparks.
        //   afterimages  a dark charred copy of the turning column left behind it every 0.7 m of its run, in the rook F's
        //                phantom (its towers' copies: near black, a beige rim, burning away from its edges). Drawn here, not
        //                by VfxPhantom, so a copy can live (12-09, 사용자 "잔상 그래픽을 약간 만 더 좋게 해줘"): it is born
        //                white-hot round its rim and cools to the beige, goes on turning as the column did and slows to a
        //                stop, swells a little round its long axis and lifts as it burns, so the trail reads as heat left
        //                in the air rather than a row of stiff dark logs; it comes in over a moment (no dark blob on the
        //                column) and fades from the oldest, more solid the faster it goes
        //   the plough   the board's dust pushed out low at both ends of where it presses on the floor, a sheet of it off
        //                its whole width behind, grit flicked up off the boards (SkillDust, the F's dust: it hugs the floor)
        //   the rest     its burnt line under it (F_Line, ①), the open file ahead dimmer (beige, not white), every dust ring
        //                of the topple, the lift, the landing and the stand-up as real dust too

        /// <summary>R1029 ②b: the column as drawn in its own turning frame - the baked tower's vertices through
        /// <paramref name="local"/> (its scale and its lying down), all in one part (the afterimage has one material).</summary>
        static Mesh RrColumnMesh(Mesh baked, Matrix4x4 local)
        {
            var v = baked.vertices;
            var n = baked.normals;
            var normalM = local.inverse.transpose;
            for (int i = 0; i < v.Length; i++)
            {
                v[i] = local.MultiplyPoint3x4(v[i]);
                if (i < n.Length) n[i] = normalM.MultiplyVector(n[i]).normalized;
            }
            var all = new List<int>();
            for (int s = 0; s < baked.subMeshCount; s++) all.AddRange(baked.GetTriangles(s));
            var m = new Mesh { name = "Rook roll column", hideFlags = HideFlags.HideAndDontSave, indexFormat = baked.indexFormat };
            m.vertices = v;
            if (n.Length == v.Length) m.normals = n;
            var uv = baked.uv;
            if (uv.Length == v.Length) m.uv = uv;
            m.SetTriangles(all, 0);
            m.RecalculateBounds();
            return m;
        }

        static readonly int RrFadeId = Shader.PropertyToID("_Fade"), RrDissolveId = Shader.PropertyToID("_Dissolve"),
            RrIntensityId = Shader.PropertyToID("_Intensity"), RrRimId = Shader.PropertyToID("_Color");
        /// <summary>R1029 ②b: metres of the roll between two afterimages.</summary>
        const float RrGhostGap = 0.7f;
        Material rrGhostMat;
        bool rrGhostLooked;

        /// <summary>The rook F's phantom material (its F_Phantom's), once.</summary>
        Material RrGhostMaterial()
        {
            if (!rrGhostLooked)
            {
                rrGhostLooked = true;
                var prefab = ChessFight.VFX.VfxSet.Load("Rook")?.Find("F_Phantom");
                var phantom = prefab != null ? prefab.GetComponentInChildren<ChessFight.VFX.VfxPhantom>(true) : null;
                rrGhostMat = phantom != null ? phantom.material : null;
            }
            return rrGhostMat;
        }

        /// <summary>R1029 ②b: a charred copy of the column where it is now, left behind and drawn while it burns away (see
        /// above).</summary>
        void RrGhost(UltShow u, RrFx f, PawnRushSkillParams s, Vector3 center, Vector3 dir, float speed, float fast, float dt)
        {
            if (f.column == null || speed < 1.5f) return;
            f.ghostRun += speed * dt;
            if (f.ghostRun < RrGhostGap || Clock < f.nextGhost) return;
            f.ghostRun = 0f;
            f.nextGhost = Clock + 0.05f;
            var mat = RrGhostMaterial();
            if (mat == null) return;
            var mesh = f.column;
            float angle = f.angle;
            float spin = speed / Mathf.Max(0.3f, s.rrRadius) * Mathf.Rad2Deg * 0.55f;   // deg/s, a little behind the column's
            float life = Mathf.Lerp(0.5f, 0.7f, fast), solid = Mathf.Lerp(0.5f, 0.85f, fast);
            Quaternion look = Quaternion.LookRotation(dir, Vector3.up);
            Vector3 at = center - dir * 0.12f;
            Color hot = SwordSide(u.by, SwordRookPale), cool = SwordSide(u.by, SwordRookBeige);
            var skin = u.by != null ? u.by.skin : null;
            var block = new MaterialPropertyBlock();
            var rp = new RenderParams(mat)
            {
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows = false,
                layer = skin != null ? skin.gameObject.layer : 0,
                worldBounds = new Bounds(at, Vector3.one * (s.rrLength + 2f)),
                matProps = block,
            };
            anims.Add(new Ongoing((age, step) =>
            {
                if (mesh == null || age >= life) return false;
                float k = age / life;
                // Turning on as the column did, slowing to a stop by the end (the integral of a spin falling to 0).
                float turned = spin * (age - age * age / (2f * life));
                Quaternion turn = look * Quaternion.AngleAxis(angle + turned, Vector3.right) * Quaternion.Euler(0f, 0f, -90f);
                // Swelling round its long axis (the mesh's own y), lifting and falling back a little as it burns.
                float swell = 0.12f * Mathf.Sqrt(k);
                Vector3 pos = at + Vector3.up * (0.18f * k) - dir * (0.25f * k);
                var m = Matrix4x4.TRS(pos, turn, Vector3.one) * Matrix4x4.Scale(new Vector3(1f + swell, 1f + swell * 0.3f, 1f + swell));
                float cooled = Smooth01(k / 0.4f);
                block.SetFloat(RrFadeId, solid * Smooth01(age / 0.05f) * Mathf.Pow(1f - k, 1.4f));
                block.SetFloat(RrDissolveId, Mathf.Pow(k, 1.35f));
                block.SetFloat(RrIntensityId, Mathf.Lerp(2.8f, 1.3f, cooled));
                block.SetColor(RrRimId, Color.Lerp(hot, cool, cooled));
                Graphics.RenderMesh(rp, mesh, 0, m);
                return true;
            }));
        }

        /// <summary>R1029 ②b: the board's dust as the column ploughs on (see above): two low billows thrown out at its ends,
        /// one off its width behind, now and then a fleck of grit.</summary>
        void RrPlough(RrFx f, PawnRushSkillParams s, Vector3 ground, Vector3 dir, float speed, float fast)
        {
            var dust = kit != null ? kit.realDust : null;
            if (dust == null || !dust.Ready) return;
            SkillDust.Tint(kit.dust.light, kit.dust.deep, out var lit, out var shade);
            float floorY = SkillDust.FloorY(ground + Vector3.up * 0.3f);
            if (float.IsNegativeInfinity(floorY)) floorY = ground.y;
            Vector3 right = new Vector3(dir.z, 0f, -dir.x), under = new Vector3(ground.x, floorY, ground.z);
            float half = s.rrLength * 0.5f;
            for (int side = -1; side <= 1; side += 2)
            {
                float size = Random.Range(0.16f, 0.26f) * (0.75f + 0.5f * fast);
                Vector3 at = under + right * (side * half * Random.Range(0.85f, 1.05f)) - dir * (s.rrRadius * 0.25f);
                dust.Emit(at + Vector3.up * (size * 0.35f), right * (side * Random.Range(1.5f, 3f) * (0.6f + fast)) - dir * (speed * 0.15f) + Vector3.up * 0.1f,
                          size, Random.Range(0.9f, 1.3f), lit, shade, 1.8f, 0.05f, 0.3f + 0.15f * fast, floorY);
            }
            {
                float size = Random.Range(0.18f, 0.3f);
                Vector3 at = under + right * (Random.Range(-half, half) * 0.8f) - dir * (s.rrRadius * 0.7f);
                dust.Emit(at + Vector3.up * 0.08f, -dir * (speed * Random.Range(0.1f, 0.25f)) + right * Random.Range(-0.6f, 0.6f) + Vector3.up * Random.Range(0.1f, 0.35f),
                          size, Random.Range(1f, 1.5f), lit, shade, 1.6f, 0.06f, 0.28f + 0.12f * fast, floorY);
            }
            if (Random.value < 0.3f + 0.5f * fast)
                dust.Grit(under + right * (Random.Range(-half, half) * 0.9f) - dir * (s.rrRadius * 0.5f) + Vector3.up * 0.05f,
                          -dir * (speed * Random.Range(0.15f, 0.35f)) + Vector3.up * Random.Range(1.5f, 3f) + Random.insideUnitSphere * 0.8f,
                          Random.Range(0.015f, 0.032f), Random.Range(0.6f, 0.9f), shade, floorY);
        }

        /// <summary>A ring of dust where it falls, lands or stands: real dust in Sword Fight (R1029 ②b), Pawn Rush's grey puffs
        /// there.</summary>
        void RrDustRing(Vector3 at, int count, float radius, float speed, float size, float life)
        {
            var dust = SwordLook && kit != null ? kit.realDust : null;
            if (dust != null && dust.Ready)
            {
                // (The grey puffs went out at speed against a drag of 2.5: about speed × 0.35 m.)
                dust.Ring(at, Mathf.Max(4, Mathf.RoundToInt(count * 0.7f)), Mathf.Max(radius, speed * 0.35f), kit.dust.light, kit.dust.deep, size * 0.4f, life * 0.8f);
                return;
            }
            DustRing(at, count, radius, speed, new Color(0.58f, 0.58f, 0.6f), size, life);
        }

        static void RrColumnOff(RrFx f)
        {
            if (f.column != null) Destroy(f.column, 1.5f);   // (the last afterimages draw this very mesh while they burn away)
            f.column = null;
        }

        /// <summary>R1028: the rook's beige as its Sword Fight F draws it (SwordFightSkillFx.Board BOrange #D3B596) and its
        /// pale form (#ECDCC8).</summary>
        static readonly Color SwordRookBeige = new Color(0.827f, 0.71f, 0.588f);
        static readonly Color SwordRookPale = new Color(0.925f, 0.863f, 0.784f);

        /// <summary>R1028: the rook's beige in Sword Fight (the other side's red on this screen), Pawn Rush's colour there.</summary>
        Color RrOwn(UltShow u, Color pawnRush, bool pale = false) =>
            SwordLook ? SwordSide(u.by, pale ? SwordRookPale : SwordRookBeige) : pawnRush;

        /// <summary>R1028 (Sword Fight): the F's burnt line laid on the board behind the rolling column: one straight stretch
        /// from where it started to under the column now, let go (to burn out from its tail) and a new one begun when the
        /// rook turns more than 12°, has laid 14 m, or leaves the ground; none in the air.</summary>
        void RrScorch(UltShow u, RrFx f, Vector3 ground, Vector3 dir, bool air)
        {
            Vector3 at = Ground(ground + Vector3.up * 0.3f);
            if (f.scorch != null)
            {
                bool turned = Vector3.Dot(f.scorchDir, dir) < 0.978f;   // cos 12°
                if (air || turned || Flat(at - f.scorchFrom).sqrMagnitude > 14f * 14f || Mathf.Abs(at.y - f.scorchFrom.y) > 0.35f)
                    RrScorchOff(f);
                else
                    f.scorch.Reach(at);
            }
            if (f.scorch == null && !air)
            {
                var go = SwordVfx(u.by, "Rook", "F_Line", at, dir);
                f.scorch = go != null ? go.GetComponentInChildren<ChessFight.VFX.VfxBeam>(true) : null;
                f.scorchFrom = at;
                f.scorchDir = dir;
                if (f.scorch != null) f.scorch.Reach(at);
            }
        }

        static void RrScorchOff(RrFx f)
        {
            if (f.scorch != null) f.scorch.Release();
            f.scorch = null;
        }

        static readonly Vector2Int[] RrLines = { new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1) };

        string RrNota(UltShow u, string nota) => u.black ? Mirror(nota) : nota;

        readonly HashSet<RagdollPawn> rollHidden = new HashSet<RagdollPawn>();

        static float RrSpeedOf(RagdollPawn p, PawnRushSkillParams s) =>
            p != null && s != null ? (p.PlanNote & RagdollPawn.RrSpeedMask) / 15f * s.rrSpeed1 : 0f;

        void RrCast(UltShow u)
        {
            u.state = new RrFx();
        }

        /// <summary>The topple: the tower as it stands now, baked, laid on its side; dust.</summary>
        void RrTopple(UltShow u, RrFx f, SkillFxEvent e)
        {
            var s = Params;
            var skin = u.by != null ? u.by.skin : null;
            if (skin == null || s == null) return;
            f.baked = new Mesh { name = "Rook roll", hideFlags = HideFlags.HideAndDontSave };
            BakeSkin(skin, f.baked);
            f.baked.RecalculateBounds();
            Bounds b = f.baked.bounds;
            Quaternion skinRot = skin.transform.rotation;
            Vector3 skinPos = skin.transform.position, worldCenter = skinPos + skinRot * b.center;
            Vector3 face = Flat(u.by.Facing);
            Quaternion facing = Quaternion.LookRotation(face.sqrMagnitude > 1e-4f ? face.normalized : Vector3.forward, Vector3.up);
            f.canon = Matrix4x4.Rotate(Quaternion.Inverse(facing)) * Matrix4x4.Translate(skinPos - worldCenter) * Matrix4x4.Rotate(skinRot);
            Vector3 lo = Vector3.one * float.MaxValue, hi = Vector3.one * float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(i % 2 == 0 ? b.min.x : b.max.x, i / 2 % 2 == 0 ? b.min.y : b.max.y, i / 4 == 0 ? b.min.z : b.max.z);
                Vector3 c = f.canon.MultiplyPoint3x4(corner);
                lo = Vector3.Min(lo, c);
                hi = Vector3.Max(hi, c);
            }
            Vector3 size = hi - lo;
            f.width = 2f * s.rrRadius / Mathf.Max(0.2f, Mathf.Max(size.x, size.z));
            f.length = s.rrLength / Mathf.Max(0.2f, size.y);
            f.mats = skin.sharedMaterials;
            f.rolling = true;
            if (Breaks(u)) { RrBreakTopple(u, f, e); return; }
            if (SwordLook)
            {
                // R1029 ②b: the column as drawn, for its charred afterimages.
                f.column = RrColumnMesh(f.baked, Matrix4x4.Scale(new Vector3(f.width, f.length, f.width)) * f.canon);
            }
            Vector3 floor = Ground(e.at);
            RrDustRing(floor, 12, 1.2f, 6f, 1f, 1f);
            // R1028 (Sword Fight): its F's slam where it falls - the scorched ring and the beige flash.
            if (SwordLook) SwordVfx(u.by, "Rook", "F_Slam", floor, face);
            UltSquareWave(floor, FamSquare * 0.5f, 9f, 0.6f, RrOwn(u, Teal), SwordLook ? 2f : 3f);
            BoardLines(u, Cell(floor), RrLines, 10, RrOwn(u, Teal), 1.2f, 1.5f);   // its file and rank: the rook's lines
            if (SwordLook)
            {
                // R1029 ③: its own slam at the key and its own rolling loop (the code-made rumble is not played there).
                RrSound(RrSnd.Topple, SwordCueLevel(u));
                f.loop = RrRollLoop();
                f.loopLevel = 0f;
            }
            else UltSound(UltSfx.Boom, floor);
            RrRims(u, f);
            UltAudioBuild();
            if (sfxRumble != null && !SwordLook)   // R1028: the rumble is made in code, so not in Sword Fight
            {
                f.loop = root.gameObject.AddComponent<AudioSource>();
                f.loop.playOnAwake = false;
                f.loop.spatialBlend = 0f;
                f.loop.clip = sfxRumble;
                f.loop.loop = true;
                f.loop.volume = 0f;
                f.loop.Play();
            }
        }

        void RrStep(UltShow u, float dt, Camera cam)
        {
            if (!(u.state is RrFx f) || u.by == null) return;
            var s = Params;
            bool roll = f.rolling && !f.stood && u.Playing && s != null && f.baked != null;
            if (!roll)
            {
                RrLoopOff(f);
                if (f.broke != null) RrBreakDown(u, f, false);
                if (f.baked != null && (f.stood || !u.Playing)) { Destroy(f.baked); f.baked = null; }
                if (f.stood || !u.Playing) RrColumnOff(f);
                RrFileOff(f);
                RrScorchOff(f);
                return;
            }
            var skin = u.by.skin;
            if (skin != null)
            {
                skin.forceRenderingOff = true;
                rollHidden.Add(u.by);
            }
            float speed = RrSpeedOf(u.by, s);
            bool air = (u.by.PlanNote & RagdollPawn.RrAir) != 0;
            // 2027-01-01: on a joining PC the note comes at once and the body the playback delay later, so it was down before it was seen
            // to land: the touchdown was drawn in the air and its slam (RrCrash, which comes with the body) sounded as a crash into a wall.
            if (u.by.NetworkPuppet)
            {
                if (air) f.airHeld = Time.time + 0.3f;
                else if (f.wasAir && Time.time < f.airHeld) air = true;
            }
            Vector3 center = u.by.Hips.position, dir = u.by.PlanDir;
            dir = Flat(dir).sqrMagnitude > 1e-4f ? Flat(dir).normalized : Vector3.forward;
            f.angle += speed / Mathf.Max(0.3f, s.rrRadius) * Mathf.Rad2Deg * dt;
            Quaternion turn = Quaternion.LookRotation(dir, Vector3.up) * Quaternion.AngleAxis(f.angle, Vector3.right) * Quaternion.Euler(0f, 0f, -90f);
            Matrix4x4 m = Matrix4x4.TRS(center, turn, Vector3.one) * Matrix4x4.Scale(new Vector3(f.width, f.length, f.width)) * f.canon;
            var bounds = new Bounds(center, Vector3.one * (s.rrLength + 2f));
            if (f.broke != null) m = RrBreakBody(f, center, dir, turn);   // (he swells as he goes down)
            for (int i = 0; i < f.baked.subMeshCount && f.mats != null && f.mats.Length > 0; i++)
            {
                var mat = f.mats[Mathf.Min(i, f.mats.Length - 1)];
                if (mat == null) continue;
                var rp = new RenderParams(mat)
                {
                    shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On,
                    receiveShadows = true,
                    layer = skin != null ? skin.gameObject.layer : 0,
                    renderingLayerMask = skin != null ? skin.renderingLayerMask : 1u,   // (the stage's rim light on the column)
                    worldBounds = bounds,
                };
                Graphics.RenderMesh(rp, f.baked, i, m);
            }
            // Dust and grit off the ground behind it; the ground shaking under whoever it passes; its rumble.
            Vector3 ground = center - Vector3.up * s.rrRadius;
            float fast = Mathf.Clamp01(speed / Mathf.Max(1f, s.rrSpeed1));
            if (f.broke != null) RrBreakRoll(u, f, s, center, dir, speed, fast, air, dt, cam);
            else if (SwordLook)
            {
                // R1029 ②b: its charred afterimages, the board's real dust ploughed up (no glowing smoke or sparks).
                RrGhost(u, f, s, center, dir, speed, fast, dt);
                if (!air && dt > 0f && Clock >= f.nextDust)
                {
                    // (Thin and low, as the rook F's own dust: "먼지는 바닥에 좌악 깔려야돼", "먼지가 많아 줄여", 10-28.)
                    f.nextDust = Clock + Mathf.Lerp(0.1f, 0.055f, fast);
                    RrPlough(f, s, ground, dir, speed, fast);
                }
            }
            else if (!air && dt > 0f && Clock >= f.nextDust)
            {
                f.nextDust = Clock + Mathf.Lerp(0.06f, 0.02f, fast);
                Vector3 right = new Vector3(dir.z, 0f, -dir.x);
                Vector3 at = ground + right * Random.Range(-s.rrLength, s.rrLength) * 0.45f - dir * s.rrRadius * 0.6f;
                smoke.Emit(at, -dir * speed * 0.15f + Vector3.up * Random.Range(0.6f, 1.6f), Random.Range(0.6f, 1.2f), Random.Range(0.6f, 1f), Tint(new Color(0.58f, 0.55f, 0.5f), 0.1f));
                if (fast > 0.5f) sparks.Emit(at, -dir * speed * 0.3f + Vector3.up * 2f + Random.insideUnitSphere, 0.04f, 0.4f, Tint(Random.value < 0.5f ? Color.white : RrOwn(u, TealPale, true), 0.2f));
            }
            if (cam != null && !air && Clock >= f.nextRumble)
            {
                f.nextRumble = Clock + 0.15f;
                float near = Mathf.Clamp01(1f - Vector3.Distance(cam.transform.position, center) / 18f);
                if (near > 0f) Shake(0.05f * near * (0.4f + fast), 0.2f);
            }
            if (f.loop != null && SwordLook)
            {
                // R1029 ③: its own rumble - 0.3 slow to 0.5 at full speed of the viewer's level, 0.12 in the air, easing
                // there over a quarter of a second; a little higher the faster it goes.
                float want = (air ? 0.12f : 0.3f + 0.2f * fast) * UltAudience(u, center);
                f.loopLevel = Mathf.MoveTowards(f.loopLevel, want, Mathf.Max(dt, 0f) / 0.25f);
                f.loop.volume = Mathf.Clamp01(f.loopLevel * ChessFight.Game.GameSettings.Effects);
                f.loop.pitch = (0.88f + 0.24f * fast) * UltSfxPitch;
            }
            else if (f.loop != null)
            {
                float d = cam != null ? Vector3.Distance(cam.transform.position, center) : 10f;
                f.loop.volume = (air ? 0.15f : 0.75f) * (0.35f + 0.65f * fast) * Mathf.Clamp01(1.2f - d / 60f) * ChessFight.Game.GameSettings.Effects;
                f.loop.pitch = (0.8f + 0.6f * fast) * UltSfxPitch;
            }
            // The rook lift's touchdown: a teal square wave, dust and a tock.
            if (f.wasAir && !air)
            {
                if (f.broke != null) RrBreakLand(u, f, Ground(ground + Vector3.up * 0.3f), 0.75f);
                else
                {
                    // R1028 (Sword Fight): a scorched square where it comes down (its F's F_Stamp).
                    if (SwordLook) SwordVfx(u.by, "Rook", "F_Stamp", Ground(ground + Vector3.up * 0.3f), dir);
                    UltSquareWave(ground, FamSquare * 0.5f, 7f, 0.5f, RrOwn(u, Teal), SwordLook ? 2f : 3f);
                    RrDustRing(ground, 12, 1f, 5f, 0.9f, 0.9f);
                }
                UltClip(UltClipId.Tock, 0.6f * UltAudience(u, ground));
            }
            f.wasAir = air;
            if (f.broke == null)
            {
                if (SwordLook) RrScorch(u, f, ground, dir, air);   // R1028: its F's burnt line laid behind it
                RrDrawFile(u, f, s, center, dir, speed, cam);
            }
            if (Viewer == u.by) UltEdgeLines(0.10f + 0.25f * Mathf.Clamp01((speed - 15f) / 25f));
        }

        /// <summary>The column's neon: a teal ring (1.5 m, ×3) on each round end turning with it, flaring brighter for 0.2 s at
        /// the rook lift; a white line flickering on its leading edge above 30 m/s.</summary>
        void RrRims(UltShow u, RrFx f)
        {
            var s = Params;
            if (s == null) return;
            if (SwordLook) return;   // R1029 ②b: no neon in Sword Fight (its afterimages and dust instead, RrGhost · RrPlough)
            BrdBuild();
            bool Rolling() => u.Playing && f.rolling && !f.stood && u.by != null && f.baked != null;
            Vector3 Dir() => Flat(u.by.PlanDir).sqrMagnitude > 1e-4f ? Flat(u.by.PlanDir).normalized : Vector3.forward;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? -1f : 1f;
                Add(new Shape(root, "Rr rim", meshQuad, matRing)
                {
                    life = 1e9f,
                    animate = (sh, t) =>
                    {
                        if (!u.Playing || f.stood) { sh.life = 0f; return; }
                        if (!Rolling()) { sh.bright = 0f; return; }
                        Vector3 dir = Dir(), right = new Vector3(dir.z, 0f, -dir.x);
                        sh.at = u.by.Hips.position + right * (side * s.rrLength * 0.5f);
                        sh.rotation = Quaternion.LookRotation(right, Vector3.up) * Quaternion.Euler(0f, 0f, f.angle);
                        float r = s.rrRadius / 0.86f * 2f;
                        sh.scale = new Vector3(r, r, 1f);
                        // R1028 (Sword Fight): beige, a little softer (the F's glow, not neon).
                        sh.color = HdrA(RrOwn(u, Teal), (Clock - f.rimFlareAt < 0.2f ? 4f : 3f) * (SwordLook ? 0.75f : 1f));
                        sh.bright = 1f;
                    },
                });
            }
            Add(new Shape(root, "Rr leading edge", meshCylinder, matBrdLine)
            {
                life = 1e9f,
                animate = (sh, t) =>
                {
                    if (!u.Playing || f.stood) { sh.life = 0f; return; }
                    if (!Rolling() || RrSpeedOf(u.by, s) < 30f) { sh.bright = 0f; return; }
                    Vector3 dir = Dir(), right = new Vector3(dir.z, 0f, -dir.x);
                    sh.at = u.by.Hips.position + dir * (s.rrRadius * 0.98f) - right * (s.rrLength * 0.5f);
                    sh.rotation = Quaternion.FromToRotation(Vector3.up, right);
                    sh.scale = new Vector3(0.03f, s.rrLength, 0.03f);
                    sh.color = HdrA(SwordLook ? RrOwn(u, Color.white, true) : Color.white, 3f);
                    sh.bright = 0.6f + 0.4f * Mathf.Sin(Clock * 47f);
                },
            });
        }

        /// <summary>THE OPEN FILE ahead (every screen): the board squares 2 wide (4.4 m) along its heading for 0.6 s of its run
        /// (9-24 m), snapped to the board and bending with it - teal ×1.6 on its side's screens, red ×2 with a red floor (0.3)
        /// on the other side's - and a red pool of light 6 m ahead (half on its side's screens).</summary>
        void RrDrawFile(UltShow u, RrFx f, PawnRushSkillParams s, Vector3 center, Vector3 dir, float speed, Camera cam)
        {
            var me = Viewer;
            bool ours = me == null || !Teams.AreEnemies(me.Team, u.by.Team);
            if (f.file == null) f.file = BrdMesh("Rr open file", ours ? matFrame : matBrdFrameRed);
            if (f.fileFill == null && !ours) f.fileFill = BrdMesh("Rr open file floor", matBrdFillRed);
            if (!f.pooled)
            {
                f.pooled = true;
                UltWarnPool(u, () => u.by != null ? u.by.Hips.position + Flat(u.by.PlanDir).normalized * 6f - Vector3.up * s.rrRadius : center, 3.3f, 0.3f, 60f,
                            () => u.Playing && f.rolling && !f.stood, 8f, 0.5f);
            }
            float floorY = center.y - s.rrRadius, len = Mathf.Clamp(Mathf.Max(speed, 15f) * 0.6f, 9f, 24f);
            Vector3 right = new Vector3(dir.z, 0f, -dir.x);
            f.file.Begin(cam);
            f.fileFill?.Begin(cam);
            rrSeen.Clear();
            for (float x = s.rrRadius; x <= len + s.rrRadius; x += 1f)
                for (float across = -FamSquare; across <= FamSquare + 0.01f; across += FamSquare)
                {
                    var c = Cell(center + dir * x + right * across);
                    if (!rrSeen.Add(c)) continue;
                    float fy = BoardFloor(u, c, floorY);
                    if (float.IsNaN(fy)) continue;
                    Vector3 p = CellFlat(c);
                    p.y = fy;
                    float k = 1f - Smooth01((x - len * 0.7f) / (len * 0.3f + 1f));
                    // R1028 (Sword Fight): beige on its side's screens (the other side's stays red); R1029 ②b dimmer (×0.9,
                    // ×1.3 bloomed white in the screenshot).
                    f.file.Quad(p + Vector3.up * 0.05f, FamSquare * 0.96f, BrdTimes(ours ? RrOwn(u, Teal) : Blood, ours ? (SwordLook ? 0.9f : 1.6f) : 2f), k);
                    if (f.fileFill != null)
                    {
                        BrdFillColour(Blood, 0.9f, 0.3f, k, out var rgb, out var alpha);
                        f.fileFill.Quad(p + Vector3.up * 0.035f, FamSquare * 0.96f, rgb, alpha);
                    }
                }
            f.file.End();
            f.fileFill?.End();
        }

        readonly HashSet<Vector2Int> rrSeen = new HashSet<Vector2Int>();

        void RrFileOff(RrFx f)
        {
            BrdKill(f.file);
            BrdKill(f.fileFill);
            f.file = f.fileFill = null;
        }

        /// <summary>Every frame: a rook whose roll is over shows its own skin again.</summary>
        void UltRollRestore()
        {
            if (rollHidden.Count == 0) return;
            rollHiddenGone.Clear();
            foreach (var p in rollHidden)
            {
                bool still = false;
                foreach (var u in ults)
                    if (u.by == p && u.state is RrFx f && f.rolling && !f.stood && u.Playing) still = true;
                if (still) continue;
                if (p != null && p.skin != null) p.skin.forceRenderingOff = false;
                rollHiddenGone.Add(p);
            }
            foreach (var p in rollHiddenGone) rollHidden.Remove(p);
        }

        readonly List<RagdollPawn> rollHiddenGone = new List<RagdollPawn>();

        void DestroyRolls()
        {
            foreach (var p in rollHidden) if (p != null && p.skin != null) p.skin.forceRenderingOff = false;
            rollHidden.Clear();
            foreach (var u in ults)
                if (u.state is RrFx f)
                {
                    if (f.baked != null) Destroy(f.baked);
                    if (f.loop != null) Destroy(f.loop);
                    RrColumnOff(f);
                    RrBreakClear(f);
                }
        }

        void RrStateFx(UltShow u, SkillFxEvent e)
        {
            if (!(u.state is RrFx f)) return;
            Vector3 floor = Ground(e.at);
            switch (e.count)
            {
                case RagdollPawn.RrTopple:
                    RrTopple(u, f, e);
                    break;
                case RagdollPawn.RrJump:
                    // The rook lift: its rims flare, a white square wave where it takes off.
                    f.rimFlareAt = Clock;
                    if (f.broke != null) RrBreakLand(u, f, floor, 0.4f);
                    else
                    {
                        RrDustRing(floor, 12, 1f, 5f, 0.9f, 0.9f);
                        // R1028 (Sword Fight): a scorched square where it leaves the ground (F_Stamp), its pale beige wave.
                        if (SwordLook) SwordVfx(u.by, "Rook", "F_Stamp", floor, e.dir);
                        UltSquareWave(floor, FamSquare * 0.5f, 7f, 0.5f, RrOwn(u, Color.white, true), 1.2f);
                    }
                    UltPopWord(e.at + Vector3.up * 3f, "룩 리프트!", HdrA(RrOwn(u, Teal), 1.3f), 0.7f, 0.9f);
                    if (SwordLook) RrSound(RrSnd.Jump, 0.85f * UltAudience(u, e.at));   // R1029 ③ (not the knight's leap)
                    else UltSound(UltSfx.Leap, e.at, 4);
                    break;
                case RagdollPawn.RrCrash:
                    // Grey, never red: grit, a grey square wave, the boom; a punch on its own screen.
                    if (f.broke != null) RrBreakCrash(u, f, e, floor);
                    else RrDustRing(floor, 20, 1.4f, 7f, 1f, 1.1f);
                    if (f.broke != null) { }
                    else if (SwordLook && kit != null && kit.realDust != null && kit.realDust.Ready)
                        kit.realDust.Burst(e.at + Vector3.up * 0.6f, kit.dust.light, kit.dust.deep, 7, 0.9f, 0.3f, 0.5f, 0.3f);   // R1029 ②b: dust and grit, not glowing sparks
                    else
                    {
                        SparkBurst(e.at + Vector3.up, 20, Color.white, -e.dir, 70f, 4f, 12f, 0.7f, 0.04f);
                        SparkBurst(e.at + Vector3.up, 20, new Color(0.7f, 0.7f, 0.72f), -e.dir, 70f, 4f, 12f, 0.7f, 0.04f);
                    }
                    if (f.broke == null) UltSquareWave(floor, FamSquare * 0.5f, 8f, 0.5f, new Color(0.6f, 0.6f, 0.62f), 1f);
                    if (SwordLook)
                    {
                        // R1029 ③: its slam coming down where it was in the air (the lift, off an edge), its crash into a
                        // wall otherwise (not the Pawn Rush rook's wall).
                        if (f.wasAir) RrSound(RrSnd.Land, 0.9f * UltAudience(u, e.at));
                        else RrSound(RrSnd.Wall, 0.85f * UltAudience(u, e.at), Random.Range(0.96f, 1.04f));
                        f.airHeld = 0f;
                    }
                    else
                    {
                        UltPlay(sfxImpactLow, 0.9f, 0f, 1.2f);
                        UltPlay(clipWall, 0.8f);
                    }
                    UltFrames(ImpactSeq.Best, e.at, u);
                    {
                        var cam = ViewCamera;
                        float near = cam != null ? Mathf.Clamp01(1f - Vector3.Distance(cam.transform.position, e.at) / 30f) : 0.5f;
                        Shake(Viewer == u.by ? 0.25f : 0.2f * near, 0.5f);
                    }
                    break;
                case RagdollPawn.RrLift:
                    // A teammate launched ahead: castling.
                    if (e.target != null)
                    {
                        var mate = e.target;
                        UltPopWord(HeadOf(mate) + Vector3.up * 1.2f, "O-O!", HdrA(RrOwn(u, Teal), 1.4f), 0.8f, 0.9f);
                        float until = Clock + 0.6f;
                        if (f.broke != null) RrBreakMate(u, mate, 0.6f);
                        else anims.Add(new Streak(root, matTrail, HdrA(RrOwn(u, Teal), SwordLook ? 1.6f : 2.2f), 0.45f, 0.6f, () => mate != null && Clock < until ? mate.Hips.position : (Vector3?)null));
                    }
                    UltMove(u, "O-O!", e.at);
                    UltClip(UltClipId.Castle, 0.8f * UltAudience(u, e.at));
                    break;
                case RagdollPawn.RrStrike:
                    // THE STRIKE, the signature: four pins in a moment.
                    UltBlow(u, ImpactSeq.Blow, e.at + Vector3.up * 1.5f);
                    UltSlow(u, UltSlowKind.SigAftermath);
                    UltTopWord("스트라이크!!", HdrA(RrOwn(u, Teal), 1.2f), 56);
                    UltBlowLight(e.at + Vector3.up * 3f);
                    for (int i = 0; i < 6; i++) UltPlay(sfxClack, 0.8f, i * 0.045f, 0.85f + i * 0.07f);
                    RrSound(RrSnd.Strike, 0.95f * UltAudience(u, e.at));   // R1029 ③ (Sword Fight; the clacks are off there)
                    // R1028 (Sword Fight): its F's slam under the strike.
                    if (f.broke != null) { RrBreakLand(u, f, floor, 1f); break; }
                    if (SwordLook) SwordVfx(u.by, "Rook", "F_Slam", floor, e.dir);
                    UltSquareWave(floor, FamSquare * 0.5f, 16f, 0.9f, RrOwn(u, Teal), SwordLook ? 2f : 3f);
                    break;
                case RagdollPawn.RrStand:
                    f.stood = true;
                    RrFileOff(f);
                    RrScorchOff(f);
                    if (f.broke != null)
                    {
                        RrBreakDown(u, f, true);
                        UltClip(UltClipId.Tock, 0.6f * UltAudience(u, floor));
                        RrSound(RrSnd.Stand, 0.8f * UltAudience(u, floor));
                        break;
                    }
                    RrDustRing(floor, 12, 1f, 5f, 0.9f, 0.9f);
                    // R1028 (Sword Fight): a scorched square where it stands up (F_Stamp).
                    if (SwordLook) SwordVfx(u.by, "Rook", "F_Stamp", floor, e.dir);
                    UltSquareWave(floor, FamSquare * 0.5f, 6f, 0.5f, RrOwn(u, Teal), SwordLook ? 2f : 3f);
                    SquareMark(u, Cell(floor), RrOwn(u, Teal), 1.15f, 0.42f, RrOwn(u, TealPale, true), SwordLook ? 2.4f : 3.2f, null, 0.9f, null, floor.y);
                    UltClip(UltClipId.Tock, 0.6f * UltAudience(u, floor));
                    RrSound(RrSnd.Stand, 0.8f * UltAudience(u, floor));   // R1029 ③ (Sword Fight; the tock is off there)
                    break;
            }
        }

        /// <summary>R1029: the rook's roll in Sword Fight (its capture's red marks are left out there, UltBrilliantStrike).</summary>
        bool RrSword(UltShow u) => SwordLook && u != null && u.skill == PawnRushSkillIds.RookRoll;

        /// <summary>R1029 (사용자 12-08 "상대를 맞추면 빨간 원기둥이 표시가 된다거나 … ai 스러워"): a stone column running a piece
        /// down, in place of the common capture's red square, ring, light from the sky and sparks: its F's flash on the chest
        /// (F_Hit, hung on it so it goes with them), a short warm flash, the board's dust thrown up low ahead of the column
        /// where it took their legs and a little grey grit, a small shake for a camera near it. No glow, no colour of the
        /// team: a blow, not a mark.</summary>
        void RrSwordImpact(UltShow u, SkillFxEvent e, Vector3 at)
        {
            var t = e.target;
            Vector3 dir = Flat(e.dir).sqrMagnitude > 1e-4f ? Flat(e.dir).normalized : Vector3.forward;
            if (u.state is RrFx rr && rr.broke != null)
            {
                Flare(at, SwordRookPale, 1.6f, 5f, 0.12f);
                RrBreakHit(u, e, at);
                var eye = ViewCamera;
                float close = eye != null ? Mathf.Clamp01(1f - Vector3.Distance(eye.transform.position, at) / 20f) : 0f;
                if (close > 0f) Shake(0.10f * close, 0.2f);
                return;
            }
            var hit = SwordVfx(u.by, "Rook", "F_Hit", at, dir);
            if (hit != null) hit.transform.SetParent(t.bodies[(int)BodyId.Chest].transform, true);
            Flare(at, SwordRookPale, 1.6f, 5f, 0.12f);
            Vector3 feet = Ground(t.Hips.position - Vector3.up * t.standHeight * 0.8f);
            var real = kit != null ? kit.realDust : null;
            if (real != null && real.Ready)
            {
                // R1029 ②b: the board's real dust, as the roll's own (no glowing smoke or sparks).
                SkillDust.Tint(kit.dust.light, kit.dust.deep, out var lit, out var shade);
                float floorY = SkillDust.FloorY(feet + Vector3.up * 0.3f);
                for (int i = 0; i < 7; i++)
                    real.Emit(feet + Random.insideUnitSphere * 0.3f + Vector3.up * 0.15f,
                              dir * Random.Range(2.5f, 5f) + Random.insideUnitSphere * 1.2f + Vector3.up * Random.Range(0.2f, 0.8f),
                              Random.Range(0.18f, 0.3f), Random.Range(0.9f, 1.3f), lit, shade, 1.6f, 0.15f, 0.6f, floorY);
                for (int i = 0; i < 4; i++)
                    real.Grit(feet + Vector3.up * 0.2f, dir * Random.Range(1.5f, 3.5f) + Vector3.up * Random.Range(1.5f, 3f) + Random.insideUnitSphere * 0.6f,
                              Random.Range(0.015f, 0.03f), Random.Range(0.6f, 0.9f), shade, floorY);
            }
            else
            {
                Color dust = new Color(0.6f, 0.56f, 0.5f);
                for (int i = 0; i < 9; i++)
                    smoke.Emit(feet + Random.insideUnitSphere * 0.35f + Vector3.up * 0.15f,
                               dir * Random.Range(2.5f, 6f) + Random.insideUnitSphere * 1.5f + Vector3.up * Random.Range(0.3f, 1.2f),
                               Random.Range(0.5f, 0.9f), Random.Range(0.5f, 0.9f), Tint(dust, 0.08f));
                SparkBurst(feet + Vector3.up * 0.3f, 6, new Color(0.42f, 0.4f, 0.37f), dir + Vector3.up * 0.6f, 50f, 3f, 7f, 0.45f, 0.035f);
            }
            var cam = ViewCamera;
            float near = cam != null ? Mathf.Clamp01(1f - Vector3.Distance(cam.transform.position, at) / 20f) : 0f;
            if (near > 0f) Shake(0.08f * near, 0.18f);
        }

        /// <summary>A pin, on every screen: the rook's capture on the seventh rank (R×a7, R×b7 … by how many it has bowled),
        /// a burst of white sparks, the pin's clack. The capture itself is the common one.</summary>
        void RrStrikeFx(UltShow u, SkillFxEvent e)
        {
            if (e.target == null) return;
            Vector3 at = ChestOf(e.target);
            if (RrSword(u)) RrSwordImpact(u, e, at);
            else SparkBurst(at, 16, Color.white, e.dir, 70f, 4f, 12f, 0.5f, 0.04f);
            int pin = Mathf.Max(1, e.count);
            // (Sword Fight: the square it was bowled over on, "+" for the enemy king; Pawn Rush: the seventh rank.)
            string real = BoardSquare(e.target.Hips.position);
            UltMove(u, real != null ? "R×" + real + (e.target.Piece == PieceKind.King ? "+" : "") : RrNota(u, $"R×{(char)('a' + (pin - 1) % 8)}7"), at);
            UltPlay(sfxClack, 0.9f, 0f, Random.Range(0.9f, 1.15f));
            // R1029 ③ (Sword Fight): its own crunch on armour, a little different each time, not the knight's stomp.
            if (SwordLook) RrSound(RrSnd.Hit, 0.85f * UltAudience(u, at), Random.Range(0.94f, 1.06f));
            else UltPlay(clipStomp, 0.6f);
            UltScreenStrike(u, e);
        }

        string RrHint(UltShow u)
        {
            if (u.by == null) return null;
            byte n = u.by.PlanNote;
            if ((n & RagdollPawn.RrAir) != 0) return "공중!";
            return (n & RagdollPawn.RrJumped) != 0 ? "이동 키로 몰기 (곧게 가면 빨라지고, 꺾으면 느려져요)" : "이동 키로 몰기, 점프로 크게 튀기 (한 번)";
        }

        string RrLine(UltShow u) => $"빠르기 {RrSpeedOf(u.by, Params):0} m/s, 쓰러뜨린 적 {u.struckSet.Count}";

        string RrWarning(UltShow u, RagdollPawn me)
        {
            var s = Params;
            if (u.by == null || me == null || s == null || !(u.state is RrFx f) || !f.rolling || f.stood) return null;
            Vector3 d = Flat(me.Hips.position - u.by.Hips.position), dir = Flat(u.by.PlanDir).normalized;
            float along = Vector3.Dot(d, dir), across = Mathf.Abs(Vector3.Dot(d, new Vector3(dir.z, 0f, -dir.x)));
            return along > 0f && along < 30f && across < s.rrLength * 0.5f + 1f ? "룩이 굴러와요. 옆으로 비켜요!" : null;
        }

        /// <summary>Before the key: enemies in the lane straight ahead along the camera's way (60 m), on the rook's screen.</summary>
        void RrPreview(RagdollPawn me, PawnRushSkillParams s, Camera cam, HashSet<RagdollPawn> wanted)
        {
            Vector3 dir = Flat(ViewAim(cam));
            if (dir.sqrMagnitude < 1e-4f) return;
            dir.Normalize();
            Vector3 right = new Vector3(dir.z, 0f, -dir.x), from = me.Hips.position;
            foreach (var e in RagdollPawn.All)
            {
                if (e == null || e == me || !Teams.AreEnemies(e.Team, me.Team) || e.State != PawnState.Active || e.SkillUntargetable) continue;
                Vector3 d = Flat(e.Hips.position - from);
                float along = Vector3.Dot(d, dir);
                if (along > 3f && along < 60f && Mathf.Abs(Vector3.Dot(d, right)) < s.rrLength * 0.5f + 0.5f) wanted.Add(e);
            }
        }
    }
}
