using ChessFight.Game;
using ChessFight.Network;
using UnityEngine;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The practice yard's flying lesson (R881, user 11-28: "비행 조작키 UI를 밑에 다 표시 하지 말고 처음 독수리를 조작 하는
    /// 사람한테 차근차근 알려주는 형식으로 … 독수리를 타면 shift를 눌러 급강하를 시도해 보세요 이런식으로"): instead of
    /// every key in a row at the bottom, one thing at a time on a card (PracticeYardHud.Coach) - said, done by the rider,
    /// praised, then the next: steer, flap, climb, dive, surge, hover, snatch, cry, get off. A step nobody does in
    /// StepLimit goes on by itself (nobody is held up by a lesson in a waiting room).
    ///
    /// Who sees it: a rider on its first ride at this PC (GameSettings "eaglecoachdone", written when the last step is
    /// done or the rider gets off). R881 had AlwaysShow true while the user checked the words (11-28: "이 컴퓨터에서는
    /// 비행을 계속 타도 나타낼 수 있게 한 후 … 처음 비행을 하는 사람들만"); R969 (user 12-01) turned it off.
    /// </summary>
    public sealed class YardFlightCoach : MonoBehaviour
    {
        /// <summary>true: every ride shows the lesson (the user's check). false: only on the first ride here.</summary>
        public const bool AlwaysShow = false;
        public const string DoneKey = "eaglecoachdone";
        const float StepLimit = 30f, PraiseFor = 0.9f, LastFor = 7f;

        enum Step { Steer, Flap, Climb, Dive, Surge, Hover, Snatch, Cry, GetOff, Count }

        PracticeYardCourse course;
        YardEagle riding;
        Step step;
        float stepAt, praiseUntil = -1f, held, turned, lastHeading, startY;
        bool running;

        /// <summary>The lesson is on the screen (for the check), and which step (0 ..).</summary>
        public bool Running => running;
        public int StepNow => (int)step;

        public void Setup(PracticeYardCourse owner) => course = owner;

        static bool Wanted => AlwaysShow || !GameSettings.Bool(DoneKey, false);

        void Update()
        {
            var hud = PracticeYardHud.Current;
            var e = course != null ? course.Ridden : null;
            if (e != riding)
            {
                // On an eagle (the lesson from its start) or off it (the card away). R969 (user 12-01: "처음 타는 사람만
                // 비행 안내를 띄우라고 했잖아 계속 타고 있는데 계속 비행 안내가 떠"): the first ride is the lesson's one
                // showing - got off before its end, it is still not shown again.
                if (e == null && running) GameSettings.SetBool(DoneKey, true);
                riding = e;
                running = e != null && Wanted;
                if (running) Begin(Step.Steer);
                else hud?.Coach(null, null, 0f);
            }
            if (!running || riding == null || hud == null) return;
            if (riding.Now != YardEagle.Mode.Flying && riding.Now != YardEagle.Mode.TakeOff) { hud.Coach(null, null, 0f); return; }

            float now = Time.time, dt = Time.deltaTime;
            if (praiseUntil >= 0f)
            {
                if (now < praiseUntil) { Show(hud, Loc.T("좋아요!"), 1f); return; }
                praiseUntil = -1f;
                if (step + 1 >= Step.Count) { Finish(hud); return; }
                Begin(step + 1);
            }
            float share = Progress(riding, dt);
            Show(hud, Words(step), share);
            if (step == Step.GetOff) { if (now - stepAt > LastFor) Finish(hud); return; }
            if (share >= 1f) praiseUntil = now + PraiseFor;
            else if (now - stepAt > StepLimit) Begin(step + 1);   // not done: on to the next, unpraised
        }

        void Begin(Step next)
        {
            step = next;
            stepAt = Time.time;
            held = turned = 0f;
            if (riding != null) { lastHeading = riding.Heading; startY = riding.Position.y; }
        }

        void Finish(PracticeYardHud hud)
        {
            running = false;
            hud.Coach(null, null, 0f);
            GameSettings.SetBool(DoneKey, true);
        }

        void Show(PracticeYardHud hud, string words, float share) =>
            hud.Coach(Loc.F("비행 배우기 {1}단계 중 {0}단계", (int)step + 1, (int)Step.Count), words, share);

        // How far the rider is through what the step asks (0..1).
        float Progress(YardEagle e, float dt)
        {
            switch (step)
            {
                case Step.Steer:
                    turned += Mathf.Abs(Mathf.DeltaAngle(lastHeading, e.Heading));
                    lastHeading = e.Heading;
                    return turned / 70f;
                case Step.Flap:
                    held = e.Speed > L.FlapSpeed - 1.5f ? held + dt : Mathf.Max(0f, held - dt);
                    return Mathf.Max(held / 0.6f, Mathf.InverseLerp(L.GlideSpeed, L.FlapSpeed - 1.5f, e.Speed) * 0.8f);
                case Step.Climb:
                    startY = Mathf.Min(startY, e.Position.y);
                    return (e.Position.y - startY) / 5f;
                case Step.Dive:
                    held = e.DiveHeld && e.Velocity.y < -4f ? held + dt : Mathf.Max(0f, held - dt * 0.5f);
                    return held / 0.6f;
                case Step.Surge: return e.Surging ? 1f : 0f;
                case Step.Hover:
                    held = e.Speed < 1.5f ? held + dt : Mathf.Max(0f, held - dt);
                    return held / 1f;
                case Step.Snatch: return e.Carried != null ? 1f : 0f;
                case Step.Cry: return e.Crying ? 1f : 0f;
                default: return Mathf.Clamp01((Time.time - stepAt) / LastFor);
            }
        }

        static string K(GameKey key) => "[" + GameSettings.KeyCap(key) + "]";

        static string Words(Step s)
        {
            switch (s)
            {
                case Step.Steer: return Loc.T("마우스를 움직여 날아갈 방향을 잡아 보세요");
                case Step.Flap: return Loc.F("{0} 키를 누르고 있으면 날갯짓으로 속도가 붙습니다", K(GameKey.Forward));
                case Step.Climb: return Loc.T("마우스를 위로 올려 하늘 높이 올라가 보세요");
                case Step.Dive: return Loc.F("{0} 키를 누른 채 아래를 내려다보며 급강하를 시도해 보세요", K(GameKey.Sprint));
                case Step.Surge: return Loc.F("{0} 키로 날개를 힘껏 쳐서 단숨에 솟구쳐 보세요", K(GameKey.Jump));
                case Step.Hover: return Loc.F("{0} 키를 누르고 있으면 속도를 줄여 제자리에 떠 있습니다", K(GameKey.Back));
                case Step.Snatch: return Loc.F("낮게 날다가 그림자가 금빛으로 변하면 {0} 버튼을 누르고 있어 상대를 낚아채 보세요", K(GameKey.Shove));
                case Step.Cry: return Loc.F("{0} 버튼으로 하늘에 울음소리를 울려 보세요", K(GameKey.Grab));
                default: return Loc.F("내리고 싶을 때는 {0} 키를 길게 누르세요. 이제 마음껏 날아 보세요!", K(GameKey.Use));
            }
        }
    }
}
