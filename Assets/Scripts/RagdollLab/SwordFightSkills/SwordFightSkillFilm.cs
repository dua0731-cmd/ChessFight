using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// Films the Sword Fight skills for review (R91): the probe's runs from a fixed
    /// camera per shot, game time stepped 1/fps per frame (Time.captureFramerate), every frame handed to whoever listens
    /// (in the editor SwordFightSkillFilmEncoder writes the .mp4), every StillEvery-th frame kept as a .jpg. Two films:
    /// full speed, then the same shots slowed ×0.3 from the moment each is staged. A caption names the skill at the top;
    /// the button the probe presses shows at the bottom (only in the film).
    /// </summary>
    [DefaultExecutionOrder(300)]   // after the effects shake the camera (210)
    public class SwordFightSkillFilm : MonoBehaviour
    {
        public static event Action<string, int, int, int> Began;
        public static event Action<Texture2D> Frame;
        public static event Action Ended;
        public static string Status { get; private set; } = "idle";
        public static int Frames { get; private set; }
        public static int StillEvery = 10;
        public static float SlowScale = 0.3f;
        public static bool Rolling { get; private set; }
        public static readonly List<string> Index = new List<string>();

        struct Shot
        {
            public string run, title, note;
            public Vector3 eye, look;
            public float fov;
        }

        static readonly Shot[] Shots =
        {
            new Shot { run = "king", title = "킹 · 왕의 반격", note = "가장자리를 등지고 받아내기 자세 → 적의 칼을 막고 반경 2.5 m를 밀어냄 → 가장자리 쪽 적은 장외",
                eye = new Vector3(3.0f, 3.6f, -3.6f), look = new Vector3(5.2f, 0.2f, -0.2f), fov = 46f },
            new Shot { run = "king-whiff", title = "킹 · 왕의 반격 (상대가 늦게 벨 때)", note = "자세 0.9초 동안 칼이 안 오면 방패(3층)가 회색으로 무너지고 조각이 작아져 사라짐 · 0.6초 빈틈 → 그때 맞음 (R133)",
                eye = new Vector3(3.0f, 3.6f, -3.6f), look = new Vector3(5.2f, 0.2f, -0.2f), fov = 46f },
            new Shot { run = "king-mid", title = "킹 · 왕의 반격 (맵 가운데)", note = "가운데에서 F → 0.3초 뒤 F8: 가장 가까운 적이 옆으로 와서 벰 → 받아내고 밀어냄 · 머리 위에 왕관 표시",
                eye = new Vector3(-2.6f, 2.7f, -4.9f), look = new Vector3(-0.1f, 0.3f, -1.1f), fov = 44f },
            // R130: the king's guard takes every piece's attack and answers it.
            new Shot { run = "king-queen", title = "킹 · 왕의 반격 — 퀸 꼬치 베기를 막음", note = "F → 킹 둘레에 3층 방패벽(위는 열림) + 금색 네모 조각이 둘레를 돎 (R133) → 퀸을 막아 방패에 물결 → 한 바퀴 반격, 방패·조각이 바깥으로 터짐",
                eye = new Vector3(-0.8f, 2.6f, -5.4f), look = new Vector3(-0.4f, 0.6f, 0f), fov = 50f },
            new Shot { run = "king-bishop", title = "킹 · 왕의 반격 — 비숍 관통 핀의 손을 잘라냄", note = "발목을 잡으러 온 손 두 개를 칼로 잘라냄, 방패 아래쪽에 물결 (묶임·감속 없음) → 한 바퀴 반격",
                eye = new Vector3(-1.4f, 2.6f, -5.6f), look = new Vector3(-1.2f, 0.5f, 0f), fov = 52f },
            new Shot { run = "king-rook", title = "킹 · 왕의 반격 — 룩 충격파는 못 막음 (R132)", note = "룩 F는 막지 못함: 충격파가 방패를 깨뜨리고 킹도 다른 기물처럼 띄워 밀어냄",
                eye = new Vector3(-0.8f, 2.6f, -5.4f), look = new Vector3(0.2f, 0.6f, 0f), fov = 50f },
            new Shot { run = "king-knight", title = "킹 · 왕의 반격 — 나이트 포크 강하를 받아침 (R130)", note = "내리꽂는 나이트를 받아쳐 튕겨 냄 → 한 바퀴 반격",
                eye = new Vector3(-0.8f, 2.8f, -5.6f), look = new Vector3(0.2f, 1.0f, 0f), fov = 52f },
            new Shot { run = "king-edge-queen", title = "킹 · 왕의 반격 — 체크메이트 일섬을 막음 (R130)", note = "순간이동해 벤 퀸을 막아 퀸이 금빛 꼬리를 끌며 날아감 → 한 바퀴 반격",
                eye = new Vector3(3.4f, 2.8f, -5.6f), look = new Vector3(4.6f, 0.6f, 0f), fov = 52f },
            new Shot { run = "king-edge-knight", title = "킹 · 왕의 반격 — 벼랑 끝 역전 뒷발차기를 막음 (R130)", note = "공중제비로 넘어와 찬 나이트를 막아 튕겨 냄 → 한 바퀴 반격",
                eye = new Vector3(4.8f, 2.6f, -5.6f), look = new Vector3(4.6f, 0.7f, 0f), fov = 52f },
            new Shot { run = "queen", title = "퀸 · 꼬치 베기", note = "줄 예고 0.4초 → 퀸이 줄을 따라 돌진하며 지나가는 적을 벰 (첫째 3.0 m · 둘째 2.1 m, 앞·바깥으로) → 줄 끝에서 멈춤",
                eye = new Vector3(1.1f, 5.5f, -5.6f), look = new Vector3(3.6f, 0f, 0.5f), fov = 46f },
            new Shot { run = "queen-fall", title = "퀸 · 꼬치 베기 (거리를 잘못 재면)", note = "가장자리 밖까지 겨누면 빨간 칸이 보임 → 그대로 달려 나가 장 밖으로 떨어짐",
                eye = new Vector3(2.2f, 3.2f, -4.6f), look = new Vector3(6.4f, -0.4f, 1.2f), fov = 50f },
            new Shot { run = "rook", title = "룩 · 열린 파일 포격", note = "칼을 들면 통로가 갈라짐 0.5초 → 내려치면 칸마다 체스 말 모양 돌탑이 솟아(순서는 매번 무작위) 적을 띄워 밀어냄 (가까이 2.6 m · 멀리 1.6 m)",
                eye = new Vector3(-6.0f, 4.4f, -7.5f), look = new Vector3(1.2f, 0.2f, -1.9f), fov = 44f },
            new Shot { run = "bishop", title = "비숍 · 관통 핀", note = "손 두 개가 대각선으로 뻗어 두 발목을 잡음 → 묶임 0.8초 + 감속 → 아군이 와서 칼 한 번에 장외",
                eye = new Vector3(8.6f, 2.0f, -2.0f), look = new Vector3(5.2f, 0.15f, 0.6f), fov = 46f },
            new Shot { run = "bishop-mid", title = "비숍 · 관통 핀 — 에너지 구슬이 빨려 듦 (R132)", note = "원 둘레에 같은 간격·같은 크기의 보라 구슬 8개와 빛 가닥 → 손이 발목을 잡는 순간 구슬이 가닥을 끌며 적에게 모여 터지고, 묶인 동안 작은 구슬이 발목을 돎",
                eye = new Vector3(-1.0f, 3.0f, -5.2f), look = new Vector3(-0.6f, 0.3f, -0.3f), fov = 56f },
            new Shot { run = "bishop-miss", title = "비숍 · 관통 핀 (빗나감)", note = "점에 적이 없으면 손이 바닥을 치고 돌아옴 · 구슬은 원 가운데로 모여 터짐 (R132)",
                eye = new Vector3(-1.2f, 3.2f, -4.6f), look = new Vector3(-0.6f, 0.3f, 0.8f), fov = 58f },
            new Shot { run = "respawn", title = "시험 씬 — 장외 뒤 바로 부활 (R132)", note = "이 브랜치 시험 씬만 부활 시간 0 (경기 씬은 3초 그대로)",
                eye = new Vector3(1.5f, 5.2f, -7.4f), look = new Vector3(4.2f, -0.6f, 1.6f), fov = 60f },
            new Shot { run = "knight", title = "나이트 · 포크 강하", note = "내리꽂을 칸과 L자 여덟 칸이 같이 차오름 (적이 선 칸은 금색, R133) → 높이 솟아 꼭대기에서 L자가 그려짐 → 내리꽂으면 L자 칸의 적이 한꺼번에 (포크)",
                eye = new Vector3(-2.6f, 4.6f, -8.4f), look = new Vector3(3.4f, 1.5f, 0f), fov = 50f },
            // The edge skills (R103, E).
            new Shot { run = "edge-king", title = "킹 · 왕의 귀환 (E)", note = "밀려 떨어지는 0.6초 안에 E → 칼을 가장자리에 박고 0.4초 매달림 → 칼을 뽑으며 힘차게 뛰어올라 쿵 착지, 반경 2 m 적을 밀어냄",
                eye = new Vector3(10.6f, 2.3f, -4.6f), look = new Vector3(6.3f, 0.5f, 0.1f), fov = 50f },
            new Shot { run = "edge-king-cut", title = "킹 · 왕의 귀환 (박힌 칼을 베면)", note = "매달린 동안 적이 박힌 칼을 베면 그대로 떨어짐",
                eye = new Vector3(9.6f, 1.2f, -3.3f), look = new Vector3(6.6f, -0.3f, 0.1f), fov = 46f },
            new Shot { run = "edge-queen", title = "퀸 · 체크메이트 일섬 (E)", note = "가장자리 구역의 적이 5 m 안 → 금색 선 0.5초 → 순식간에 다가가 한 번 베어 바깥 위로 날려 보냄",
                eye = new Vector3(2.2f, 4.0f, -6.2f), look = new Vector3(5.2f, 0.3f, 0.3f), fov = 50f },
            new Shot { run = "edge-queen-step", title = "퀸 · 체크메이트 일섬 (안쪽으로 피함)", note = "금색 선이 보이는 동안 적이 가장자리 구역 밖으로 들어오면 취소 · 쿨타임 반",
                eye = new Vector3(2.2f, 4.0f, -6.2f), look = new Vector3(4.6f, 0.3f, 0.3f), fov = 50f },
<<<<<<< HEAD
            new Shot { run = "edge-queen-jump", title = "퀸 · 체크메이트 일섬 (점프로 피함)", note = "베는 순간 적이 공중에 있으면 칼이 아래로 지나감",
                eye = new Vector3(2.2f, 4.0f, -6.2f), look = new Vector3(5.2f, 0.3f, 0.3f), fov = 50f },
            new Shot { run = "edge-rook", title = "룩 · 성벽 붕괴 (E)", note = "가장자리를 내려쳐 3 × 2 m에 0.8초 금 → 무너져 위의 기물이 모두 떨어짐(룩은 걸어 나옴) → 5초 뒤 바닥이 다시 솟음",
                eye = new Vector3(10.4f, 2.3f, -3.6f), look = new Vector3(5.9f, -0.5f, -0.3f), fov = 50f },
            new Shot { run = "edge-bishop", title = "비숍 · 대각선 미끄럼 (E, R236)", note = "가장자리에서 E → 안쪽 대각선 2칸이 은색 (마우스 쪽이 진하게) → 좌클릭 = 그 길로 미끄러져 감 · 길 위 적은 옆으로 밀림",
                eye = new Vector3(9.5f, 4.5f, -3.5f), look = new Vector3(4.8f, 0f, 2.4f), fov = 50f },
            new Shot { run = "edge-bishop-other", title = "비숍 · 대각선 미끄럼 (다른 쪽 대각선)", note = "마우스를 돌리면 진한 대각선이 바뀜",
                eye = new Vector3(9.5f, 4.5f, 4.5f), look = new Vector3(4.8f, 0f, -1.0f), fov = 50f },
            new Shot { run = "edge-bishop-cancel", title = "비숍 · 대각선 미끄럼 (우클릭 취소)", note = "고르는 동안 우클릭 또는 E 한 번 더 = 취소 · 쿨타임 안 돎",
=======
            new Shot { run = "edge-queen-jump", title = "퀸 · 체크메이트 일섬 (점프해도 맞음, R650)", note = "베는 순간 적이 공중에 있어도 베여 날아감",
                eye = new Vector3(2.2f, 4.0f, -6.2f), look = new Vector3(5.2f, 0.3f, 0.3f), fov = 50f },
            new Shot { run = "edge-rook", title = "룩 · 성벽 붕괴 (E)", note = "가장자리를 내려쳐 3 × 2 m에 0.8초 금 → 무너져 위의 기물이 모두 떨어짐(룩은 걸어 나옴) → 5초 뒤 바닥이 다시 솟음",
                eye = new Vector3(10.4f, 2.3f, -3.6f), look = new Vector3(5.9f, -0.5f, -0.3f), fov = 50f },
            new Shot { run = "edge-bishop", title = "비숍 · 대각선 미끄럼 (E, R236)", note = "가장자리에서 E → 안쪽 대각선 2칸이 은색 (마우스 쪽이 진하게) → E 한 번 더 = 그 길로 미끄러져 감 · 길 위 적은 옆으로 밀림",
                eye = new Vector3(9.5f, 4.5f, -3.5f), look = new Vector3(4.8f, 0f, 2.4f), fov = 50f },
            new Shot { run = "edge-bishop-other", title = "비숍 · 대각선 미끄럼 (다른 쪽 대각선)", note = "마우스를 돌리면 진한 대각선이 바뀜",
                eye = new Vector3(9.5f, 4.5f, 4.5f), look = new Vector3(4.8f, 0f, -1.0f), fov = 50f },
            new Shot { run = "edge-bishop-cancel", title = "비숍 · 대각선 미끄럼 (우클릭 취소)", note = "고르는 동안 좌클릭 또는 우클릭 = 취소 · 쿨타임 안 돎",
>>>>>>> main
                eye = new Vector3(9.5f, 4.5f, -3.5f), look = new Vector3(4.8f, 0f, 2.4f), fov = 50f },
            new Shot { run = "edge-knight", title = "나이트 · 벼랑 끝 역전 (E)", note = "가장자리를 등지고 앞 3 m 적 → 0.35초 웅크림 → 벼랑 밖으로 뛰어 공중제비로 적을 넘어 착지 → 뒷발차기로 벼랑 쪽으로",
                eye = new Vector3(5.0f, 1.9f, -5.0f), look = new Vector3(5.0f, 0.6f, 0.0f), fov = 52f },
            new Shot { run = "edge-knight-back", title = "나이트 · 벼랑 끝 역전 (물러나 피함)", note = "웅크리는 동안 적이 3 m 밖으로 물러나면 취소 · 쿨타임 반",
                eye = new Vector3(5.0f, 1.9f, -5.0f), look = new Vector3(4.5f, 0.4f, 0.0f), fov = 52f },
        };

        SwordFightSkillBed bed;
        Camera cam;
        RenderTexture rt;
        Texture2D frame;
        Font font;
        PawnRushSkillFx.Text3D title, note, key;
        Transform banner, keyStrip;
        int keySerial;
        float keyLeft, depth = 1f, titleFit = 1f, noteFit = 1f, keyFit = 1f;
        Vector3 eye, look;
        string stills;
        int width, height;
        static GameObject rig;

        /// <summary>Film every shot (or only those whose run starts with <paramref name="only"/>) into <paramref name="path"/>
        /// and, if <paramref name="slow"/>, the same name + "_slow".</summary>
        public static string Run(string path, int width = 1280, int height = 720, int fps = 60, string only = null, bool slow = true)
        {
            var bed = FindFirstObjectByType<SwordFightSkillBed>();
            if (bed == null) return "no SwordFightSkillBed (open SwordFight_SkillTest and press Play)";
            var film = bed.GetComponent<SwordFightSkillFilm>();
            if (film == null) film = bed.gameObject.AddComponent<SwordFightSkillFilm>();
            film.bed = bed;
            film.StopAllCoroutines();
            if (rig != null) Destroy(rig);
            rig = null;
            Rolling = false;
            film.StartCoroutine(film.Main(path, width, height, fps, only, slow));
            return Status = "starting";
        }

        /// <summary>One picture from a camera into a .jpg (to try a shot's framing).</summary>
        public static string Snap(string path, Vector3 eye, Vector3 look, float fov = 44f, int width = 960, int height = 540)
        {
            var go = new GameObject("Sword Fight snap camera");
            var c = go.AddComponent<Camera>();
            var bed = FindFirstObjectByType<SwordFightSkillBed>();
            if (bed != null && bed.Game.CameraRig != null) c.CopyFrom(bed.Game.CameraRig.Cam);
            c.rect = new Rect(0f, 0f, 1f, 1f);
            c.enabled = false;
            c.fieldOfView = fov;
            c.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));
            var target = new RenderTexture(width, height, 24) { antiAliasing = 4 };
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            c.targetTexture = target;
            c.Render();
            c.targetTexture = null;
            RenderTexture.active = target;
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
            File.WriteAllBytes(path, tex.EncodeToJPG(88));
            DestroyImmediate(go);
            DestroyImmediate(target);
            DestroyImmediate(tex);
            return path;
        }

        IEnumerator Main(string path, int w, int h, int fps, string only, bool slowToo)
        {
            width = w;
            height = h;
            var go = new GameObject("Sword Fight skill film camera");
            rig = go;
            cam = go.AddComponent<Camera>();
            if (bed.Game.CameraRig != null) cam.CopyFrom(bed.Game.CameraRig.Cam);
            cam.rect = new Rect(0f, 0f, 1f, 1f);
            cam.enabled = false;
            rt = new RenderTexture(w, h, 24) { antiAliasing = 4 };
            frame = new Texture2D(w, h, TextureFormat.RGBA32, false);
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Segoe UI", "Arial" }, 64);
            title = new PawnRushSkillFx.Text3D(go.transform, font, " ", Color.white, TitleSize);
            note = new PawnRushSkillFx.Text3D(go.transform, font, " ", new Color(1f, 0.9f, 0.6f), NoteSize);
            key = new PawnRushSkillFx.Text3D(go.transform, font, " ", Color.white, KeySize);
            banner = Banner(go.transform, 0.345f);
            keyStrip = Banner(go.transform, -0.335f, 0.5f);
            keyStrip.gameObject.SetActive(false);

            SwordFightSkillFx.ViewOverride = cam;
            bed.Game.SetMenu(true);   // the match reads no keys or mouse while the film runs
            Time.captureFramerate = fps;
            LabCamera.GameTimeClock = true;
            Index.Clear();
            foreach (bool slow in slowToo ? new[] { false, true } : new[] { false })
            {
                string file = slow ? Path.Combine(Path.GetDirectoryName(path) ?? ".", Path.GetFileNameWithoutExtension(path) + "_slow.mp4") : path;
                stills = Path.Combine(Path.GetDirectoryName(file) ?? ".", Path.GetFileNameWithoutExtension(file) + "_stills");
                Directory.CreateDirectory(stills);
                Frames = 0;
                Began?.Invoke(file, w, h, fps);
                foreach (var shot in Shots)
                {
                    // "f" = the F skills only (every shot but the edge ones), "a,b,c" = those runs (R132), else a prefix of the runs.
                    if (only == "f" ? shot.run.StartsWith("edge")
                        : !string.IsNullOrEmpty(only) && (only.Contains(",") ? System.Array.IndexOf(only.Split(','), shot.run) < 0 : !shot.run.StartsWith(only))) continue;
                    Status = $"filming {shot.run}{(slow ? " (slow)" : "")}";
                    eye = shot.eye;
                    look = shot.look;
                    cam.fieldOfView = shot.fov;
                    depth = Mathf.Tan(22f * Mathf.Deg2Rad) / Mathf.Tan(shot.fov * 0.5f * Mathf.Deg2Rad);
                    banner.localPosition = new Vector3(0f, 0.345f, 1.05f * depth);
                    keyStrip.localPosition = new Vector3(0f, -0.335f, 1.05f * depth);
                    SetCaption(shot.title, slow ? $"느리게 ×{SlowScale:0.0#} · {shot.note}" : shot.note);
                    Time.timeScale = 1f;
                    SwordFightSkillProbe.Run(shot.run);
                    yield return null;
                    while (!SwordFightSkillProbe.Staged && !Done) yield return null;
                    if (slow) Time.timeScale = SlowScale;
                    Index.Add($"{(slow ? "slow" : "full")} {shot.run} from frame {Frames}");
                    keySerial = SwordFightSkillProbe.HintSerial;
                    Rolling = true;
                    while (!Done) yield return null;
                    Rolling = false;
                    Time.timeScale = 1f;
                }
                Ended?.Invoke();
            }
            bed.Game.SetMenu(false);
            Time.captureFramerate = 0;
            Time.timeScale = 1f;
            LabCamera.GameTimeClock = false;
            SwordFightSkillFx.ViewOverride = null;
            Destroy(go);
            rig = null;
            Destroy(rt);
            Destroy(frame);
            Status = $"done {Frames} frames → {path}";
        }

        static bool Done => SwordFightSkillProbe.Status.StartsWith("done");

        void SetCaption(string a, string b)
        {
            title.Destroy();
            note.Destroy();
            title = new PawnRushSkillFx.Text3D(cam.transform, font, a, Color.white, TitleSize);
            note = new PawnRushSkillFx.Text3D(cam.transform, font, b, new Color(1f, 0.9f, 0.6f), NoteSize);
            titleFit = Fit(a, TitleSize);
            noteFit = Fit(b, NoteSize);
        }

        const float TitleSize = 0.05f, NoteSize = 0.028f, KeySize = 0.046f;

        float Fit(string text, float size)
        {
            font.RequestCharactersInTexture(text, 64, FontStyle.Bold);
            float px = 0f;
            foreach (char c in text)
                if (font.GetCharacterInfo(c, out var info, 64, FontStyle.Bold)) px += info.advance;
            float wide = px * size / 64f, room = 2f * Mathf.Tan(22f * Mathf.Deg2Rad) * width / height * 0.92f;
            return wide > room ? room / wide : 1f;
        }

        static Transform Banner(Transform parent, float y, float width = 2f)
        {
            var mesh = new Mesh
            {
                vertices = new[] { new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f), new Vector3(0.5f, 0.5f, 0f), new Vector3(-0.5f, 0.5f, 0f) },
                colors = new[] { Color.white, Color.white, Color.white, Color.white },
                triangles = new[] { 0, 2, 1, 0, 3, 2 },
            };
            var go = new GameObject("Caption strip");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, y, 1.05f);
            go.transform.localScale = new Vector3(width, y > 0f ? 0.15f : 0.085f, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = new Material(Shader.Find("Sprites/Default")) { color = new Color(0.05f, 0.08f, 0.19f, 0.72f) };
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        void LateUpdate()
        {
            if (cam == null) return;
            if (Rolling)
            {
                // The effects zoom the view in and out (the edge skills hold it pulled in): keep the captions where they are
                // on the screen.
                depth = Mathf.Tan(22f * Mathf.Deg2Rad) / Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
                banner.localPosition = new Vector3(0f, 0.345f, 1.05f * depth);
                keyStrip.localPosition = new Vector3(0f, -0.335f, 1.05f * depth);
                title.Place(cam.transform.TransformPoint(new Vector3(0f, 0.37f, depth)), cam, titleFit, 1f);
                note.Place(cam.transform.TransformPoint(new Vector3(0f, 0.313f, depth)), cam, noteFit, 1f);
                ShowKey();
                cam.targetTexture = rt;
                cam.Render();
                cam.targetTexture = null;
                RenderTexture.active = rt;
                frame.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                frame.Apply();
                RenderTexture.active = null;
                Frame?.Invoke(frame);
                if (StillEvery > 0 && Frames % StillEvery == 0) File.WriteAllBytes(Path.Combine(stills, $"f_{Frames:D4}.jpg"), frame.EncodeToJPG(85));
                Frames++;
            }
            cam.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));
        }

        void ShowKey()
        {
            if (SwordFightSkillProbe.HintSerial != keySerial)
            {
                keySerial = SwordFightSkillProbe.HintSerial;
                key.Destroy();
                string hint = $"[ {SwordFightSkillProbe.Hint} ]";
                key = new PawnRushSkillFx.Text3D(cam.transform, font, hint, new Color(1f, 0.85f, 0.3f), KeySize);
                keyFit = Fit(hint, KeySize);
                keyLeft = 1.1f;
            }
            keyLeft -= Time.captureDeltaTime > 0f ? Time.captureDeltaTime : Time.unscaledDeltaTime;
            bool on = keyLeft > 0f;
            keyStrip.gameObject.SetActive(on);
            key.Place(cam.transform.TransformPoint(new Vector3(0f, -0.335f, depth)), cam, on ? keyFit : 0.001f, Mathf.Clamp01(keyLeft / 0.3f));
        }

        void OnDestroy()
        {
            Rolling = false;
            if (rig != null) Destroy(rig);
            rig = null;
            if (Time.captureFramerate != 0) Time.captureFramerate = 0;
            LabCamera.GameTimeClock = false;
            if (SwordFightSkillFx.ViewOverride == cam) SwordFightSkillFx.ViewOverride = null;
        }
    }
}
