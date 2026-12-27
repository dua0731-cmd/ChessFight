using System.Collections.Generic;
using ChessFight.Game;
using ChessFight.Gameplay;
using ChessFight.Network;
using UnityEngine;
using L = ChessFight.RagdollLab.PracticeYardLayout;

namespace ChessFight.RagdollLab
{
    /// <summary>
    /// The other pieces to try in the practice yard, and black and white (R1159; user 12-24: "다른 기물들도 연습장에서 써볼 수
    /// 있었으면 좋겠어. 색 변화하는 것도 그렇고", "색이란 건 그 흑백 바꾸는 거 말하는 거야"). Six pieces stand in a row between the chess
    /// board and the snow, each on a little base behind its own pad: the grab key on a pad makes the player's pawn that piece -
    /// its model, weight, run and skills, as a promotion in a match does (RagdollDriver.Promote). The seventh pad, half white
    /// and half black, changes sides: the black set's look, and the black side with it - black and white may grab each other and
    /// use their skills on each other, as in a match (the bots are nobody's side and take part with both, PracticeYardBots).
    ///   The figures are the menus' own (LastSceneFigure), in the colour this PC's player wears; the one whose pad is stood on
    ///   hops. They stand in the way like posts: something to hide behind in a snowball fight (YardSnow).
    ///   What a player wants to be stands on its seat (YardSeat.Piece, Black) and travels with its keys; the PC that simulates
    ///   the yard puts it on the pawn once it is on its feet (Wear). The piece reaches every other PC in the poses, the side in
    ///   YardWire.People (YardNet), and each PC draws the change where it sees it (Changes).
    /// </summary>
    public sealed class YardPieces : MonoBehaviour
    {
        static readonly PieceKind[] Row = { PieceKind.Pawn, PieceKind.Knight, PieceKind.Bishop, PieceKind.Rook, PieceKind.Queen, PieceKind.King };
        /// <summary>The figures' size over the pieces' own in a match.</summary>
        const float FigureScale = 1.2f, SideScale = 0.78f, SideApart = 0.27f;
        const float BaseRadius = 0.46f, BaseHeight = 0.09f, IconTall = 0.8f, IconThick = 0.024f;
        const float TellEvery = 4f, Settle = 1.5f;

        sealed class Stand
        {
            public PieceKind kind;
            public bool sides;            // the black and white pad
            public Vector3 pad;
            public Renderer face;
            public readonly List<Figure> figures = new List<Figure>();
            public float hop;             // 0 .. 1: how much its figure is hopping
        }

        sealed class Figure
        {
            public LastSceneFigure model;
            public readonly List<Renderer> skins = new List<Renderer>();
            public readonly List<Material> white = new List<Material>();
            public Material black;
        }

        PracticeYardCourse course;
        readonly List<Stand> stands = new List<Stand>();
        readonly List<Material> made = new List<Material>();
        readonly Dictionary<RagdollPawn, (PieceKind piece, int team)> worn = new Dictionary<RagdollPawn, (PieceKind, int)>();
        readonly List<RagdollPawn> gone = new List<RagdollPawn>();
        Material padOff, padOn;
        ParticleSystem cloud, glitter;
        AudioSource voice;
        AudioClip change;
        int standing = -1, toldAt = -1;
        float toldWhen = -100f, quietUntil;
        bool grabWas, shownBlack;

        /// <summary>For the check: how many pads there are, where one is, and how many changes this screen has shown.</summary>
        public int Pads => stands.Count;
        public Vector3 PadAt(int i) => stands[i].pad;
        public PieceKind PadPiece(int i) => stands[i].kind;
        public bool PadSides(int i) => stands[i].sides;
        public int ChangesShown { get; private set; }

        public void Setup(PracticeYardCourse owner)
        {
            course = owner;
            padOff = Made(new Color(.55f, .5f, .45f), .4f);
            padOn = Made(new Color(1f, .8f, .25f), .6f);
            LitMaterials.SetEmission(padOn, new Color(.6f, .4f, .05f));
            var stone = Made(new Color(.86f, .82f, .74f), .45f);
            var gold = Made(new Color(1f, .78f, .22f), .7f, .6f);
            var ink = Made(new Color(.12f, .09f, .08f), .45f);
            for (int i = 0; i <= Row.Length; i++)
            {
                bool sides = i == Row.Length;
                var stand = new Stand { kind = sides ? PieceKind.Pawn : Row[i], sides = sides, pad = L.PieceRow + Vector3.right * (L.PieceApart * i) };
                var spot = stand.pad + Vector3.forward * L.PieceBehind;
                stand.face = Pad(stand, sides ? "Side pad" : stand.kind + " pad");
                if (sides) Halves(stand.pad); else Icon(stand.kind, stand.pad, ink);
                float tall = Base(spot, stone, gold);
                if (sides)
                {
                    stand.figures.Add(Build(PieceKind.Pawn, 0, spot + new Vector3(-SideApart, BaseHeight, 0f), FigureScale * SideScale));
                    stand.figures.Add(Build(PieceKind.Pawn, 1, spot + new Vector3(SideApart, BaseHeight, 0f), FigureScale * SideScale));
                    tall += FigureScale * SideScale;
                }
                else
                {
                    stand.figures.Add(Build(stand.kind, 0, spot + Vector3.up * BaseHeight, FigureScale));
                    tall += FigureScale * RagdollPawn.PieceHeightOverPawn(stand.kind);
                }
                Post(spot, tall);
                stands.Add(stand);
            }
            cloud = YardEffects.Particles(transform, "Change cloud", Kept(YardEffects.PuffLook(Color.white)), 240, -.02f, 2.1f, 3f);
            glitter = YardEffects.Particles(transform, "Change glitter", Kept(YardEffects.PuffLook(new Color(1f, .82f, .4f), true)), 240, .3f, .3f, 1.5f);
            voice = YardEffects.Voice(transform, "Change sound", 5f, 32f);
            if (voice != null) change = Resources.Load<AudioClip>("PawnRushMiniGameSfx/sfx_promo_change");
            quietUntil = Time.time + Settle;
        }

        Material Made(Color color, float smoothness, float metallic = 0f) => Kept(LitMaterials.NewLit(color, smoothness, metallic));

        Material Kept(Material m)
        {
            if (m != null) made.Add(m);
            return m;
        }

        void OnDestroy()
        {
            foreach (var m in made) if (m != null) Destroy(m);
        }

        // ------------------------------------------------------------------ the row

        // The keyboard's own pad (YardPiano: a brass rim round a face the code lights), without its mark. A plain disc without
        // the model.
        Renderer Pad(Stand stand, string title)
        {
            var root = YardModels.Make(YardModels.Props + "YardPadClear", transform, stand.pad, 0f, 1f,
                                       (r, key) => r.StartsWith("Face", System.StringComparison.Ordinal) ? padOff : null);
            var face = YardModels.Part(root, "Face");
            if (face != null)
            {
                root.name = title;
                var mark = YardModels.Part(root, "Mark");
                if (mark != null) mark.enabled = false;
                return face;
            }
            if (root != null) Destroy(root.gameObject);
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Destroy(go.GetComponent<Collider>());
            go.name = title;
            go.transform.SetParent(transform, false);
            go.transform.position = stand.pad + Vector3.up * 0.02f;
            go.transform.localScale = new Vector3(L.ChessPadRadius * 2f, 0.02f, L.ChessPadRadius * 2f);
            var plain = go.GetComponent<Renderer>();
            plain.sharedMaterial = padOff;
            return plain;
        }

        // The piece's outline raised on its pad (ChessOutlines: 100 x 200, y down, all on one base line), read coming from the
        // yard's start: its top to the north.
        void Icon(PieceKind kind, Vector3 pad, Material look)
        {
            var from = kind == PieceKind.King ? ChessOutlines.King : kind == PieceKind.Queen ? ChessOutlines.Queen : kind == PieceKind.Rook ? ChessOutlines.Rook
                     : kind == PieceKind.Bishop ? ChessOutlines.Bishop : kind == PieceKind.Knight ? ChessOutlines.Knight : ChessOutlines.Pawn;
            var rounds = kind == PieceKind.Queen ? ChessOutlines.QueenBalls : kind == PieceKind.Pawn ? new[] { ChessOutlines.PawnHead } : new Vector3[0];
            float scale = IconTall / 200f, top = float.MaxValue, bottom = float.MinValue;
            foreach (var p in from) { top = Mathf.Min(top, p.y); bottom = Mathf.Max(bottom, p.y); }
            foreach (var c in rounds) top = Mathf.Min(top, c.y - c.z);
            float middle = (top + bottom) * 0.5f;
            var outline = new Vector2[from.Length];
            for (int i = 0; i < from.Length; i++) outline[i] = new Vector2((from[i].x - 50f) * scale, (middle - from[i].y) * scale);
            var at = pad + Vector3.up * 0.052f;
            LastSceneArt.Part(transform, kind + " icon", LastSceneArt.Prism("yard icon " + kind, outline, IconThick), look, at, Quaternion.Euler(90f, 0f, 0f), null, false);
            foreach (var c in rounds)
                LastSceneArt.Part(transform, kind + " icon", LastSceneArt.Cylinder(c.z * scale, c.z * scale, IconThick, 20), look,
                                  at + new Vector3((c.x - 50f) * scale, 0f, (middle - c.y) * scale), null, null, false);
        }

        // The pad that changes sides: its west half white, its east half black.
        void Halves(Vector3 pad)
        {
            var white = Made(new Color(.95f, .92f, .85f), .5f);
            var black = Made(new Color(.1f, .1f, .12f), .5f);
            const int steps = 20;
            var half = new Vector2[steps + 1];
            for (int i = 0; i <= steps; i++)
            {
                float a = Mathf.PI * (i / (float)steps - 0.5f);
                half[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.46f;
            }
            var mesh = LastSceneArt.Prism("yard half", half, IconThick);
            var at = pad + Vector3.up * 0.052f;
            LastSceneArt.Part(transform, "Black half", mesh, black, at, Quaternion.Euler(90f, 0f, 0f), null, false);
            LastSceneArt.Part(transform, "White half", mesh, white, at, Quaternion.Euler(90f, 180f, 0f), null, false);
        }

        float Base(Vector3 spot, Material stone, Material gold)
        {
            const float r = BaseRadius, h = BaseHeight;
            var profile = new[]
            {
                new Vector2(0f, 0f), new Vector2(r, 0f), new Vector2(r, 0f), new Vector2(r, h * 0.55f), new Vector2(r - 0.012f, h * 0.8f),
                new Vector2(r - 0.045f, h), new Vector2(r - 0.045f, h), new Vector2(0f, h),
            };
            var ring = new[]
            {
                new Vector2(r + 0.002f, 0.012f), new Vector2(r + 0.018f, 0.018f), new Vector2(r + 0.022f, 0.03f), new Vector2(r + 0.012f, 0.04f), new Vector2(r + 0.002f, 0.042f),
            };
            LastSceneArt.Part(transform, "Base", LastSceneArt.Lathe("yard base", profile, 40), stone, spot);
            LastSceneArt.Part(transform, "Base ring", LastSceneArt.Lathe("yard base ring", ring, 40), gold, spot, null, null, false);
            return h;
        }

        // What stands in the way of the pawns and the snowballs: not to be climbed or held on to, and the camera looks past it.
        void Post(Vector3 spot, float tall)
        {
            var go = new GameObject("Post");
            go.transform.SetParent(transform, false);
            go.transform.position = spot;
            var body = go.AddComponent<CapsuleCollider>();
            body.radius = L.PieceBodyRadius;
            body.height = Mathf.Max(tall, 2f * L.PieceBodyRadius) + 0.1f;
            body.center = Vector3.up * (tall * 0.5f - 0.05f);   // its round foot a little in the floor: nothing to be wedged under
            go.AddComponent<NoClimbSurface>();
            go.AddComponent<CameraSeeThrough>();
        }

        /// <summary>The drawn figure that stands where a snowball ended (null: none), for the snow to stay on it (YardSnow).</summary>
        public SkinnedMeshRenderer FigureAt(Vector3 at)
        {
            foreach (var stand in stands)
            {
                Vector3 off = at - stand.pad - Vector3.forward * L.PieceBehind;
                if (off.y < BaseHeight || off.x * off.x + off.z * off.z > 0.36f) continue;
                SkinnedMeshRenderer nearest = null;
                float best = float.MaxValue;
                foreach (var figure in stand.figures)
                {
                    Vector3 to = at - figure.model.Position;
                    float far = to.x * to.x + to.z * to.z;
                    if (far >= best) continue;
                    foreach (var r in figure.skins) if (r is SkinnedMeshRenderer skin) { nearest = skin; best = far; break; }
                }
                return nearest;
            }
            return null;
        }

        Figure Build(PieceKind kind, int team, Vector3 at, float scale)
        {
            var figure = new Figure { model = LastSceneFigure.Build(kind, team, transform), black = Resources.Load<Material>("PieceModels/Black/" + kind) };
            // To the size it has in a match against the pawn's (RagdollPawn.PieceScale), whatever its sheet's.
            float own = Tall(figure.model.Root);
            float pawn = PawnTall();
            figure.model.Root.transform.localScale = Vector3.one * (scale * RagdollPawn.PieceHeightOverPawn(kind) * (own > 0.1f && pawn > 0.1f ? pawn / own : 1f) / MenuScale);
            foreach (var r in figure.model.Root.GetComponentsInChildren<Renderer>(true))
            {
                figure.skins.Add(r);
                figure.white.Add(r.sharedMaterial);
            }
            figure.model.Place(at, at + Vector3.back);
            return figure;
        }

        // The menus' models are drawn 1.75 times a match's (LastSceneFigure.ModelScale).
        const float MenuScale = 1.75f;
        static float pawnTall;

        float PawnTall()
        {
            if (pawnTall > 0f) return pawnTall;
            var probe = LastSceneFigure.Build(PieceKind.Pawn, 0, transform);
            pawnTall = Tall(probe.Root);
            Destroy(probe.Root);
            return pawnTall;
        }

        // How tall a figure's model is by its mesh's own bounds, as RagdollPawn measures the pieces (MeshHeight).
        static float Tall(GameObject root)
        {
            var skin = root.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (skin == null || skin.sharedMesh == null) return 0f;
            Matrix4x4 to = root.transform.worldToLocalMatrix * skin.transform.localToWorldMatrix;
            Bounds b = skin.sharedMesh.bounds;
            float low = float.MaxValue, high = float.MinValue;
            for (int i = 0; i < 8; i++)
            {
                var corner = new Vector3(i % 2 == 0 ? b.min.x : b.max.x, i / 2 % 2 == 0 ? b.min.y : b.max.y, i / 4 == 0 ? b.min.z : b.max.z);
                float y = to.MultiplyPoint3x4(corner).y;
                low = Mathf.Min(low, y);
                high = Mathf.Max(high, y);
            }
            return high - low;
        }

        // ------------------------------------------------------------------ every frame

        void Update()
        {
            if (course == null) return;
            Wear();
            Changes();
            OnPads();
            Draw(Time.time, Time.deltaTime);
        }

        /// <summary>Another PC simulates the yard from now on, or this one does: whoever changes in the next moment only comes
        /// to be what it was already (YardNet).</summary>
        public void Hush() => quietUntil = Time.time + Settle;

        // On the PC that simulates the yard: every player's pawn becomes what its player wants, once it is on its feet and its
        // own. On the others the seats of the players elsewhere follow their pawns, so that whoever takes the yard over knows
        // what they are before their keys arrive.
        void Wear()
        {
            foreach (var s in course.Seats)
            {
                var pawn = s.Pawn;
                if (pawn == null || pawn.Hips == null) continue;
                if (course.Remote)
                {
                    if (!s.Local) { s.Piece = pawn.Piece; s.Black = pawn.Team == Teams.Black; }
                    continue;
                }
                bool black = pawn.Team == Teams.Black;
                if (s.Piece == pawn.Piece && s.Black == black) continue;
                if (s.Mounted || pawn.State != PawnState.Active || pawn.BeingHeld || pawn.Climbing || pawn.Floating || pawn.SkillRunning) continue;
                if (s.Black != black) Dress(pawn, s.Black);
                if (s.Piece != pawn.Piece && pawn.TryGetComponent<RagdollDriver>(out var driver)) driver.Promote(s.Piece);
            }
        }

        /// <summary>A pawn's side and its look: white, the character's own; black, the black set's (as SteamPawnRushLink dresses
        /// a match's teams). A piece's model follows its side by itself (RagdollPawn.PieceMaterial).</summary>
        public void Dress(RagdollPawn pawn, bool black)
        {
            if (pawn == null || (pawn.Team == Teams.Black) == black) return;
            pawn.Team = black ? Teams.Black : Teams.White;
            var prefab = course.Spawner != null ? course.Spawner.CharacterPrefab : null;
            var own = prefab != null ? prefab.GetComponentInChildren<RagdollPawn>(true) : null;
            pawn.SetPawnSkin(black ? Resources.Load<Material>("PieceModels/Black/Pawn") : own != null && own.skin != null ? own.skin.sharedMaterial : null);
        }

        // Whoever is something else than a moment ago, on this screen: a cloud, gold in it, and the promotion's sound.
        void Changes()
        {
            bool quiet = Time.time < quietUntil;
            gone.Clear();
            foreach (var pawn in worn.Keys) if (pawn == null || course.SeatOf(pawn) == null) gone.Add(pawn);
            foreach (var pawn in gone) worn.Remove(pawn);
            foreach (var s in course.Seats)
            {
                var pawn = s.Pawn;
                if (pawn == null || pawn.Hips == null) continue;
                bool known = worn.TryGetValue(pawn, out var was);
                if (known && was.piece == pawn.Piece && was.team == pawn.Team) continue;
                worn[pawn] = (pawn.Piece, pawn.Team);
                GameCharacters.Again(pawn.skin);   // its new model as smooth as everybody's
                if (known && !quiet) Puff(pawn, was.team != pawn.Team);
            }
        }

        void Puff(RagdollPawn pawn, bool side)
        {
            ChangesShown++;
            float tall = RagdollPawn.PieceHeightOverPawn(pawn.Piece);
            Vector3 foot = pawn.Hips.position - Vector3.up * pawn.standHeight;
            // The cloud in the side it goes to: grey-black coming to black, white coming to white.
            Color tint = side && pawn.Team == Teams.Black ? new Color(.2f, .19f, .23f, .85f) : new Color(1f, .98f, .94f, .9f);
            if (cloud != null)
                for (int i = 0; i < 26; i++)
                {
                    float a = i * 2.39996f, up = (i + .5f) / 26f;
                    var way = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    cloud.Emit(new ParticleSystem.EmitParams
                    {
                        position = foot + Vector3.up * (tall * up) + way * .16f,
                        velocity = way * Random.Range(.8f, 1.9f) + Vector3.up * Random.Range(0f, .7f),
                        startSize = Random.Range(.28f, .5f), startLifetime = Random.Range(.35f, .75f), startColor = tint,
                        rotation = Random.Range(0f, 360f),
                    }, 1);
                }
            if (glitter != null)
                for (int i = 0; i < 22; i++)
                {
                    var way = Random.onUnitSphere;
                    glitter.Emit(new ParticleSystem.EmitParams
                    {
                        position = foot + Vector3.up * (tall * .55f) + way * .25f, velocity = way * Random.Range(1f, 2.6f) + Vector3.up * .8f,
                        startSize = Random.Range(.05f, .13f), startLifetime = Random.Range(.4f, .9f), startColor = Color.white,
                    }, 1);
                }
            if (voice == null || change == null) return;
            voice.transform.position = pawn.Hips.position;
            voice.pitch = Random.Range(.97f, 1.03f);
            voice.PlayOneShot(change, .75f * GameSettings.Effects);
        }

        // ------------------------------------------------------------------ this PC's player on the pads

        void OnPads()
        {
            var pawn = course.Pawn;
            var hud = PracticeYardHud.Current;
            bool afoot = pawn != null && pawn.Hips != null && !course.Local.Mounted && pawn.Hips.position.y < 2f;
            standing = -1;
            float nearest = L.ChessPadRadius + 0.15f;
            for (int i = 0; afoot && i < stands.Count; i++)
            {
                Vector3 off = pawn.Hips.position - stands[i].pad;
                float far = new Vector2(off.x, off.z).magnitude;
                if (far < nearest) { nearest = far; standing = i; }
            }
            bool free = Application.isFocused && !GameMenu.IsOpen && !ChatBox.KeysHeld && !SettingsWindow.IsOpen && !NameScreen.Showing;
            bool grab = free && GameSettings.Held(GameKey.Grab);
            bool pressed = grab && !grabWas;
            grabWas = grab;
            if (standing < 0) { toldAt = -1; return; }
            if (pressed && Press(standing)) return;
            if (standing == toldAt && Time.time - toldWhen < TellEvery) return;
            toldAt = standing;
            toldWhen = Time.time;
            var stand = stands[standing];
            string key = "[" + GameSettings.KeyCap(GameKey.Grab) + "]", name = Loc.T(ChessPieces.Name(stand.kind));
            hud?.Notice(stand.sides ? (course.Local.Black ? Loc.F("{0} 키를 누르면 백으로 바뀝니다", key) : Loc.F("{0} 키를 누르면 흑으로 바뀝니다", key))
                        : stand.kind == course.Local.Piece ? Loc.F("지금 {0} 기물입니다", name) : Loc.F("{0} 키를 누르면 {1} 기물로 바뀝니다", key, name), 3.5f);
        }

        /// <summary>The grab key on a pad (the check presses it too): this PC's player wants to be that piece, or the other side.
        /// false: it is that already.</summary>
        public bool Press(int i)
        {
            var stand = stands[i];
            var me = course.Local;
            if (!stand.sides && me.Piece == stand.kind) return false;
            string said;
            float seconds = 2.5f;
            if (stand.sides)
            {
                me.Black = !me.Black;
                said = me.Black ? Loc.T("흑이 되었습니다. 백과 흑은 서로 잡거나 스킬을 쓸 수 있습니다.") : Loc.T("백이 되었습니다");
                if (me.Black) seconds = 4.5f;
            }
            else
            {
                me.Piece = stand.kind;
                bool king = stand.kind == PieceKind.King;   // no emotes and no Pawn Rush skills of its own yet
                said = king ? Loc.T("킹 기물로 바뀌었습니다. 아직 스킬과 감정표현은 없습니다.") : Loc.F("{0} 기물로 바뀌었습니다", Loc.T(ChessPieces.Name(stand.kind)));
                if (king) seconds = 4.5f;
            }
            PracticeYardHud.Current?.Notice(said, seconds);
            toldAt = i;
            toldWhen = Time.time;
            return true;
        }

        void Draw(float now, float dt)
        {
            var me = course.Local;
            if (me.Black != shownBlack)
            {
                shownBlack = me.Black;
                foreach (var stand in stands)
                {
                    if (stand.sides) continue;   // its two pawns stay one of each
                    foreach (var f in stand.figures)
                        for (int i = 0; i < f.skins.Count; i++) f.skins[i].sharedMaterial = me.Black && f.black != null ? f.black : f.white[i];
                }
            }
            for (int i = 0; i < stands.Count; i++)
            {
                var stand = stands[i];
                bool on = i == standing;
                var look = !stand.sides && stand.kind == me.Piece ? padOn : padOff;
                if (stand.face != null && stand.face.sharedMaterial != look) stand.face.sharedMaterial = look;
                stand.hop = Mathf.MoveTowards(stand.hop, on ? 1f : 0f, dt * 5f);
                for (int k = 0; k < stand.figures.Count; k++)
                {
                    // Of the two pawns the one the player would become hops.
                    float hop = stand.sides && (k == 1) == me.Black ? 0f : stand.hop;
                    float beat = Mathf.Abs(Mathf.Sin(now * 5.4f)), breath = Mathf.Sin(now * 1.9f + i * 1.3f + k * 2f);
                    stand.figures[k].model.Pose(new FigurePose
                    {
                        Jump = .17f * beat * hop,
                        Squash = .012f * breath + .07f * hop * (1f - beat) * (1f - beat),
                        Arm = Mathf.Lerp(.25f + .05f * breath, 1.2f, hop * (.35f + .65f * beat)),
                    });
                }
            }
        }
    }
}
