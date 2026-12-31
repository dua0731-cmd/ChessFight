using System;
using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// R1251: what the prayer does to this PC's screen. The bishop's own: his view goes up into the sky over the enemy he is
    /// choosing (his body stays behind, helpless) and stays to see it happen; what he laid down shows him who walked into it, in a
    /// small window in the corner. An enemy's: where a bishop is praying.
    /// </summary>
    public sealed class PrayerSky : MonoBehaviour
    {
        public Func<RagdollPawn> Viewer;
        public Func<PawnRushSkillParams> Params;
        public static PrayerSky Current { get; private set; }

        static readonly RaycastHit[] hits = new RaycastHit[24];
        Vector3 over;
        bool overKnown;
        Camera peek;
        RenderTexture peekPicture;
        RagdollPawn peekWho;
        Vector3 peekAt, peekFrom;
        float peekLeft, peekAge;
        string peekWord;

        void OnEnable()
        {
            Current = this;
            OrbitCamera.Overlook = Overlook;
            RagdollPawn.SkillFx += OnFx;
        }

        void OnDisable()
        {
            if (Current == this) Current = null;
            if (OrbitCamera.Overlook == Overlook) OrbitCamera.Overlook = null;
            RagdollPawn.SkillFx -= OnFx;
            PeekOff();
            if (peekPicture != null) { peekPicture.Release(); Destroy(peekPicture); }
            peekPicture = null;
        }

        /// <summary>A result he watches from the sky (chosen there, sent by itself, steered there).</summary>
        public static bool FromSky(int id) => id == PawnRushSkillIds.OwnPawns || id == PawnRushSkillIds.SinWeight
            || id == PawnRushSkillIds.FatePin || id == PawnRushSkillIds.BackBell || id == PawnRushSkillIds.SaintFinger || id == PawnRushSkillIds.Skewer
            || id == PawnRushSkillIds.Greed || id == PawnRushSkillIds.ChurchGate || id == PawnRushSkillIds.BitingSkull || id == PawnRushSkillIds.GreatBell
            || id == PawnRushSkillIds.Genesis || id == PawnRushSkillIds.Choir || id == PawnRushSkillIds.Stake || id == PawnRushSkillIds.Ban;

        /// <summary>The piece this PC plays is up there now.</summary>
        public static bool Up(RagdollPawn p) => p != null && FromSky(p.PrayerInUse) && (p.PlanPhaseNow == PlanPhase.Aim || p.PlanPhaseNow == PlanPhase.Active);

        (Vector3 at, Quaternion look)? Overlook(Transform body, float yaw)
        {
            var me = Viewer?.Invoke();
            if (!Up(me) || !body.IsChildOf(me.transform)) { overKnown = false; return null; }
            var n = (Params?.Invoke() ?? me.PawnRushSkills)?.pray;
            if (n == null) return null;
            bool bell = me.PrayerInUse == PawnRushSkillIds.GreatBell, light = me.PrayerInUse == PawnRushSkillIds.Genesis;
            // One to be set down (dy 2026-12-31 06:19): from high behind the foremost enemy, he and the place ahead of him both in the picture.
            bool placing = RagdollPawn.Placed(me.PrayerInUse) && me.PlanPhaseNow == PlanPhase.Aim, placed = !bell && RagdollPawn.Placed(me.PrayerInUse);
            Vector3 want = placing && me.PlanTarget != null && me.PlanTarget.bodies != null ? Vector3.Lerp(me.PlanTarget.FeetPoint, me.PlanPoint, 0.6f) : me.PlanPoint;
            // From one enemy to the next in a glide.
            over = overKnown ? Vector3.Lerp(over, want, 1f - Mathf.Exp(-n.skyTurn * Time.unscaledDeltaTime)) : want;
            overKnown = true;
            // What comes down on one enemy by itself is watched from near by: his face is the fun of it.
            bool one = me.PrayerInUse == PawnRushSkillIds.Greed || me.PrayerInUse == PawnRushSkillIds.Stake || me.PrayerInUse == PawnRushSkillIds.Ban;
            float high = n.skyHigh * (light ? 1.5f : placing ? 1.55f : bell ? 1.25f : placed ? 1.15f : one ? 0.55f : 1f), back = n.skyBack * (light ? 2.3f : placing ? 2f : bell ? 1.35f : placed ? 1.6f : 1f);   // (the light: the whole team in it)
            // The bell is seen from behind as it rolls, however he turns the mouse; an enemy the way he looks.
            // (While he moves the place with the mouse the view keeps to the way of the race.)
            bool along = (bell || placing || placed) && me.PlanDir.sqrMagnitude > 0.1f;
            float turn = along ? Quaternion.LookRotation(me.PlanDir).eulerAngles.y : yaw;
            if (along) bellTurn = Mathf.SmoothDampAngle(bellTurn, turn, ref bellTurning, 0.5f);
            else bellTurn = turn;
            Vector3 focus = over + Vector3.up * 0.8f, off = Quaternion.Euler(0f, bellTurn, 0f) * new Vector3(0f, high, -back);
            float reach = off.magnitude, free = reach;
            // Under a roof: as high as there is room.
            int count = Physics.SphereCastNonAlloc(focus, 0.3f, off / reach, hits, reach, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var h = hits[i];
                if (h.distance <= 0f || RagdollPawn.ColliderOwner.ContainsKey(h.collider)) continue;
                if (h.rigidbody != null && !h.rigidbody.isKinematic) continue;
                free = Mathf.Min(free, h.distance);
            }
            room = Mathf.Lerp(room <= 0f ? free : room, free, 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime));
            Vector3 eye = focus + off / reach * Mathf.Max(2.6f, Mathf.Min(room, free + 0.6f));
            return (eye, Quaternion.LookRotation(focus - eye, Vector3.up));
        }

        float bellTurn, bellTurning, room;

        // ---------------------------------------------------------------- the corner window

        void OnFx(SkillFxEvent e)
        {
            if (e.kind != SkillFxKind.Prayer || e.count != RagdollPawn.PrayHit || e.by == null || e.by != Viewer?.Invoke() || e.target == null) return;
            int id = Mathf.RoundToInt(e.size), extra = Mathf.RoundToInt(e.normal.x);
            string word = null;
            switch (id)
            {
                case PawnRushSkillIds.HandBell:
                case PawnRushSkillIds.Confession:
                case PawnRushSkillIds.TitheWalk:
                case PawnRushSkillIds.Reliquary: return;   // (right beside him)
                case PawnRushSkillIds.Doves: word = extra == 0 && peekLeft <= 0.6f ? "비둘기 떼 명중!" : null; break;
                case PawnRushSkillIds.GreatBell: word = extra == 2 ? "대종에 치였다!" : null; break;
                case PawnRushSkillIds.Stake: word = extra == 1 ? "화르륵!" : extra == 2 ? "옮겨붙었다!" : null; break;
                case PawnRushSkillIds.Ban: word = extra == 3 ? "파문!" : extra == 4 ? "같은 편도 튕겨 낸다!" : null; break;
                case PawnRushSkillIds.HolyOil: word = "성유에 미끄러졌다!"; break;
                case PawnRushSkillIds.LastCandles: word = extra == 0 ? "세 번째 촛불!" : extra == 2 ? "첫 번째 촛불 펑!" : "두 번째 촛불 펑!"; break;
                case PawnRushSkillIds.Flock: word = extra >= 8 ? null : "양에게 튕겼다!"; break;
                case PawnRushSkillIds.HeavenKey: word = extra == 0 ? "바닥으로 빠졌다!" : null; break;
                case PawnRushSkillIds.FakeHeaven: word = extra == 0 ? "천국문에 속았다!" : "하늘에서 추락!"; break;
                case PawnRushSkillIds.Organ: word = "건반을 밟았다!"; break;
                case PawnRushSkillIds.Choir: word = extra > 1 ? $"합창 {extra}명!" : "같이 노래하는 중!"; break;
                case PawnRushSkillIds.Greed: word = extra == 0 ? "욕심의 벌!" : null; break;
                case PawnRushSkillIds.Congrats: word = extra >= 10 ? $"{extra - 10}등 도착!" : "떨어졌다!"; break;
                case PawnRushSkillIds.BackBell: word = "종에 갇혔다!"; break;
                case PawnRushSkillIds.Skewer: word = extra >= 20 ? "튕겨 나갔다!" : null; break;
                case PawnRushSkillIds.FatePin: word = "핀! 날아갔다!"; break;
                case PawnRushSkillIds.Genesis: word = extra == 21 ? "제네시스!" : null; break;
            }
            if (word == null) return;
            // Near enough to see for himself: no window.
            var cam = Camera.main;
            bool up = Up(e.by);
            if (cam != null && !(up && id == PawnRushSkillIds.Genesis))
            {
                Vector3 v = cam.WorldToViewportPoint(e.target.bodies[0].transform.position);
                if (v.z > 0f && v.z < (up ? 15f : 11f) && v.x > 0.1f && v.x < 0.9f && v.y > 0.1f && v.y < 0.9f) return;
            }
            Peek(e.target, word, id == PawnRushSkillIds.Greed ? 7f : id == PawnRushSkillIds.Choir || id == PawnRushSkillIds.Congrats ? 3.8f : 3f);
        }

        public void Peek(RagdollPawn who, string word, float seconds)
        {
            peekWord = word;
            if (peekWho != who || peekLeft <= 0f)
            {
                peekWho = who;
                peekAge = 0f;
                Vector3 f = who.Facing;
                peekAt = who.bodies[0].transform.position;
                peekFrom = Quaternion.Euler(0f, 28f, 0f) * f * 3.3f + Vector3.up * 1.7f;
            }
            peekLeft = seconds;
            if (peekPicture == null) peekPicture = new RenderTexture(640, 400, 24) { name = "Prayer peek" };
            if (peek == null)
            {
                var go = new GameObject("Prayer peek");
                go.transform.SetParent(transform, false);
                peek = go.AddComponent<Camera>();
                var main = Camera.main;
                if (main != null) peek.CopyFrom(main);
                peek.targetTexture = peekPicture;
                peek.rect = new Rect(0f, 0f, 1f, 1f);
                peek.fieldOfView = 50f;
                peek.nearClipPlane = 0.1f;
                peek.depth = -5f;
                peek.allowMSAA = false;
                var data = peek.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = false;
                data.renderShadows = true;
            }
            peek.enabled = true;
        }

        void PeekOff()
        {
            peekLeft = 0f;
            peekWho = null;
            if (peek != null) Destroy(peek.gameObject);
            peek = null;
        }

        void LateUpdate()
        {
            if (peek == null) return;
            float dt = Time.unscaledDeltaTime;
            peekLeft -= dt;
            peekAge += dt;
            if (peekLeft <= 0f || peekWho == null) { PeekOff(); return; }
            Vector3 at = peekWho.bodies[0].transform.position;
            peekAt = (at - peekAt).sqrMagnitude > 64f ? at : Vector3.Lerp(peekAt, at, 1f - Mathf.Exp(-9f * dt));
            Vector3 focus = peekAt + Vector3.up * 0.35f, off = peekFrom;
            float free = off.magnitude;
            int count = Physics.SphereCastNonAlloc(focus, 0.2f, off.normalized, hits, free, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var h = hits[i];
                if (h.distance <= 0f || RagdollPawn.ColliderOwner.ContainsKey(h.collider) || (h.rigidbody != null && !h.rigidbody.isKinematic)) continue;
                free = Mathf.Min(free, h.distance);
            }
            Vector3 eye = focus + off.normalized * Mathf.Max(1.2f, free);
            peek.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus - eye, Vector3.up));
        }

        // ---------------------------------------------------------------- written on the screen

        static readonly Color Gold = HudGlass.Hex(0xFFD23F), Paper = HudGlass.Hex(0xFBF3E2), Red = HudGlass.Hex(0xFF5A3C);

        void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            var me = Viewer?.Invoke();
            float s = HudGlass.Scale;
            if (me != null)
            {
                Praying(me, s);
                Sky(me, s);
                Enemies(me, s);
                Worn(me, s);
                Coins(me, s);
            }
            Corner(s);
        }

        void Plate(Rect r, float s, Color line)
        {
            HudGlass.Shadow(r, s);
            HudGlass.Round(r, HudGlass.Glass, 9f * s);
            HudGlass.Round(new Rect(r.x, r.yMax - 3f * s, r.width, 3f * s), line, 1.5f * s);
        }

        void Praying(RagdollPawn me, float s)
        {
            if (!me.Praying && !me.PrayerLaying) return;
            var n = (Params?.Invoke() ?? me.PawnRushSkills)?.pray;
            if (n == null) return;
            if (me.PrayerLaying)
            {
                float lw = 190f * s, lh = 14f * s, lx = (Screen.width - lw) * 0.5f, ly = Screen.height * 0.71f;
                HudGlass.Shadow(new Rect(lx, ly, lw, lh), s);
                HudGlass.Round(new Rect(lx, ly, lw, lh), HudGlass.Glass, lh * 0.5f);
                HudGlass.Round(new Rect(lx + 2f * s, ly + 2f * s, Mathf.Max(lh - 4f * s, (lw - 4f * s) * Mathf.Clamp01(me.PlanTime / Mathf.Max(0.1f, n.lay))), lh - 4f * s), Paper, lh * 0.5f);
                HudGlass.Text(new Rect(lx - 80f * s, ly + lh + 4f * s, lw + 160f * s, 22f * s), "누르고 있으면 기도할 자리를 차립니다", HudGlass.Body, 14f * s, Paper, TextAnchor.MiddleCenter, true, 1f);
                return;
            }
            float t = me.PrayedFor, w = 420f * s, h = 16f * s, x = (Screen.width - w) * 0.5f, y = Screen.height * 0.71f;
            var bar = new Rect(x, y, w, h);
            HudGlass.Shadow(bar, s);
            HudGlass.Round(bar, HudGlass.Glass, h * 0.5f);
            int step = me.PrayedStep;
            Color[] tone = { HudGlass.Hex(0xBFB3A0), Paper, HudGlass.Hex(0xC79BFF), Gold };
            float full = Mathf.Max(0.1f, n.three), k = Mathf.Clamp01(t / full);
            HudGlass.Round(new Rect(x + 2f * s, y + 2f * s, Mathf.Max(h - 4f * s, (w - 4f * s) * k), h - 4f * s), tone[step], h * 0.5f);
            foreach (var (at, name, i) in new[] { (n.one, "1단계", 1), (n.two, "2단계", 2), (n.three, "3단계", 3) })
            {
                float px = x + w * Mathf.Clamp01(at / full);
                HudGlass.Round(new Rect(px - 1.5f * s, y - 4f * s, 3f * s, h + 8f * s), step >= i ? tone[i] : HudGlass.Alpha(Paper, 0.45f), 1f * s);
                HudGlass.Text(new Rect(px - 40f * s, y - 24f * s, 80f * s, 18f * s), name, HudGlass.Body, 13f * s, step >= i ? tone[i] : HudGlass.Alpha(Paper, 0.6f), TextAnchor.MiddleCenter, true, 1f);
            }
            float next = (step == 0 ? n.one : step == 1 ? n.two : n.three) - t;
            string key = PawnRushCourseSkills.CourseKey(Mathf.Max(0, me.ActiveSlot));
            string line = step == 0 ? $"기도하는 중…  1단계까지 {Mathf.CeilToInt(Mathf.Max(0f, next))}초"
                : $"{step}단계!  {key}  마치고 고르기     {step + 1}단계까지 {Mathf.CeilToInt(Mathf.Max(0f, next))}초";
            HudGlass.Text(new Rect(x - 60f * s, y + h + 4f * s, w + 120f * s, 22f * s), line, HudGlass.Body, 15f * s, Paper, TextAnchor.MiddleCenter, true, 1f);
        }

        void Sky(RagdollPawn me, float s)
        {
            int id = me.PrayerInUse;
            if (!FromSky(id)) return;
            var n = (Params?.Invoke() ?? me.PawnRushSkills)?.pray;
            if (n == null) return;
            bool aim = me.PlanPhaseNow == PlanPhase.Aim, bell = id == PawnRushSkillIds.GreatBell && !aim, place = aim && RagdollPawn.Placed(id);
            string name = PawnRushSkillBook.Name(id), who = me.PlanTarget != null ? me.PlanTarget.DisplayName : "";
            string line = bell ? "A · D  굴러가는 방향 바꾸기     클릭  돌아오기"
                : place ? "마우스 · WASD  자리 옮기기     클릭  떨어뜨리기     우클릭  취소"
                : !aim ? "클릭  돌아오기"
                : id == PawnRushSkillIds.SaintFinger && me.PlanNote == 1 ? "마우스로 달려갈 방향을 가리키고 클릭"
                : id == PawnRushSkillIds.Skewer ? "A · D  다른 적     마우스  날아갈 방향     클릭  던지기     우클릭  취소"
                : id == PawnRushSkillIds.FatePin && me.PlanNote == 1 ? "이을 적을 한 명 더 고르세요     A · D  다른 적     클릭  결정"
                : "A · D  다른 적     클릭  결정     우클릭  취소";
            float w = Mathf.Max(330f * s, HudGlass.Width(line, HudGlass.Body, 15f * s, true) + 44f * s), h = 74f * s;
            var r = new Rect((Screen.width - w) * 0.5f, Screen.height * 0.13f, w, h);
            Plate(r, s, Gold);
            HudGlass.Text(new Rect(r.x, r.y + 7f * s, r.width, 30f * s), who.Length > 0 && !bell ? $"{name}  →  {who}" : name, HudGlass.Display(name + who), 21f * s, Gold, TextAnchor.MiddleCenter, true, 1f);
            HudGlass.Text(new Rect(r.x, r.y + 38f * s, r.width, 24f * s), line, HudGlass.Body, 15f * s, Paper, TextAnchor.MiddleCenter, true, 1f);
            if (!aim) return;
            float k = Mathf.Clamp01(1f - me.PlanTime / Mathf.Max(0.1f, place ? n.placePick : n.skyPick));
            HudGlass.Round(new Rect(r.x, r.yMax - 4f * s, r.width * k, 4f * s), k < 0.34f ? Red : Gold, 2f * s);
        }

        /// <summary>Where a bishop of the other side is praying: over him, or at the edge of the screen his way.</summary>
        void Enemies(RagdollPawn me, float s)
        {
            var cam = Camera.main;
            if (cam == null) return;
            foreach (var p in RagdollPawn.All)
            {
                if (p == null || p == me || !p.Praying || p.Team == me.Team || p.bodies == null) continue;
                Vector3 at = p.bodies[(int)BodyId.Head].transform.position + Vector3.up * 1.1f, v = cam.WorldToScreenPoint(at);
                bool behind = v.z < 0f;
                var mid = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
                var to = new Vector2(v.x, Screen.height - v.y);
                if (behind) to = mid - (to - mid);
                float edge = 74f * s;
                bool off = behind || to.x < edge || to.x > Screen.width - edge || to.y < edge || to.y > Screen.height - edge;
                if (off)
                {
                    Vector2 d = (to - mid).sqrMagnitude > 1f ? (to - mid).normalized : Vector2.up;
                    float k = Mathf.Min((mid.x - edge) / Mathf.Max(0.001f, Mathf.Abs(d.x)), (mid.y - edge) / Mathf.Max(0.001f, Mathf.Abs(d.y)));
                    to = mid + d * k;
                }
                float beat = 1f + 0.1f * Mathf.Sin(Time.unscaledTime * 7f);
                Color[] tone = { Paper, Paper, HudGlass.Hex(0xC79BFF), Gold };
                HudGlass.Disc(to.x, to.y, 25f * s * beat, HudGlass.Alpha(Red, 0.35f));
                HudGlass.Disc(to.x, to.y, 21f * s, HudGlass.Glass);
                HudGlass.Image(new Rect(to.x - 14f * s, to.y - 14f * s, 28f * s, 28f * s), HudGlass.ChessIcon(PieceKind.Bishop, p.Team));
                float far = Vector3.Distance(me.bodies[0].transform.position, p.bodies[0].transform.position);
                int step = p.PrayedStep;
                HudGlass.Text(new Rect(to.x - 90f * s, to.y + 22f * s, 180f * s, 20f * s), step > 0 ? $"기도 {step}단계!  {far:0} m" : $"기도 중!  {far:0} m", HudGlass.Body, 14f * s, step > 0 ? tone[step] : Paper, TextAnchor.MiddleCenter, true, 1f);
            }
        }

        /// <summary>What is on this piece itself, and how to be rid of it.</summary>
        void Worn(RagdollPawn me, float s)
        {
            string word = null;
            float left = 0f;
            bool good = false;
            foreach (var t in PrayerThings.All)
            {
                if (t.owner != null && !t.Holds(me) && (t.id == PawnRushSkillIds.Genesis || t.id == PawnRushSkillIds.Tithe) && word == null)
                {
                    // On a whole team at once: its victims, and those who gain by it.
                    bool ours = t.owner == me || t.owner.Team == me.Team && me.Team != Teams.None;
                    if (ours && t.id != PawnRushSkillIds.Tithe) continue;
                    if (!ours && !Teams.AreEnemies(me.Team, t.owner.Team)) continue;
                    good = ours;
                    word = ours ? "십일조가 들어옵니다!  마음껏 달리세요" : t.id == PawnRushSkillIds.Tithe ? "십일조!  스태미나를 떼이고 있습니다"
                        : t.phase == 0 ? "하늘이 열립니다…" : "빛기둥이 다가옵니다!  이리저리 꺾어 뛰세요";
                    left = t.id == PawnRushSkillIds.Tithe ? t.Left : 0f;
                    continue;
                }
                if (!t.Holds(me)) continue;
                string w = t.id switch
                {
                    PawnRushSkillIds.Doves => t.phase == 1 ? "비둘기 떼!  다이빙하면 날아갑니다" : null,
                    PawnRushSkillIds.SaintSandals => t.phase == 1 ? "신발이 뒤로 걸어갑니다!  다이빙하면 벗겨집니다" : null,
                    PawnRushSkillIds.BitingSkull => t.phase == 1 ? "해골이 물었습니다!  다른 사람에게 부딪혀 넘기세요" : null,
                    PawnRushSkillIds.FatePin => t.phase == 1 ? "핀!  움직이면 상대가, 상대가 움직이면 내가 날아갑니다" : null,
                    PawnRushSkillIds.Greed => t.phase == 0 ? "욕심의 벌…  피할 수 없습니다" : null,
                    PawnRushSkillIds.OwnPawns => "꼬마 폰들이 막습니다!  밀치거나 다이빙하세요",
                    PawnRushSkillIds.Stake => t.phase == 2 ? "엉덩이에 불이 붙었습니다!  물에 들어가면 꺼집니다" : t.phase == 1 ? "화형!" : null,
                    PawnRushSkillIds.Ban => t.phase == 2 ? "파문당했습니다!  같은 편과 서로 튕겨 냅니다" : "파문 선고…",
                    PawnRushSkillIds.SinWeight => "발목에 쇠공이 달렸습니다",
                    PawnRushSkillIds.AngelFeather => "에취!  재채기가 멈추지 않습니다",
                    PawnRushSkillIds.Skewer => t.phase == 1 ? "한 덩어리로 묶였습니다!  같은 쪽으로 뛰세요" : null,
                    PawnRushSkillIds.HandBell => t.phase == 3 ? "종소리에 잠들었습니다…" : null,
                    PawnRushSkillIds.Choir => "같이 노래하는 중!",
                    PawnRushSkillIds.Confession => "신부님, 잘못했어요…",
                    PawnRushSkillIds.BackBell => t.phase == 1 ? "종에 갇혔습니다!" : null,
                    _ => null,
                };
                if (w == null) continue;
                word = w;
                good = false;
                left = t.Left;
            }
            if (word == null) return;
            if (left > 0.05f && left < 60f) word += $"   {Mathf.CeilToInt(left)}";
            float wide = HudGlass.Width(word, HudGlass.Body, 17f * s, true) + 40f * s;
            var r = new Rect((Screen.width - wide) * 0.5f, Screen.height * 0.22f, wide, 38f * s);
            Plate(r, s, good ? Gold : Red);
            HudGlass.Text(r, word, HudGlass.Body, 17f * s, good ? Gold : Paper, TextAnchor.MiddleCenter, true, 1f);
        }

        /// <summary>His coins over the skills' tiles: twelve places in a row, with the three wheels they can turn, and which one now.</summary>
        void Coins(RagdollPawn me, float s)
        {
            if (!me.TakesCoins) return;
            var n = (Params?.Invoke() ?? me.PawnRushSkills)?.pray;
            if (n == null || PawnRushSkillBar.SheetOpen) return;
            int have = me.PrayerCoins, wheel = n.WheelFor(have), most = Mathf.Max(1, n.coinMost);
            float d = 17f * s, gap = 4f * s, w = most * d + (most - 1) * gap + 26f * s, h = 66f * s;
            var r = new Rect(Screen.width - HudSkill.Side * HudGlass.Scale - w, Screen.height - (HudSkill.Foot + HudSkill.Whole) * HudGlass.Scale - 40f * s - h, w, h);
            Color[] tone = { Paper, HudGlass.Hex(0xE0935A), HudGlass.Hex(0xDCE4F0), Gold };
            Plate(r, s, wheel > 0 ? tone[wheel] : HudGlass.Alpha(Paper, 0.3f));
            for (int i = 0; i < most; i++)
            {
                float x = r.x + 13f * s + i * (d + gap) + d * 0.5f, y = r.y + 34f * s;
                bool on = i < have;
                HudGlass.Disc(x, y, d * 0.5f, on ? Gold : new Color(1f, 1f, 1f, 0.14f));
                if (on) HudGlass.Disc(x, y, d * 0.28f, HudGlass.Hex(0xD9971F));
                int at = i + 1 == n.wheelBronze ? 1 : i + 1 == n.wheelSilver ? 2 : i + 1 == n.wheelGold ? 3 : 0;
                if (at > 0) HudGlass.Text(new Rect(x - 20f * s, r.y + 5f * s, 40f * s, 18f * s), at == 1 ? "동" : at == 2 ? "은" : "금", HudGlass.Body, 14f * s, have >= i + 1 ? tone[at] : HudGlass.Alpha(Paper, 0.5f), TextAnchor.MiddleCenter, true, 1f);
            }
            string line = me.WheelOut != null ? "도는 중…  맞으면 한 칸 밀립니다"
                : me.PrayerGift != 0 ? $"{KeyOf(me, PawnRushSkillIds.Roulette)}  {PawnRushSkillBook.Name(me.PrayerGift)} 쓰기"
                : wheel > 0 ? $"{KeyOf(me, PawnRushSkillIds.Roulette)}  {(wheel == 3 ? "금" : wheel == 2 ? "은" : "동")} 룰렛 돌리기"
                : me.HasSkill(PawnRushSkillIds.CrossRope) ? $"{KeyOf(me, PawnRushSkillIds.CrossRope)} 영대로 끌거나  {KeyOf(me, PawnRushSkillIds.Roulette)}로 걷어 동전 모으기"
                : $"{KeyOf(me, me.HasSkill(PawnRushSkillIds.TitheWalk) ? PawnRushSkillIds.TitheWalk : PawnRushSkillIds.Roulette)}  적에게서 헌금을 걷으세요";
            HudGlass.Text(new Rect(r.x - 40f * s, r.yMax - 23f * s, r.width + 80f * s, 20f * s), line, HudGlass.Body, 14f * s, wheel > 0 ? tone[wheel] : Paper, TextAnchor.MiddleCenter, true, 1f);
        }

        internal static string KeyOf(RagdollPawn me, int id)
        {
            for (int k = 0; k < PawnRushLoadout.MaxNormal; k++)
                if (PawnRushSkillIds.BaseOf(me.SlotSkill(k)) == id) return PawnRushCourseSkills.CourseKey(k);
            return "";
        }

        void Corner(float s)
        {
            if (peek == null || peekPicture == null || peekLeft <= 0f) return;
            float k = Mathf.Clamp01(peekAge / 0.18f) * Mathf.Clamp01(peekLeft / 0.2f);
            k = 1f - (1f - k) * (1f - k);
            float w = 300f * s, h = 188f * s;
            var r = new Rect(Screen.width - (w + 22f * s) * k, Screen.height * 0.24f, w, h);
            HudGlass.Shadow(new Rect(r.x - 4f * s, r.y - 4f * s, r.width + 8f * s, r.height + 38f * s), s);
            HudGlass.Round(new Rect(r.x - 4f * s, r.y - 4f * s, r.width + 8f * s, r.height + 38f * s), HudGlass.Glass, 8f * s);
            HudGlass.Image(r, peekPicture, 1f, 1f, 5f * s, ScaleMode.ScaleAndCrop);
            HudGlass.Text(new Rect(r.x, r.yMax + 2f * s, r.width, 28f * s), peekWord, HudGlass.Body, 17f * s, Gold, TextAnchor.MiddleCenter, true, 1f);
        }
    }
}
