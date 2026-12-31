using System.Collections.Generic;
using ChessFight.Network;
using UnityEngine;
using UnityEngine.UIElements;

namespace ChessFight.Game
{
    // R1235 (the user 2026-12-30: "큰 컨트롤러로 넣어줘 / 모드별 탭과 이름표까지 설정 창에 넣고, 감도 설정은 지금 자리에 둡니다"): 설정 → 조작 → 컨트롤러 버튼,
    // the controller itself with a name plate on every button and a tab for each mode (design A,
    // https://claude.ai/artifact/B7BonedqEGDWiJxuYho1a9). It only tells: the buttons are fixed (GamePad).
    //
    // The picture is a little solid ("이 형태는 유지를 시켜주도 약간만 3D로 해달라는 거야") and gives under the hand ("바꿀 때 쫀득한 클릭감도 있으면 좋겠어"):
    // every button is a picture of its own over the body (Resources/PadPage, drawn by Tools/Generators/make_pad_pictures.py), goes down
    // over its side and springs back - with its name plate, with the mode tabs when its job changes, and with the player's own controller.
    //
    // Units: the picture is 560 x 400 as the generator draws it; the page is laid out on 1280 x 720 (stage).
    public sealed class PadPage
    {
        const float StageWide = 1280f, StageHigh = 720f, Top = 74f, Foot = 56f;
        const float PictureX = 404f, PictureY = 126f, Zoom = 1.2f;
        const int Cross = GamePad.Up | GamePad.Down | GamePad.Left | GamePad.Right;

        /// <summary>The page on the screen, for the capture tools.</summary>
        public static PadPage Current { get; private set; }

        // Kept while the game runs, as the settings window keeps its page.
        static int mode, picked = GamePad.X;

        // ---------------------------------------------------------------- what the buttons do

        sealed class Job
        {
            public readonly string Name, Sub;
            public readonly string[] Words;
            public Job(string name, string sub, params string[] words) { Name = name; Sub = sub; Words = words; }
        }

        sealed class Mode { public string Name; public Dictionary<int, Job> Jobs; }

        static List<Mode> Modes()
        {
            string rope = ChessFight.Network.PawnRushPlus.On ? "비숍이 영대로 적을 감았을 때 위로 누르면 느슨하게, 아래로 누르면 팽팽하게 합니다."
                : "비숍이 밧줄을 걸었을 때 위로 누르면 느슨하게, 아래로 누르면 팽팽하게 합니다.";
            const string emotes = "누르고 있으면 감정표현 휠이 열립니다. 오른쪽 스틱으로 고르고 버튼을 놓으면 실행되고, RT를 누르면 연속으로 쓸 수 있습니다.";
            var camera = new Job("시점", null, "카메라를 돌립니다. 속도와 상하 반전은 컨트롤러 설정에서 바꿀 수 있습니다.");
            var talk = new Job("누르고 말하기", null, "누르고 있는 동안 음성이 전송됩니다.");
            var list = new Job("경기 명단", null, "경기 중 누르고 있으면 경기 명단이 열립니다. 팀 음성 채팅과 음소거를 관리할 수 있습니다.");
            var menu = new Job("메뉴", null, "메뉴를 엽니다.");
            var dive = new Job("앞으로 다이빙", null, "앞으로 몸을 날립니다.", ChessFight.Network.PawnRushPlus.On ? "비숍이 영대로 적을 감았을 때 누르면 오른쪽으로 패대기칩니다." : null);
            var grab = new Job("붙잡기", null, "상대나 물체를 붙잡습니다.", ChessFight.Network.PawnRushPlus.On ? "비숍이 영대로 적을 감았을 때 누르면 왼쪽으로 패대기칩니다." : null);
            var hook = new Job("두 번째 스킬", null, "두 번째 스킬을 사용합니다. 폰 러쉬에서 폰은 갈고리를 꺼내거나 넣습니다.");

            Dictionary<int, Job> Play(Job second, string wheel, params (int button, Job job)[] own)
            {
                var jobs = new Dictionary<int, Job>
                {
                    { GamePad.LS, new Job("캐릭터 이동", "누르면 계속 질주", "왼쪽 스틱을 기울인 만큼 빠르게 이동합니다. 한 번 누르면 멈출 때까지 달립니다.") },
                    { GamePad.RS, new Job("시점", "누르면 채팅", "카메라를 돌립니다. 속도와 상하 반전은 컨트롤러 설정에서 바꿀 수 있습니다. 누르면 채팅을 쓸 수 있는 화면 키보드가 열립니다.") },
                    { GamePad.A, new Job("점프", null, "점프합니다.") },
                    { GamePad.LB, new Job("질주", "누르는 동안", "누르고 있는 동안 빠르게 달립니다. 왼쪽 스틱을 한 번 누르면 멈출 때까지 달립니다.") },
                    { GamePad.X, new Job("기물 스킬", null, "기물 고유 스킬을 사용합니다.") },
                    { GamePad.Y, second },
                    { GamePad.Up, wheel == null ? new Job("감정표현 휠", null, emotes) : new Job("감정표현 휠", null, emotes, wheel) },
                    { GamePad.Left, new Job("스프레이 남기기", null, "발밑에 장착한 스프레이를 남깁니다.") },
                    { GamePad.Right, talk }, { GamePad.View, list }, { GamePad.Menu, menu },
                };
                foreach (var (button, job) in own) jobs[button] = job;
                return jobs;
            }

            var rush = Play(hook, rope, (GamePad.RT, dive), (GamePad.LT, grab),
                (GamePad.B, new Job("끼었을 때 되돌아가기", "길게 누르기", "폰 러쉬에서 지형에 끼었을 때 길게 눌러 지나온 체크포인트로 돌아갑니다. (30초마다 사용 가능)")));
            if (PawnRushFunTest.On)   // R1257: no mode plays it any more
                rush[GamePad.Down] = new Job("메롱", null, "폰 러쉬에서 달리거나 넘어진 채로도 머리 위에 짧은 놀림을 띄웁니다. 기분은 상황에 맞게 정해집니다.");
            return new List<Mode>
            {
                new Mode { Name = "폰 러쉬", Jobs = rush },
                new Mode { Name = "소드 파이트", Jobs = Play(new Job("두 번째 스킬", null, "두 번째 스킬을 사용합니다."), null,
                    (GamePad.RT, new Job("칼 베기", null, "칼을 휘두릅니다.")),
                    (GamePad.LT, new Job("모아 베기", null, "꾹 눌러 모아 베기를 하거나 스킬 조준을 취소합니다.")),
                    (GamePad.Ultimate, new Job("궁극기", null, "궁극기를 사용합니다."))) },
                new Mode { Name = "연습장", Jobs = Play(hook, rope, (GamePad.RT, dive), (GamePad.LT, grab),
                    (GamePad.B, new Job("탈것 타고 내리기", null, "연습장에서 목마나 대포 카트를 타고 내립니다. 오리 튜브는 물에 닿으면 자동으로 펼쳐집니다.")),
                    (GamePad.Down, new Job("출발점으로", null, "연습장에서 출발점으로 돌아갑니다."))) },
                new Mode { Name = "관전", Jobs = new Dictionary<int, Job>
                {
                    { GamePad.LB, new Job("이전 사람", null, "관전 중에 앞 사람의 화면으로 바꿉니다.") },
                    { GamePad.RB, new Job("다음 사람", null, "관전 중에 다음 사람의 화면으로 바꿉니다.") },
                    { GamePad.RS, camera }, { GamePad.Right, talk }, { GamePad.View, list }, { GamePad.Menu, menu },
                } },
                new Mode { Name = "메뉴", Jobs = new Dictionary<int, Job>
                {
                    { GamePad.LS, new Job("고르기", null, "기울인 쪽의 버튼으로 옮겨 갑니다. 설정 값은 A를 누른 뒤 좌우로 바꿉니다.") },
                    { Cross, new Job("고르기", null, "누른 쪽의 버튼으로 옮겨 갑니다. 설정 값은 A를 누른 뒤 좌우로 바꿉니다.") },
                    { GamePad.A, new Job("누르기", null, "고른 버튼을 누릅니다. 채팅이나 이름처럼 글자를 넣는 칸에서는 화면 키보드가 열립니다.") },
                    { GamePad.B, new Job("뒤로", null, "열린 창을 닫거나 이전 화면으로 돌아갑니다. 매칭 중에 길게 누르면 매칭을 취소합니다.") },
                    { GamePad.LB, new Job("이전 탭", null, "로비와 설정의 위쪽 탭을 이전 것으로 넘깁니다.") },
                    { GamePad.RB, new Job("다음 탭", null, "로비와 설정의 위쪽 탭을 다음 것으로 넘깁니다.") },
                    { GamePad.LT, new Job("이전 쪽", null, "설정에서 같은 탭의 이전 쪽으로 넘깁니다. 상점의 크게 보기에서는 축소합니다.") },
                    { GamePad.RT, new Job("다음 쪽", null, "설정에서 같은 탭의 다음 쪽으로 넘깁니다. 상점의 크게 보기에서는 확대합니다.") },
                    { GamePad.RS, new Job("스크롤", "누르면 채팅", "목록을 위아래로 움직입니다. 도감과 상점에서는 좌우로 기물과 상품을 돌립니다. 로비에서 누르면 채팅이 열립니다.") },
                    { GamePad.View, list },
                    { GamePad.Menu, new Job("설정", null, "로비에서 설정을 엽니다. 창이 열려 있으면 닫습니다. 키보드의 Esc와 같습니다.") },
                } },
            };
        }

        // ---------------------------------------------------------------- the pictures

        // Where each lies on Buttons.png (printed by the generator).
        static readonly Dictionary<string, Rect> Sheet = new Dictionary<string, Rect>
        {
            { "lb", new Rect(343f, 6f, 590f, 302f) }, { "lb_on", new Rect(372f, 343f, 590f, 302f) },
            { "rb", new Rect(939f, 6f, 590f, 302f) }, { "rb_on", new Rect(968f, 343f, 590f, 302f) },
            { "lt", new Rect(1535f, 6f, 360f, 302f) }, { "lt_on", new Rect(1564f, 343f, 360f, 302f) },
            { "rt", new Rect(6f, 343f, 360f, 302f) }, { "rt_on", new Rect(6f, 651f, 360f, 302f) },
            { "ls", new Rect(902f, 651f, 216f, 238f) }, { "ls_on", new Rect(1346f, 651f, 216f, 238f) },
            { "rs", new Rect(1124f, 651f, 216f, 238f) }, { "rs_on", new Rect(1568f, 651f, 216f, 238f) },
            { "cross", new Rect(372f, 651f, 259f, 259f) }, { "cross_on", new Rect(637f, 651f, 259f, 259f) },
            { "a", new Rect(6f, 959f, 137f, 137f) }, { "b", new Rect(149f, 959f, 137f, 137f) },
            { "x", new Rect(292f, 959f, 137f, 137f) }, { "y", new Rect(435f, 959f, 137f, 137f) },
            { "view", new Rect(414f, 1102f, 94f, 94f) }, { "menu", new Rect(514f, 1102f, 94f, 94f) },
            { "glow_stick", new Rect(6f, 6f, 331f, 331f) }, { "glow_face", new Rect(1790f, 651f, 194f, 194f) }, { "glow_small", new Rect(578f, 959f, 108f, 108f) },
            { "mark_lt", new Rect(692f, 959f, 96f, 96f) }, { "mark_rt", new Rect(794f, 959f, 96f, 96f) },
            { "mark_lb", new Rect(896f, 959f, 96f, 96f) }, { "mark_rb", new Rect(998f, 959f, 96f, 96f) },
            { "mark_ls", new Rect(1100f, 959f, 96f, 96f) }, { "mark_rs", new Rect(1202f, 959f, 96f, 96f) },
            { "mark_a", new Rect(1304f, 959f, 96f, 96f) }, { "mark_b", new Rect(1406f, 959f, 96f, 96f) },
            { "mark_x", new Rect(1508f, 959f, 96f, 96f) }, { "mark_y", new Rect(1610f, 959f, 96f, 96f) },
            { "mark_up", new Rect(1712f, 959f, 96f, 96f) }, { "mark_down", new Rect(1814f, 959f, 96f, 96f) },
            { "mark_left", new Rect(1916f, 959f, 96f, 96f) }, { "mark_right", new Rect(6f, 1102f, 96f, 96f) },
            { "mark_cross", new Rect(108f, 1102f, 96f, 96f) }, { "mark_view", new Rect(210f, 1102f, 96f, 96f) }, { "mark_menu", new Rect(312f, 1102f, 96f, 96f) },
        };
        const float SheetWide = 2048f, SheetHigh = 1204f, SheetZoom = 3.6f;
        static readonly Rect BodyBox = new Rect(-4f, 78f, 568f, 330f), CrossBox = new Rect(178f, 200f, 72f, 72f);
        // A button that does nothing in this mode.
        static readonly Color Asleep = new Color(.36f, .34f, .33f, 1f);

        /// <summary>A piece of a picture, filling its element.</summary>
        sealed class Piece : VisualElement
        {
            readonly Texture2D picture;
            Rect from;   // shares of the picture, from its top left
            Color tint = Color.white;

            public Piece(Texture2D picture, Rect from)
            {
                this.picture = picture;
                this.from = from;
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                generateVisualContent += Draw;
            }

            public void Set(Rect now, Color colour)
            {
                if (now == from && colour == tint) return;
                from = now;
                tint = colour;
                MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext context)
            {
                float w = contentRect.width, h = contentRect.height;
                if (picture == null || !(w > 0f) || !(h > 0f)) return;
                var mesh = context.Allocate(4, 6, picture);
                var region = mesh.uvRegion;
                for (int i = 0; i < 4; i++)
                {
                    float x = i == 1 || i == 2 ? 1f : 0f, y = i >= 2 ? 1f : 0f;
                    mesh.SetNextVertex(new Vertex
                    {
                        position = new Vector3(x * w, y * h, Vertex.nearZ), tint = tint,
                        uv = new Vector2(region.x + (from.x + x * from.width) * region.width, region.y + (1f - from.y - y * from.height) * region.height)
                    });
                }
                mesh.SetNextIndex(0); mesh.SetNextIndex(1); mesh.SetNextIndex(2);
                mesh.SetNextIndex(0); mesh.SetNextIndex(2); mesh.SetNextIndex(3);
            }
        }

        static Rect Share(string name)
        {
            var at = Sheet[name];
            return new Rect(at.x / SheetWide, at.y / SheetHigh, at.width / SheetWide, at.height / SheetHigh);
        }

        Piece Part(string name) => new Piece(sheet, Share(name));

        /// <summary>One button's small mark (R1237: PadRing, PadKeyboard).</summary>
        internal static VisualElement Mark(int button)
        {
            if (marks == null) marks = Resources.Load<Texture2D>("PadPage/Buttons");
            return new Piece(marks, Share("mark_" + MarkOf(button))) { style = { position = Position.Absolute } };
        }
        static Texture2D marks;

        static string MarkOf(int button)
        {
            switch (button)
            {
                case GamePad.A: return "a";
                case GamePad.B: return "b";
                case GamePad.X: return "x";
                case GamePad.Y: return "y";
                case GamePad.LB: return "lb";
                case GamePad.RB: return "rb";
                case GamePad.LT: return "lt";
                case GamePad.RT: return "rt";
                case GamePad.LS: return "ls";
                case GamePad.RS: return "rs";
                case GamePad.View: return "view";
                default: return "menu";
            }
        }

        // ---------------------------------------------------------------- how a thing gives

        /// <summary>Something soft: pressed it is down and squashed at once, let go it springs past its rest and wobbles still.</summary>
        sealed class Jelly
        {
            const float Stiff = 520f, Damp = 14f, Throw = 130f;

            readonly VisualElement what;
            readonly float squash;
            public Vector2 Deep;
            /// <summary>Held by the mouse; held on the player's own controller.</summary>
            public bool Hand, Real;
            Vector2 at, speed;
            float flat, swell, wait;
            bool down, moving;

            public Jelly(VisualElement what, Vector2 deep, float squash) { this.what = what; Deep = deep; this.squash = squash; }

            public void Pop(float after = 0f)
            {
                if (after > 0f) { wait = after; return; }
                Sink();
                if (!down) Rise();
            }

            /// <summary>A small start, as the pointer comes to it.</summary>
            public void Nudge() { swell -= squash * 11f; moving = true; }

            void Sink() { at = Deep; speed = Vector2.zero; flat = squash; swell = 0f; moving = true; }
            void Rise() { speed = -Deep.normalized * Throw; swell = -squash * 13f; moving = true; }

            public void Step(float dt)
            {
                if (wait > 0f && (wait -= dt) <= 0f) Pop();
                bool now = Hand || Real;
                if (now != down) { down = now; if (down) Sink(); else Rise(); }
                if (!moving) return;
                for (float left = down ? 0f : dt; left > 0f; left -= .008f)
                {
                    float t = Mathf.Min(left, .008f);
                    speed += (-at * Stiff - speed * Damp) * t;
                    at += speed * t;
                    swell += (-flat * Stiff - swell * Damp) * t;
                    flat += swell * t;
                }
                if (down) moving = false;
                else if (at.sqrMagnitude < .003f && speed.sqrMagnitude < 1f && Mathf.Abs(flat) < .001f && Mathf.Abs(swell) < .02f)
                {
                    at = Vector2.zero;
                    flat = 0f;
                    moving = false;
                }
                what.style.translate = new Translate(at.x, at.y);
                what.style.scale = new Scale(new Vector2(1f + flat * .6f, 1f - flat));
            }
        }

        /// <summary>One button of the picture (the cross is one with four).</summary>
        sealed class Cap
        {
            public int Buttons;
            public string Name;
            public bool Turns;   // its lit look is a picture of its own; else only the glow round it
            public VisualElement Box;
            public Jelly Give;
            public Piece Face, Glow;
            public Piece[] Arms;
        }

        /// <summary>A name plate.</summary>
        sealed class Plate
        {
            public int Button, Row;
            public Button Box;
            public Label Name, Sub;
            public float Size;
            public int Measure;
            public Job Job;
        }

        // ---------------------------------------------------------------- the lines from the plates to the buttons

        sealed class Wires : VisualElement
        {
            sealed class Wire
            {
                public int Button;
                public Vector2[] Way;
                public bool Dotted, Shown, Lit;
                public float Share, Speed;
            }

            static readonly Color Line = new Color32(222, 178, 92, 255), Bright = new Color32(255, 220, 120, 255),
                                  Under = new Color(.1f, .047f, .016f, .7f), Rim = new Color(.1f, .047f, .016f, 1f);
            readonly List<Wire> wires = new List<Wire>();

            public Wires()
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            /// <summary>The way starts on the button, with a dot (the bracket beside the cross's plates has none).</summary>
            public void Add(int button, bool dotted, params Vector2[] way) => wires.Add(new Wire { Button = button, Dotted = dotted, Way = way });

            public void Turn(int button, bool dotted, params Vector2[] way)
            {
                foreach (var w in wires) if (w.Button == button && w.Dotted == dotted) w.Way = way;
                MarkDirtyRepaint();
            }

            public void Set(int button, bool dotted, bool shown, bool lit)
            {
                foreach (var w in wires)
                {
                    if (w.Button != button || w.Dotted != dotted || w.Shown == shown && w.Lit == lit) continue;
                    if (!w.Shown) w.Share = w.Speed = 0f;
                    w.Shown = shown;
                    w.Lit = lit;
                    MarkDirtyRepaint();
                }
            }

            public void Pluck(int button) { foreach (var w in wires) if ((w.Button & button) != 0 && w.Shown) w.Speed += 9f; }

            public void Step(float dt)
            {
                bool moving = false;
                foreach (var w in wires)
                {
                    float rest = w.Lit ? 1f : 0f;
                    if (Mathf.Abs(w.Share - rest) < .003f && Mathf.Abs(w.Speed) < .03f) { w.Share = rest; w.Speed = 0f; continue; }
                    for (float left = dt; left > 0f; left -= .008f)
                    {
                        float t = Mathf.Min(left, .008f);
                        w.Speed += ((rest - w.Share) * 460f - w.Speed * 15f) * t;
                        w.Share += w.Speed * t;
                    }
                    moving = true;
                }
                if (moving) MarkDirtyRepaint();
            }

            void Draw(MeshGenerationContext context)
            {
                var pen = context.painter2D;
                pen.lineJoin = LineJoin.Round;
                for (int pass = 0; pass < 2; pass++)
                    foreach (var w in wires)
                    {
                        if (!w.Shown || w.Lit != (pass == 1)) continue;
                        var colour = Color.Lerp(Line, Bright, w.Share);
                        float wide = Mathf.Max(1.4f, 1.8f + 1.8f * w.Share);
                        Along(pen, w.Way, wide + 3.2f, Under);
                        Along(pen, w.Way, wide, colour);
                        if (!w.Dotted) continue;
                        Dot(pen, w.Way[0], 5.4f + w.Share, Rim);
                        Dot(pen, w.Way[0], 3.8f + w.Share, colour);
                    }
            }

            static void Along(Painter2D pen, Vector2[] way, float wide, Color colour)
            {
                pen.lineWidth = wide;
                pen.strokeColor = colour;
                pen.BeginPath();
                pen.MoveTo(way[0]);
                for (int i = 1; i < way.Length; i++) pen.LineTo(way[i]);
                pen.Stroke();
            }

            static void Dot(Painter2D pen, Vector2 at, float r, Color colour)
            {
                pen.fillColor = colour;
                pen.BeginPath();
                pen.Arc(at, r, 0f, 360f);
                pen.Fill();
            }
        }

        /// <summary>The dark behind it all, thinner where the controller stands and gone toward the page list.</summary>
        sealed class Shade : VisualElement
        {
            static readonly (float x, float a)[] Stops = { (150f, 0f), (240f, .34f), (331f, .62f), (523f, .46f), (715f, .3f), (907f, .46f), (1099f, .62f), (1280f, .62f) };
            readonly PlateInk ink = new PlateInk();

            public Shade()
            {
                pickingMode = PickingMode.Ignore;
                generateVisualContent += Draw;
            }

            void Draw(MeshGenerationContext context)
            {
                float w = contentRect.width, h = contentRect.height;
                if (!(w > 0f) || !(h > 0f)) return;
                ink.Begin(1f);
                for (int i = 0; i < Stops.Length - 1; i++)
                {
                    float x0 = Stops[i].x / StageWide * w, x1 = Stops[i + 1].x / StageWide * w;
                    Color a = Dark(Stops[i].a), b = Dark(Stops[i + 1].a);
                    ink.Quad(new Vector2(x0, 0f), new Vector2(x1, 0f), new Vector2(x1, h), new Vector2(x0, h), a, b, b, a);
                }
                ink.Send(context);
            }

            static Color Dark(float a) => new Color(18f / 255f, 9f / 255f, 4f / 255f, StageKit.Darkening(a));
        }

        // ---------------------------------------------------------------- the page

        readonly VisualElement host, stage;
        readonly List<Mode> modes = Modes();
        readonly List<Cap> caps = new List<Cap>();
        readonly List<Plate> plates = new List<Plate>();
        readonly List<Button> tabs = new List<Button>();
        readonly List<(int button, Button box)> spots = new List<(int, Button)>();
        readonly Texture2D sheet;
        readonly IVisualElementScheduledItem tick;
        VisualElement picture;
        Wires wires;
        Jelly whole;
        Label title, about;
        int measureAbout;
        float last;

        Dictionary<int, Job> Jobs => modes[mode].Jobs;

        /// <summary>Fills the host (over the whole window; this draws between its top and foot bars) until Close.</summary>
        public PadPage(VisualElement host)
        {
            this.host = host;
            Current = this;
            mode = Mathf.Clamp(mode, 0, modes.Count - 1);
            sheet = Resources.Load<Texture2D>("PadPage/Buttons");
            var body = Resources.Load<Texture2D>("PadPage/Body");
            if (sheet == null || body == null) Debug.LogWarning("[ChessFight] 컨트롤러 그림(Resources/PadPage)을 찾지 못했습니다.");
            host.Clear();
            host.Add(new Shade { style = { position = Position.Absolute, left = 0f, right = 0f, top = Top, bottom = Foot } });
            stage = Box(host, new Rect(0f, 0f, StageWide, StageHigh));
            stage.style.transformOrigin = new TransformOrigin(740f, 371f);
            BuildPicture(body);
            BuildWires();
            BuildPlates();
            BuildTabs();
            BuildStrip();
            RuntimePanels.ApplyDisplay(stage);
            Show();
            host.RegisterCallback<GeometryChangedEvent>(Place);
            Place(null);
            tick = host.schedule.Execute(Step).Every(8);
        }

        public void Close()
        {
            tick.Pause();
            host.UnregisterCallback<GeometryChangedEvent>(Place);
            host.Clear();
            if (Current == this) Current = null;
        }

        // A window lower than 16:9 has less room between the bars: the page gets smaller; in a higher one it stands in the middle.
        void Place(GeometryChangedEvent e)
        {
            float high = host.layout.height;
            if (float.IsNaN(high) || high < 1f) return;
            float scale = Mathf.Clamp((high - Top - Foot - 14f) / 562f, .4f, 1f);
            stage.style.translate = new Translate(0f, (high + Top - Foot) * .5f - 369f);
            stage.style.scale = new Scale(new Vector2(scale, scale));
        }

        static VisualElement Box(VisualElement parent, Rect at)
        {
            var box = new VisualElement { pickingMode = PickingMode.Ignore };
            Put(box, at);
            parent.Add(box);
            return box;
        }

        static void Put(VisualElement e, Rect at)
        {
            e.style.position = Position.Absolute;
            e.style.left = at.x;
            e.style.top = at.y;
            e.style.width = at.width;
            e.style.height = at.height;
        }

        // From the picture's units to its element, and to the page.
        static Rect Zoomed(Rect r) => new Rect(r.x * Zoom, r.y * Zoom, r.width * Zoom, r.height * Zoom);
        static Vector2 On(float x, float y) => new Vector2(PictureX + x * Zoom, PictureY + y * Zoom);

        void BuildPicture(Texture2D body)
        {
            picture = Box(stage, new Rect(PictureX, PictureY, 560f * Zoom, 400f * Zoom));
            whole = new Jelly(picture, new Vector2(0f, 6f), .022f);
            // the shoulder buttons go down behind the body
            Shoulder(GamePad.LT, "lt", new Rect(78f, 16f, 100f, 84f));
            Shoulder(GamePad.RT, "rt", new Rect(382f, 16f, 100f, 84f));
            Shoulder(GamePad.LB, "lb", new Rect(64f, 58f, 164f, 84f));
            Shoulder(GamePad.RB, "rb", new Rect(332f, 58f, 164f, 84f));
            var wood = new Piece(body, new Rect(0f, 0f, 1f, 1f));
            Put(wood, Zoomed(BodyBox));
            picture.Add(wood);
            Round(GamePad.LS, "ls", new Rect(120f, 131f, 60f, 66f), new Vector2(150f, 165f), 46f, "glow_stick", 6f, .09f, true);
            Round(GamePad.RS, "rs", new Rect(316f, 203f, 60f, 66f), new Vector2(346f, 237f), 46f, "glow_stick", 6f, .09f, true);
            var cross = AddCap(Cross, "cross", CrossBox, new Vector2(0f, 4f), .05f);
            cross.Face = Fill(cross);
            cross.Arms = new Piece[4];
            for (int i = 0; i < 4; i++)
            {
                // (the arms of the lit cross, cut from its picture)
                Rect arm = Arm(i), lit = Sheet["cross_on"];
                cross.Arms[i] = new Piece(sheet, new Rect((lit.x + (arm.x - CrossBox.x) * SheetZoom) / SheetWide, (lit.y + (arm.y - CrossBox.y) * SheetZoom) / SheetHigh,
                                                          arm.width * SheetZoom / SheetWide, arm.height * SheetZoom / SheetHigh));
                Put(cross.Arms[i], Zoomed(new Rect(arm.x - CrossBox.x, arm.y - CrossBox.y, arm.width, arm.height)));
                cross.Box.Add(cross.Arms[i]);
            }
            foreach (var (button, name, x, y) in new[] { (GamePad.A, "a", 410f, 197f), (GamePad.B, "b", 442f, 165f), (GamePad.X, "x", 378f, 165f), (GamePad.Y, "y", 410f, 133f) })
            {
                Round(button, name, new Rect(x - 19f, y - 20f, 38f, 38f), new Vector2(x, y - 1.5f), 27f, "glow_face", 4.5f, .11f, false);
            }
            foreach (var (button, name, x) in new[] { (GamePad.View, "view", 246f), (GamePad.Menu, "menu", 314f) })
                Round(button, name, new Rect(x - 13f, 151f, 26f, 26f), new Vector2(x, 164.2f), 15f, "glow_small", 2.6f, .1f, false);

            Spot(GamePad.LT, new Rect(84f, 18f, 92f, 44f));
            Spot(GamePad.RT, new Rect(384f, 18f, 92f, 44f));
            Spot(GamePad.LB, new Rect(74f, 62f, 152f, 32f));
            Spot(GamePad.RB, new Rect(334f, 62f, 152f, 32f));
            Spot(GamePad.LS, new Rect(121f, 131f, 58f, 66f));
            Spot(GamePad.RS, new Rect(317f, 203f, 58f, 66f));
            for (int i = 0; i < 4; i++) Spot(ArmButton(i), Arm(i));
            Spot(GamePad.A, new Rect(393f, 179f, 34f, 38f));
            Spot(GamePad.B, new Rect(425f, 147f, 34f, 38f));
            Spot(GamePad.X, new Rect(361f, 147f, 34f, 38f));
            Spot(GamePad.Y, new Rect(393f, 115f, 34f, 38f));
            Spot(GamePad.View, new Rect(233f, 152f, 26f, 27f));
            Spot(GamePad.Menu, new Rect(301f, 152f, 26f, 27f));
        }

        static int ArmButton(int i) => i == 0 ? GamePad.Up : i == 1 ? GamePad.Down : i == 2 ? GamePad.Left : GamePad.Right;
        static Rect Arm(int i) => i == 0 ? new Rect(202.5f, 202.5f, 23f, 21.5f) : i == 1 ? new Rect(202.5f, 247f, 23f, 21.5f)
                                : i == 2 ? new Rect(181f, 224f, 21.5f, 23f) : new Rect(225.5f, 224f, 21.5f, 23f);

        // How the cross rocks to the side that is pressed.
        static Vector2 Rock(int button) => (button == GamePad.Up ? new Vector2(0f, 1.6f) : button == GamePad.Down ? new Vector2(0f, 6f)
                                          : button == GamePad.Left ? new Vector2(-2.6f, 4f) : button == GamePad.Right ? new Vector2(2.6f, 4f) : new Vector2(0f, 4.5f)) * Zoom;

        Cap AddCap(int buttons, string name, Rect box, Vector2 deep, float squash)
        {
            var cap = new Cap { Buttons = buttons, Name = name, Box = Box(picture, Zoomed(box)) };
            cap.Give = new Jelly(cap.Box, deep * Zoom, squash);
            caps.Add(cap);
            return cap;
        }

        Piece Fill(Cap cap)
        {
            var piece = Part(cap.Name);
            piece.style.left = piece.style.top = piece.style.right = piece.style.bottom = 0f;
            cap.Box.Add(piece);
            return piece;
        }

        void Shoulder(int button, string name, Rect box)
        {
            var cap = AddCap(button, name, box, new Vector2(0f, 5f), .05f);
            cap.Turns = true;
            cap.Face = Fill(cap);
        }

        void Round(int button, string name, Rect box, Vector2 middle, float glow, string ring, float deep, float squash, bool turns)
        {
            var cap = AddCap(button, name, box, new Vector2(0f, deep), squash);
            cap.Turns = turns;
            // (under the button and moving with it)
            cap.Glow = Part(ring);
            Put(cap.Glow, Zoomed(new Rect(middle.x - glow - box.x, middle.y - glow - box.y, glow * 2f, glow * 2f)));
            cap.Box.Add(cap.Glow);
            cap.Face = Fill(cap);
        }

        // Where the pointer finds a button of the picture.
        void Spot(int button, Rect at)
        {
            var spot = new Button { focusable = false };
            spot.AddToClassList("pm-spot");
            Put(spot, Zoomed(at));
            Touch(spot, button, true);
            picture.Add(spot);
            spots.Add((button, spot));
        }

        void BuildWires()
        {
            wires = new Wires();
            Put(wires, new Rect(0f, 0f, StageWide, StageHigh));
            stage.Add(wires);
            Vector2 toLeft(float y) => new Vector2(424f, y);
            Vector2 toRight(float y) => new Vector2(1056f, y);
            wires.Add(GamePad.LT, true, On(92f, 46f), On(52f, 46f), toLeft(172f));
            wires.Add(GamePad.LB, true, On(84f, 90f), On(52f, 90f), toLeft(224f));
            wires.Add(GamePad.LS, true, On(112f, 165f), On(66f, 165f), toLeft(293f));
            wires.Add(Cross, true, On(172f, 237f), On(58f, 237f), toLeft(414f));
            wires.Add(GamePad.RT, true, On(468f, 46f), On(508f, 46f), toRight(172f));
            wires.Add(GamePad.RB, true, On(476f, 90f), On(508f, 90f), toRight(224f));
            wires.Add(GamePad.X, true, On(378f, 146f), On(378f, 108f), On(488f, 108f), toRight(276f));
            wires.Add(GamePad.Y, true, On(428f, 131f), On(498f, 131f), toRight(328f));
            wires.Add(GamePad.B, true, On(460f, 163f), On(500f, 163f), toRight(380f));
            wires.Add(GamePad.A, true, On(428f, 195f), On(494f, 195f), toRight(432f));
            wires.Add(GamePad.RS, true, On(384f, 237f), On(490f, 237f), toRight(484f));
            wires.Add(GamePad.View, true, On(246f, 151f), On(246f, 50f));
            wires.Add(GamePad.Menu, true, On(314f, 151f), On(314f, 50f));
            wires.Add(Cross, false, Vector2.zero);
        }

        void BuildPlates()
        {
            const float leftX = 231f, rightX = 1053f, wide = 196f;
            Rect at(float x, float middle, float high) => new Rect(x, middle - high * .5f, wide, high);
            AddPlate(GamePad.LT, "lt", at(leftX, 172f, 44f), 0);
            AddPlate(GamePad.LB, "lb", at(leftX, 224f, 46f), 1);
            AddPlate(GamePad.LS, "ls", at(leftX, 293f, 48f), 2);
            AddPlate(GamePad.Up, "up", new Rect(leftX, 342f, wide, 38f), 3);
            AddPlate(GamePad.Left, "left", new Rect(leftX, 381f, wide, 38f), 4);
            AddPlate(GamePad.Right, "right", new Rect(leftX, 420f, wide, 38f), 5);
            AddPlate(GamePad.Down, "down", new Rect(leftX, 459f, wide, 38f), 6);
            AddPlate(Cross, "cross", new Rect(leftX, 393f, wide, 44f), 3);
            AddPlate(GamePad.RT, "rt", at(rightX, 172f, 44f), 0);
            AddPlate(GamePad.RB, "rb", at(rightX, 224f, 44f), 1);
            AddPlate(GamePad.X, "x", at(rightX, 276f, 44f), 2);
            AddPlate(GamePad.Y, "y", at(rightX, 328f, 44f), 3);
            AddPlate(GamePad.B, "b", at(rightX, 380f, 46f), 4);
            AddPlate(GamePad.A, "a", at(rightX, 432f, 44f), 5);
            AddPlate(GamePad.RS, "rs", at(rightX, 484f, 44f), 6);
            AddPlate(GamePad.View, "view", new Rect(613f, 148f, 122f, 40f), 0);
            AddPlate(GamePad.Menu, "menu", new Rect(745f, 148f, 122f, 40f), 0);
        }

        void AddPlate(int button, string mark, Rect at, int row)
        {
            bool small = button == GamePad.View || button == GamePad.Menu, onLeft = at.x < 300f;
            var plate = new Plate { Button = button, Row = row, Size = small ? 14f : 15f };
            var box = plate.Box = new Button { focusable = false };
            box.AddToClassList("pm-plate");
            box.EnableInClassList("pm-small", small);
            Put(box, at);
            var words = new VisualElement { pickingMode = PickingMode.Ignore };
            words.AddToClassList("pm-words");
            words.EnableInClassList("pm-left", onLeft);
            plate.Name = Words(words, "pm-name");
            plate.Sub = Words(words, "pm-sub");
            var icon = Part("mark_" + mark);
            float size = small ? 24f : at.height < 40f ? 28f : 30f;
            icon.style.position = Position.Relative;
            icon.style.flexShrink = 0f;
            icon.style.width = icon.style.height = size;
            if (onLeft) { box.Add(words); box.Add(icon); icon.style.marginLeft = 9f; }
            else { box.Add(icon); box.Add(words); icon.style.marginRight = small ? 7f : 9f; }
            Touch(box, button, false);
            WalnutPlate.On(box);
            stage.Add(box);
            plates.Add(plate);
        }

        static Label Words(VisualElement parent, string look)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList(look);
            parent.Add(label);
            return label;
        }

        void BuildTabs()
        {
            var row = Box(stage, new Rect(231f, 90f, 1018f, 40f));
            row.style.flexDirection = FlexDirection.Row;
            row.style.justifyContent = Justify.Center;
            for (int i = 0; i < modes.Count; i++)
            {
                int index = i;
                var tab = new Button { text = Loc.T(modes[i].Name), focusable = false };
                tab.AddToClassList("pm-tab");
                tab.AddToClassList(MenuSound.SoundClass(MenuSound.Kind.Tab));
                tab.clicked += () => ShowMode(index);
                WalnutPlate.On(tab);
                row.Add(tab);
                tabs.Add(tab);
            }
        }

        void BuildStrip()
        {
            var strip = Box(stage, new Rect(228f, 588f, 1024f, 62f));
            strip.AddToClassList("pm-strip");
            title = Words(strip, "pm-title");
            title.AddToClassList(RuntimePanels.DisplayClass);
            about = Words(strip, "pm-about");
        }

        // ---------------------------------------------------------------- the hand

        // The plate and its button in the picture answer together, whichever is touched.
        void Touch(Button what, int button, bool onPicture)
        {
            // (what it sounds like is the plate sinking, MenuSound.Press: nothing opens or changes)
            what.AddToClassList(MenuSound.SoundClass(MenuSound.Kind.None));
            what.RegisterCallback<PointerEnterEvent>(_ => Pick(button));
            what.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0) return;
                Hold(button, true);
                if (onPicture) MenuSound.Press(.6f);
            }, TrickleDown.TrickleDown);
            what.RegisterCallback<PointerUpEvent>(e =>
            {
                if (e.button != 0 || !Hold(button, false)) return;
                wires.Pluck(button);
                if (onPicture) foreach (var plate in plates) if (plate.Job != null && (plate.Button & button) != 0) WalnutPlate.Pulse(plate.Box);
            }, TrickleDown.TrickleDown);
            what.RegisterCallback<PointerLeaveEvent>(_ => Hold(button, false));
            what.RegisterCallback<PointerCaptureOutEvent>(_ => Hold(button, false));
        }

        // True when that changed something.
        bool Hold(int button, bool down)
        {
            bool changed = false;
            foreach (var cap in caps)
            {
                if ((cap.Buttons & button) == 0 || cap.Give.Hand == down) continue;
                if (cap.Buttons == Cross && down) cap.Give.Deep = Rock(button);
                cap.Give.Hand = down;
                changed = true;
            }
            return changed;
        }

        Job JobOf(int button) => Jobs.TryGetValue(button, out var job) ? job : (button & Cross) != 0 && Jobs.TryGetValue(Cross, out job) ? job : null;

        public void Pick(int button)
        {
            if (JobOf(button) == null) return;
            if (!Jobs.ContainsKey(button)) button = Cross;
            if (picked == button) return;
            picked = button;
            Show();
            foreach (var cap in caps) if ((cap.Buttons & button) != 0) cap.Give.Nudge();
        }

        public void ShowMode(int index)
        {
            if (index == mode || index < 0 || index >= modes.Count) return;
            var before = Jobs;
            mode = index;
            Show();
            // The controller gives as a whole, then every button whose job is another one, from the top down.
            whole.Pop();
            foreach (var plate in plates)
            {
                if (plate.Job == null || before.TryGetValue(plate.Button, out var was) && was.Name == plate.Job.Name) continue;
                float after = .05f + plate.Row * .022f;
                var box = plate.Box;
                box.schedule.Execute(() => WalnutPlate.Pulse(box)).StartingIn((long)(after * 1000f));
                foreach (var cap in caps)
                {
                    if ((cap.Buttons & plate.Button) == 0) continue;
                    if (cap.Buttons == Cross) cap.Give.Deep = Rock(plate.Button);
                    cap.Give.Pop(after);
                }
                wires.Pluck(plate.Button);
            }
        }

        // ---------------------------------------------------------------- what is shown

        void Show()
        {
            if (JobOf(picked) == null) picked = Jobs.ContainsKey(GamePad.X) ? GamePad.X : Jobs.ContainsKey(GamePad.A) ? GamePad.A : GamePad.LB;
            else if (!Jobs.ContainsKey(picked)) picked = Cross;
            var now = Jobs[picked];

            for (int i = 0; i < tabs.Count; i++) tabs[i].EnableInClassList("pm-tab-on", i == mode);
            foreach (var cap in caps)
            {
                bool lit = (cap.Buttons & picked) != 0, used = false;
                for (int bit = 1; bit <= GamePad.RT; bit <<= 1) used |= (cap.Buttons & bit) != 0 && JobOf(bit) != null;
                cap.Face.Set(Share(lit && cap.Turns ? cap.Name + "_on" : cap.Name), used ? Color.white : Asleep);
                Seen(cap.Glow, lit);
                for (int i = 0; cap.Arms != null && i < 4; i++) Seen(cap.Arms[i], (ArmButton(i) & picked) != 0);
            }
            foreach (var (button, box) in spots) box.pickingMode = JobOf(button) != null ? PickingMode.Position : PickingMode.Ignore;

            int rows = 0;
            foreach (var plate in plates)
            {
                Jobs.TryGetValue(plate.Button, out plate.Job);
                var job = plate.Job;
                Seen(plate.Box, job != null);
                if ((plate.Button & Cross) == 0) wires.Set(plate.Button, true, job != null, plate.Button == picked);
                else if (job != null) rows++;
                if (job == null) continue;
                plate.Box.EnableInClassList("pm-on", plate.Button == picked);
                plate.Name.text = Loc.T(job.Name);
                plate.Name.style.fontSize = plate.Size;
                plate.Sub.text = job.Sub != null ? Loc.T(job.Sub) : "";
                Seen(plate.Sub, job.Sub != null);
                plate.Measure = 12;
            }
            // Three plates or more for the cross stand in a bracket.
            bool crossLit = (picked & Cross) != 0, together = rows >= 3;
            wires.Turn(Cross, true, On(172f, 237f), On(58f, 237f), together ? new Vector2(437f, 420f) : new Vector2(424f, Jobs.ContainsKey(Cross) ? 414f : 437f));
            wires.Set(Cross, true, rows > 0, crossLit);
            float foot = rows >= 4 ? 493f : 454f, end = rows >= 4 ? 433f : 435f;
            wires.Turn(Cross, false, new Vector2(434f, 343f), new Vector2(440f, 343f), new Vector2(end, foot), new Vector2(end - 6f, foot));
            wires.Set(Cross, false, together, crossLit);

            title.text = Loc.T(now.Name);
            var script = Loc.Current.Script;
            bool tight = script == Script.SimplifiedChinese || script == Script.TraditionalChinese || script == Script.Japanese;
            string words = "";
            foreach (var line in now.Words) words += (words.Length > 0 && !tight ? " " : "") + Loc.T(line);
            about.text = words;
            about.style.fontSize = 14f;
            measureAbout = 4;
        }

        static void Seen(VisualElement e, bool seen) { if (e != null) e.style.display = seen ? DisplayStyle.Flex : DisplayStyle.None; }

        // Another language's longer name gets smaller, and at the smallest goes on two lines. Looked at for a few frames: the first still know
        // the face the label had before its style came in.
        // False: there was nothing to measure yet.
        static bool Measure(Plate plate)
        {
            const float least = 11.5f;
            var label = plate.Name;
            float at = label.resolvedStyle.fontSize, room = label.parent.contentRect.width - 3f;
            if (label.panel == null || !(at > 1f) || !(room > 20f)) return false;
            float wide = label.MeasureTextSize(label.text, 0f, VisualElement.MeasureMode.Undefined, 0f, VisualElement.MeasureMode.Undefined).x * plate.Size / at;
            if (!(wide > 0f)) return false;   // (not a number until the face is there)
            bool two = wide * least / plate.Size > room;
            label.style.fontSize = wide <= room ? plate.Size : Mathf.Max(least, plate.Size * room / wide * .985f);
            label.style.whiteSpace = two ? WhiteSpace.Normal : WhiteSpace.NoWrap;
            // (the plate is two lines high)
            Seen(plate.Sub, plate.Job.Sub != null && !two);
            return true;
        }

        void MeasureAbout()
        {
            float room = about.contentRect.width, at = about.resolvedStyle.fontSize;
            if (about.panel == null || !(room > 20f) || !(at > 11.2f)) return;
            float high = about.MeasureTextSize(about.text, room, VisualElement.MeasureMode.Exactly, 0f, VisualElement.MeasureMode.Undefined).y;
            if (high > 54f || high > at * 3.2f) { about.style.fontSize = at - 1f; measureAbout = 4; }
        }

        void Step()
        {
            float now = Time.unscaledTime, dt = last > 0f ? Mathf.Min(.05f, now - last) : .016f;
            if (dt <= 0f) return;
            last = now;
            int held = GamePad.Buttons;
            foreach (var cap in caps)
            {
                bool real = (held & cap.Buttons) != 0;
                if (real && !cap.Give.Real)
                {
                    if (cap.Buttons == Cross) cap.Give.Deep = Rock(held & Cross);
                    // The player's own controller asks what a button does, but for those that work the menu (A clicks where the cursor is).
                    if ((cap.Buttons & (GamePad.A | GamePad.B | GamePad.Menu | Cross)) == 0) Pick(held & cap.Buttons);
                }
                cap.Give.Real = real;
                cap.Give.Step(dt);
            }
            whole.Step(dt);
            wires.Step(dt);
            foreach (var plate in plates) if (plate.Measure > 0 && plate.Job != null && Measure(plate)) plate.Measure--;
            if (measureAbout > 0) { measureAbout--; MeasureAbout(); }
        }
    }
}
